using TMPro;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    [DisallowMultipleComponent]
    public sealed class FishingAirborneShootoutController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private FishingRunController runController;
        [SerializeField] private Transform airborneRoot;
        [SerializeField] private FishingCameraFollow cameraFollow;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private RectTransform crosshair;
        [SerializeField] private CanvasGroup shootoutHud;
        [SerializeField] private TextMeshProUGUI ammunitionLabel;
        [SerializeField] private TextMeshProUGUI reloadLabel;
        [SerializeField] private FishingShootoutEffects shootoutEffects;

        [Header("Pistol")]
        [SerializeField, Min(1)] private int magazineCapacity = 7;
        [SerializeField, Min(1)] private int pistolDamage = 1;
        [SerializeField, Min(0.01f)] private float reloadDuration = 1f;
        [SerializeField, Min(0f)] private float mobileHitTolerancePixels = 28f;
        [SerializeField] private LayerMask shootableLayers = ~0;
        [SerializeField] private string pointerPositionActionPath = "Fishing/PointerPosition";
        [SerializeField] private string pointerPressActionPath = "Fishing/PointerPress";
        [SerializeField, Min(0f)] private float surfaceCrossingTolerance = 0.01f;

        [Header("Airborne Side Boundaries")]
        [SerializeField, Min(0f)] private float sideBoundaryInset = 0.15f;
        [SerializeField, Range(0f, 1f)] private float sideBoundaryBounce = 0.75f;

        private readonly List<FishingCollectible> airborneItems = new List<FishingCollectible>();
        private readonly List<FishingCollectible> unresolvedFish = new List<FishingCollectible>();
        private readonly HashSet<FishingCollectible> fishThatClearedSurface = new HashSet<FishingCollectible>();
        private readonly List<Collider2D> hitBuffer = new List<Collider2D>();
        private InputAction pointerPositionAction;
        private InputAction pointerPressAction;
        private bool enabledPointerPositionAction;
        private bool enabledPointerPressAction;
        private float reloadRemaining;
        private bool completionEmitted;
        private string equippedWeaponId = "pistol";
        private int weaponDamage = 1;
        private int weaponCapacity;
        private float weaponReloadTime;
        private float shotRadius;
        private float fireInterval;
        private float nextLaserShotTime;
        private bool triggerHeld;
        private Vector2 triggerPosition;
        private bool triggerUsesTouch;
        private readonly HashSet<FishingCollectible> areaHits = new HashSet<FishingCollectible>();

        public event Action ShootoutStarted;
        public event Action ShootoutCompleted;
        public event Action<FishingRunSummary> ShootoutFinalized;
        public event Action<FishingCollectible, FishingCurrencyTransaction> CurrencyFeedbackRequested;

        public event Action<FishingCollectible> TargetChanged;
        public event Action<int> AmmunitionChanged;
        public event Action<string> WeaponChanged;
        public event Action ShotFired;

        public string EquippedWeaponId => IsActive ? equippedWeaponId : Economy != null && Economy.IsReady ? Economy.EquippedWeaponId : "pistol";
        private FishingEconomyController Economy => runController != null ? runController.EconomyController : null;
        public RectTransform Crosshair => crosshair;
        public Camera WorldCamera => worldCamera;
        public bool IsLaserFiring => IsActive && !IsCompleting && EquippedWeaponId == "laser" && triggerHeld;
        public int EffectiveDamage => IsActive ? weaponDamage : ResolveDamage();
        public int EffectiveMagazineCapacity => IsActive ? weaponCapacity : ResolveCapacity();
        public float EffectiveShotRadius => IsActive ? shotRadius : ResolveRadius();
        public float EffectiveFireInterval => IsActive ? fireInterval : WeaponEffect(FishingProductKind.LaserFireInterval, 0.2f);

        public FishingRunController RunController => runController;
        public Transform AirborneRoot => airborneRoot != null ? airborneRoot : transform;
        public IReadOnlyList<FishingCollectible> AirborneItems => airborneItems;
        public FishingCollectible CurrentTarget { get; private set; }
        public bool IsActive { get; private set; }
        public bool IsCompleting { get; private set; }
        public bool IsReloading => IsActive && !IsCompleting && reloadRemaining > 0f;
        public int CurrentRounds { get; private set; }
        public int MagazineCapacity => EffectiveMagazineCapacity;
        public int RemainingFishCount => unresolvedFish.Count;
        public float CurrentTargetHeightMeters => GetTargetHeightAboveSurface(CurrentTarget);
        public float ReloadProgress => IsReloading ? 1f - reloadRemaining / EffectiveReloadDuration : 0f;
        public int EffectivePistolDamage => runController != null &&
            runController.EconomyController != null && runController.EconomyController.IsReady
                ? runController.EffectivePistolDamage
                : pistolDamage;
        private float PistolReloadDuration => runController != null &&
            runController.EconomyController != null && runController.EconomyController.IsReady
                ? runController.EffectivePistolReloadTime
                : reloadDuration;
        public float EffectiveReloadDuration => IsActive ? weaponReloadTime : ResolveReloadTime();
        public float TotalLaunchWeight { get; private set; }
        public float LastLaunchVelocityScale { get; private set; }

        private void Awake()
        {
            if (runController == null) runController = GetComponent<FishingRunController>();
            FishingSteeringInput steering = GetComponent<FishingSteeringInput>();
            if (inputActions == null && steering != null) inputActions = steering.InputActions;
            if (worldCamera == null)
            {
                worldCamera = steering != null && steering.WorldCamera != null ? steering.WorldCamera : Camera.main;
            }
            if (cameraFollow == null && worldCamera != null)
            {
                cameraFollow = worldCamera.GetComponent<FishingCameraFollow>();
            }
        }

        private void OnEnable()
        {
            SubscribeToRunController();
            BindInput();
            SetHudVisible(false);
        }

        private void Start()
        {
            if (runController == null)
            {
                Debug.LogError("FishingAirborneShootoutController requires a FishingRunController.", this);
                enabled = false;
                return;
            }
            if (inputActions != null && shootoutHud == null) CreateRuntimeHud();
        }

        private void Update()
        {
            if (Fishapocalypse.Platform.FishingPokiService.InputBlocked) { triggerHeld = false; return; }
            if (!IsActive || IsCompleting) return;
            UpdateCrosshair();
            UpdateReload();
            UpdateHeldTrigger();
            ResolveEscapedFish();
            if (unresolvedFish.Count > 0)
            {
                SelectNextTarget();
            }
        }

        private void FixedUpdate()
        {
            if (IsActive)
            {
                ConstrainAirborneItemsToCamera();
            }
        }

        private void OnDisable()
        {
            triggerHeld = false;
            UnsubscribeFromRunController();
            UnbindInput();
            SetHudVisible(false);
        }

        public void Configure(FishingRunController controller, Transform launchRoot = null,
            FishingCameraFollow follow = null, Camera camera = null, InputActionAsset actions = null)
        {
            UnsubscribeFromRunController();
            UnbindInput();
            runController = controller;
            airborneRoot = launchRoot;
            cameraFollow = follow;
            worldCamera = camera;
            inputActions = actions;
            SubscribeToRunController();
            BindInput();
        }

        public bool BeginAirborneShootout()
        {
            if (runController == null || runController.Config == null ||
                runController.Phase != FishingPhase.SurfaceLaunch || IsActive) return false;

            ResetRuntimeState();
            CaptureWeaponStats();
            TotalLaunchWeight = runController.TotalCaughtWeight;
            LastLaunchVelocityScale = runController.Config.GetLaunchVelocityScale(TotalLaunchWeight);
            cameraFollow?.BeginShootoutFollow();

            IReadOnlyList<FishingCollectible> caughtItems = runController.CaughtItems;
            int launchableCount = CountLaunchableItems(caughtItems);
            int launchIndex = 0;
            for (int i = 0; i < caughtItems.Count; i++)
            {
                FishingCollectible item = caughtItems[i];
                if (item == null || !item.IsCaught) continue;
                float normalizedSpread = launchableCount <= 1
                    ? 0f : Mathf.Lerp(-1f, 1f, launchIndex / (launchableCount - 1f));
                float horizontalOffset = normalizedSpread * runController.Config.LaunchHorizontalSpread;
                Vector2 velocity = runController.Config.GetLaunchVelocity(item.Weight, horizontalOffset);
                float angularVelocity = runController.Config.LaunchAngularSpeed * (launchIndex % 2 == 0 ? -1f : 1f);
                if (item.TryLaunch(AirborneRoot, velocity, runController.Config.AirborneGravityScale, angularVelocity))
                {
                    airborneItems.Add(item);
                    if (item.Kind == FishingCollectibleKind.Fish) unresolvedFish.Add(item);
                }
                launchIndex++;
            }

            IsActive = true;
            CurrentRounds = weaponCapacity;
            if (!runController.EnterAirborneShootout())
            {
                IsActive = false;
                cameraFollow?.RestoreFromShootout(null);
                return false;
            }

            SetHudVisible(true);
            RefreshHud();
            SelectNextTarget();
            ShootoutStarted?.Invoke();
            if (unresolvedFish.Count == 0) BeginCompletion();
            return true;
        }

        public bool TryShootScreenPosition(Vector2 screenPosition, bool useMobileTolerance = false)
        {
            if (!CanFire() || worldCamera == null) return false;
            ConsumeRound();
            float cameraDistance = Mathf.Abs(worldCamera.transform.position.z);
            Vector3 world = worldCamera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, cameraDistance));
            shootoutEffects?.PlayShot(world, EquippedWeaponId, EffectiveShotRadius);
            float worldTolerance = 0f;
            if (useMobileTolerance && mobileHitTolerancePixels > 0f)
            {
                Vector3 edge = worldCamera.ScreenToWorldPoint(
                    new Vector3(screenPosition.x + mobileHitTolerancePixels, screenPosition.y, cameraDistance));
                worldTolerance = Mathf.Abs(edge.x - world.x);
            }
            if (EquippedWeaponId == "pistol")
            {
                FishingCollectible hit = FindForemostCollectible(world, worldTolerance);
                if (hit != null) ApplyHit(hit);
            }
            else ApplyAreaShot(world, EffectiveShotRadius);
            ShotFired?.Invoke();
            return true;
        }

        public bool TryShootCollectible(FishingCollectible collectible)
        {
            if (!CanFire()) return false;
            ConsumeRound();
            if (collectible != null)
                shootoutEffects?.PlayShot(collectible.transform.position, EquippedWeaponId, EffectiveShotRadius);
            if (collectible != null && collectible.IsAirborne) ApplyHit(collectible);
            ShotFired?.Invoke();
            return true;
        }

        public bool TryEquipWeapon(string weaponId)
        {
            if (Fishapocalypse.Platform.FishingPokiService.InputBlocked) return false;
            if (runController == null || runController.Phase != FishingPhase.PreDive || IsActive ||
                Economy == null || !Economy.TryEquipWeapon(weaponId)) return false;
            WeaponChanged?.Invoke(weaponId);
            RefreshHud();
            return true;
        }

        public void SetTriggerHeld(bool held, Vector2 screenPosition, bool useMobileTolerance = false)
        {
            triggerPosition = screenPosition;
            triggerUsesTouch = useMobileTolerance;
            triggerHeld = held && !Fishapocalypse.Platform.FishingPokiService.InputBlocked &&
                IsActive && !IsCompleting && EquippedWeaponId == "laser";
        }

        private void OnPointerCanceled(InputAction.CallbackContext context) => triggerHeld = false;

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) triggerHeld = false;
        }

        private void UpdateHeldTrigger()
        {
            if (!triggerHeld) return;
            if (pointerPositionAction != null) triggerPosition = pointerPositionAction.ReadValue<Vector2>();
            TryShootScreenPosition(triggerPosition, triggerUsesTouch);
        }

        private float WeaponEffect(FishingProductKind kind, float fallback) =>
            Economy != null && Economy.IsReady ? Economy.ResolveWeaponEffect(kind, fallback) : fallback;

        private int ResolveDamage() => EquippedWeaponId == "shotgun"
            ? Mathf.Max(1, Mathf.RoundToInt(WeaponEffect(FishingProductKind.ShotgunDamage, 1f)))
            : EquippedWeaponId == "laser"
                ? Mathf.Max(1, Mathf.RoundToInt(WeaponEffect(FishingProductKind.LaserDamage, 1f)))
                : EffectivePistolDamage;

        private int ResolveCapacity() => EquippedWeaponId == "shotgun"
            ? Mathf.Max(1, Mathf.RoundToInt(WeaponEffect(FishingProductKind.ShotgunCapacity, 2f)))
            : EquippedWeaponId == "laser" ? 0 : magazineCapacity;

        private float ResolveRadius() => EquippedWeaponId == "shotgun"
            ? Mathf.Max(0.01f, WeaponEffect(FishingProductKind.ShotgunSpread, 1.5f))
            : EquippedWeaponId == "laser" ? Mathf.Max(0.01f, WeaponEffect(FishingProductKind.LaserRadius, 0.35f)) : 0f;

        private float ResolveReloadTime() => EquippedWeaponId == "shotgun"
            ? Mathf.Max(0.01f, WeaponEffect(FishingProductKind.ShotgunReloadTime, 1.5f)) : PistolReloadDuration;

        private void CaptureWeaponStats()
        {
            // Resolve before IsActive is set, then keep this loadout stable for the shootout.
            equippedWeaponId = EquippedWeaponId;
            weaponDamage = ResolveDamage();
            weaponCapacity = ResolveCapacity();
            weaponReloadTime = ResolveReloadTime();
            shotRadius = ResolveRadius();
            fireInterval = Mathf.Max(0.01f, WeaponEffect(FishingProductKind.LaserFireInterval, 0.2f));
        }

        private void ApplyAreaShot(Vector2 worldPosition, float radius)
        {
            hitBuffer.Clear();
            areaHits.Clear();
            ContactFilter2D filter = new ContactFilter2D();
            filter.SetLayerMask(shootableLayers);
            filter.useTriggers = true;
            Physics2D.OverlapCircle(worldPosition, radius, filter, hitBuffer);
            for (int i = 0; i < hitBuffer.Count; i++)
            {
                FishingCollectible hit = hitBuffer[i] != null ? hitBuffer[i].GetComponentInParent<FishingCollectible>() : null;
                if (hit != null && hit.IsAirborne && !hit.IsResolved && airborneItems.Contains(hit)) areaHits.Add(hit);
            }
            // Compound fish colliders must receive damage only once per shot/tick.
            // Resolve hazards before the final fish can finish and settle this shootout.
            foreach (FishingCollectible hit in areaHits)
            {
                if (hit.Kind == FishingCollectibleKind.SoftHazard) ApplyHit(hit);
            }
            foreach (FishingCollectible hit in areaHits)
            {
                if (!IsActive || IsCompleting) break;
                if (hit.Kind == FishingCollectibleKind.Fish) ApplyHit(hit);
            }
        }

        public int ConstrainAirborneItemsToCamera()
        {
            if (worldCamera == null)
            {
                return 0;
            }

            int constrainedCount = 0;
            for (int i = 0; i < airborneItems.Count; i++)
            {
                FishingCollectible item = airborneItems[i];
                if (item == null || !item.IsAirborne || item.AirborneBody == null ||
                    !item.TryGetColliderBounds(out Bounds bounds))
                {
                    continue;
                }

                float cameraDistance = Mathf.Abs(item.transform.position.z - worldCamera.transform.position.z);
                float leftEdge = worldCamera.ViewportToWorldPoint(
                    new Vector3(0f, 0.5f, cameraDistance)).x + sideBoundaryInset;
                float rightEdge = worldCamera.ViewportToWorldPoint(
                    new Vector3(1f, 0.5f, cameraDistance)).x - sideBoundaryInset;
                float availableWidth = rightEdge - leftEdge;
                float itemWidth = bounds.size.x;

                Vector2 position = item.AirborneBody.position;
                Vector2 velocity = item.AirborneBody.linearVelocity;
                bool hitLeft = bounds.min.x < leftEdge;
                bool hitRight = bounds.max.x > rightEdge;

                if (availableWidth <= 0f || itemWidth >= availableWidth)
                {
                    position.x = (leftEdge + rightEdge) * 0.5f;
                    velocity.x = 0f;
                }
                else if (hitLeft)
                {
                    position.x += leftEdge - bounds.min.x;
                    if (velocity.x < 0f) velocity.x = -velocity.x * sideBoundaryBounce;
                }
                else if (hitRight)
                {
                    position.x -= bounds.max.x - rightEdge;
                    if (velocity.x > 0f) velocity.x = -velocity.x * sideBoundaryBounce;
                }
                else
                {
                    continue;
                }

                item.AirborneBody.position = position;
                item.AirborneBody.linearVelocity = velocity;
                constrainedCount++;
            }

            return constrainedCount;
        }

        private bool CanFire()
        {
            return !Fishapocalypse.Platform.FishingPokiService.InputBlocked &&
                IsActive && !IsCompleting && runController != null &&
                runController.Phase == FishingPhase.AirborneShootout && !IsReloading &&
                (EquippedWeaponId == "laser" ? Time.time >= nextLaserShotTime : CurrentRounds > 0);
        }

        private void ConsumeRound()
        {
            if (EquippedWeaponId == "laser")
            {
                nextLaserShotTime = Time.time + fireInterval;
                return;
            }
            CurrentRounds--;
            Debug.Log($"Shot fired. Rounds remaining: {CurrentRounds}.", this);
            AmmunitionChanged?.Invoke(CurrentRounds);
            if (CurrentRounds == 0) reloadRemaining = EffectiveReloadDuration;
            RefreshHud();
        }

        private void ApplyHit(FishingCollectible collectible)
        {
            if (collectible.Kind == FishingCollectibleKind.SoftHazard)
            {
                FishingRunTransactionResult penalty = runController.ApplySoftHazardPenalty(collectible);
                if (penalty.Succeeded)
                {
                    Debug.Log(
                        $"Shot hit hazard: {collectible.DisplayName}. " +
                        $"Requested penalty: {penalty.Transaction.RequestedAmount} FB; " +
                        $"applied: {penalty.Transaction.AppliedAmount} FB.",
                        collectible);
                    CurrencyFeedbackRequested?.Invoke(collectible, penalty.Transaction);
                }
                return;
            }

            if (!unresolvedFish.Contains(collectible) ||
                !collectible.TryApplyPistolDamage(EffectiveDamage, out bool eliminated)) return;
            Debug.Log($"Shot hit fish: {collectible.DisplayName}. Eliminated: {eliminated}.", collectible);
            // Emit before completion can deactivate or return the fish to its pool.
            shootoutEffects?.PlayFishHit(collectible, eliminated);
            if (!eliminated) return;

            FishingRunTransactionResult reward = runController.RewardEliminatedFish(collectible);
            if (reward.Succeeded) CurrencyFeedbackRequested?.Invoke(collectible, reward.Transaction);
            collectible.gameObject.SetActive(false);
            ResolveFish(collectible);
        }

        private void ResolveEscapedFish()
        {
            float surfaceY = runController.SurfaceY;
            for (int i = unresolvedFish.Count - 1; i >= 0; i--)
            {
                FishingCollectible fish = unresolvedFish[i];
                if (fish == null)
                {
                    unresolvedFish.RemoveAt(i);
                    continue;
                }
                float fishY = fish.AirborneBody != null
                    ? fish.AirborneBody.position.y
                    : fish.transform.position.y;
                if (fishY > surfaceY + surfaceCrossingTolerance)
                {
                    fishThatClearedSurface.Add(fish);
                }
                else if (fishThatClearedSurface.Contains(fish) && fish.TryMarkEscaped())
                {
                    ResolveFish(fish);
                }
            }
            if (unresolvedFish.Count == 0 && !IsCompleting) BeginCompletion();
        }

        private void ResolveFish(FishingCollectible fish)
        {
            bool wasCurrent = CurrentTarget == fish;
            unresolvedFish.Remove(fish);
            fishThatClearedSurface.Remove(fish);
            if (unresolvedFish.Count == 0)
            {
                SetCurrentTarget(null);
                BeginCompletion();
            }
            else if (wasCurrent) SelectNextTarget();
        }

        private void SelectNextTarget()
        {
            FishingCollectible selected = null;
            float closestDistance = float.PositiveInfinity;
            float surfaceY = runController.SurfaceY;
            for (int i = 0; i < unresolvedFish.Count; i++)
            {
                FishingCollectible fish = unresolvedFish[i];
                if (fish == null || fish.IsResolved || !fish.IsAirborne) continue;
                float fishY = fish.AirborneBody != null
                    ? fish.AirborneBody.position.y
                    : fish.transform.position.y;
                float distance = fishY - surfaceY;
                if (distance > 0f && distance < closestDistance)
                {
                    selected = fish;
                    closestDistance = distance;
                }
            }

            SetCurrentTarget(selected);
        }

        private void SetCurrentTarget(FishingCollectible target)
        {
            if (CurrentTarget == target) return;

            CurrentTarget = target;
            cameraFollow?.SetShootoutTarget(target != null ? target.transform : null);
            TargetChanged?.Invoke(target);
            RefreshHud();
        }

        private FishingCollectible FindForemostCollectible(Vector2 worldPosition, float tolerance)
        {
            hitBuffer.Clear();
            ContactFilter2D filter = new ContactFilter2D();
            filter.SetLayerMask(shootableLayers);
            filter.useTriggers = true;
            if (tolerance > 0f) Physics2D.OverlapCircle(worldPosition, tolerance, filter, hitBuffer);
            else Physics2D.OverlapPoint(worldPosition, filter, hitBuffer);

            FishingCollectible foremost = null;
            float nearestDepth = float.PositiveInfinity;
            int foremostSortingOrder = int.MinValue;
            for (int i = 0; i < hitBuffer.Count; i++)
            {
                FishingCollectible candidate = hitBuffer[i] != null
                    ? hitBuffer[i].GetComponentInParent<FishingCollectible>() : null;
                if (candidate == null || !candidate.IsAirborne || candidate.IsResolved) continue;
                SpriteRenderer sprite = candidate.GetComponentInChildren<SpriteRenderer>();
                int sortingOrder = sprite != null ? sprite.sortingOrder : 0;
                float depth = worldCamera != null
                    ? Mathf.Abs(candidate.transform.position.z - worldCamera.transform.position.z)
                    : Mathf.Abs(candidate.transform.position.z);
                if (sortingOrder > foremostSortingOrder ||
                    (sortingOrder == foremostSortingOrder && depth < nearestDepth))
                {
                    foremostSortingOrder = sortingOrder;
                    nearestDepth = depth;
                    foremost = candidate;
                }
            }
            return foremost;
        }

        private void UpdateReload()
        {
            if (reloadRemaining <= 0f) return;
            reloadRemaining = Mathf.Max(0f, reloadRemaining - Time.deltaTime);
            if (reloadRemaining == 0f)
            {
                CurrentRounds = EffectiveMagazineCapacity;
                AmmunitionChanged?.Invoke(CurrentRounds);
            }
            RefreshHud();
        }

        private void BeginCompletion()
        {
            if (IsCompleting || completionEmitted) return;
            IsCompleting = true;
            triggerHeld = false;
            reloadRemaining = 0f;
            SetHudVisible(false);
            if (cameraFollow != null) cameraFollow.RestoreFromShootout(FinishCompletion);
            else FinishCompletion();
        }

        private void FinishCompletion()
        {
            if (completionEmitted) return;
            completionEmitted = true;
            IsActive = false;
            IsCompleting = false;
            FishingRunSummary summary = runController.FinalizeCurrentRun();
            ShootoutFinalized?.Invoke(summary);
            ShootoutCompleted?.Invoke();
            // Without a results screen, do not throw away a qualifying result whose save still needs a retry.
            if (!runController.HasResultsPresenter &&
                (!summary.ReachedMapBottom || runController.IsMapCompleted(runController.ActiveMap))) runController.PrepareRun();
        }

        private void OnPointerPerformed(InputAction.CallbackContext context)
        {
            if (!IsActive || IsCompleting || pointerPositionAction == null) return;
            bool isTouch = context.control != null && context.control.device is Touchscreen;
            if (EquippedWeaponId == "laser")
            {
                SetTriggerHeld(true, pointerPositionAction.ReadValue<Vector2>(), isTouch);
                return;
            }
            TryShootScreenPosition(pointerPositionAction.ReadValue<Vector2>(), isTouch);
        }

        private void UpdateCrosshair()
        {
            if (crosshair != null && pointerPositionAction != null)
                crosshair.position = pointerPositionAction.ReadValue<Vector2>();
        }

        private void BindInput()
        {
            if (!isActiveAndEnabled || inputActions == null || pointerPressAction != null) return;
            pointerPositionAction = inputActions.FindAction(pointerPositionActionPath, false);
            pointerPressAction = inputActions.FindAction(pointerPressActionPath, false);
            if (pointerPositionAction == null || pointerPressAction == null)
            {
                Debug.LogError("Airborne shootout pointer actions were not found.", this);
                return;
            }
            enabledPointerPositionAction = EnableIfNeeded(pointerPositionAction);
            enabledPointerPressAction = EnableIfNeeded(pointerPressAction);
            pointerPressAction.performed += OnPointerPerformed;
            pointerPressAction.canceled += OnPointerCanceled;
        }

        private void UnbindInput()
        {
            if (pointerPressAction != null) pointerPressAction.performed -= OnPointerPerformed;
            if (pointerPressAction != null) pointerPressAction.canceled -= OnPointerCanceled;
            triggerHeld = false;
            if (enabledPointerPositionAction) pointerPositionAction?.Disable();
            if (enabledPointerPressAction) pointerPressAction?.Disable();
            enabledPointerPositionAction = false;
            enabledPointerPressAction = false;
            pointerPositionAction = null;
            pointerPressAction = null;
        }

        private static bool EnableIfNeeded(InputAction action)
        {
            if (action == null || action.enabled) return false;
            action.Enable();
            return true;
        }

        private void OnPhaseChanged(FishingPhase phase)
        {
            if (phase != FishingPhase.PreDive) return;
            IsActive = false;
            IsCompleting = false;
            TotalLaunchWeight = 0f;
            LastLaunchVelocityScale = 0f;
            airborneItems.Clear();
            unresolvedFish.Clear();
            fishThatClearedSurface.Clear();
            CurrentTarget = null;
            SetHudVisible(false);
        }

        private void OnSurfaceLaunchRequested() => BeginAirborneShootout();

        private void SubscribeToRunController()
        {
            if (!isActiveAndEnabled || runController == null) return;
            runController.PhaseChanged -= OnPhaseChanged;
            runController.PhaseChanged += OnPhaseChanged;
            runController.SurfaceLaunchRequested -= OnSurfaceLaunchRequested;
            runController.SurfaceLaunchRequested += OnSurfaceLaunchRequested;
        }

        private void UnsubscribeFromRunController()
        {
            if (runController == null) return;
            runController.PhaseChanged -= OnPhaseChanged;
            runController.SurfaceLaunchRequested -= OnSurfaceLaunchRequested;
        }

        private void ResetRuntimeState()
        {
            airborneItems.Clear();
            unresolvedFish.Clear();
            fishThatClearedSurface.Clear();
            CurrentTarget = null;
            IsCompleting = false;
            completionEmitted = false;
            reloadRemaining = 0f;
            triggerHeld = false;
            nextLaserShotTime = 0f;
        }

        private static int CountLaunchableItems(IReadOnlyList<FishingCollectible> items)
        {
            int count = 0;
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null && items[i].IsCaught) count++;
            return count;
        }

        private void SetHudVisible(bool visible)
        {
            if (shootoutHud == null) return;
            shootoutHud.alpha = visible ? 1f : 0f;
            shootoutHud.interactable = false;
            shootoutHud.blocksRaycasts = false;
        }

        private void RefreshHud()
        {
            if (ammunitionLabel != null) ammunitionLabel.text = EquippedWeaponId == "laser"
                ? "LASER  ∞" : $"{EquippedWeaponId.ToUpperInvariant()}  {CurrentRounds} / {EffectiveMagazineCapacity}";
            if (reloadLabel != null) reloadLabel.text = IsReloading ? "RELOADING" : string.Empty;
        }

        private float GetTargetHeightAboveSurface(FishingCollectible target)
        {
            if (target == null || runController == null) return 0f;
            float targetY = target.AirborneBody != null
                ? target.AirborneBody.position.y
                : target.transform.position.y;
            return Mathf.Max(0f, targetY - runController.SurfaceY);
        }

        private void CreateRuntimeHud()
        {
            GameObject canvasObject = new GameObject("Airborne Shootout HUD", typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720f, 1280f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            shootoutHud = canvasObject.GetComponent<CanvasGroup>();

            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            TextMeshProUGUI crosshairText = CreateText("Crosshair", canvas.transform, font, "+", 26,
                TextAlignmentOptions.Center, new Vector2(32f, 32f));
            crosshair = crosshairText.rectTransform;
            crosshairText.raycastTarget = false;

            ammunitionLabel = CreateText("Ammunition", canvas.transform, font, "7 / 7", 22,
                TextAlignmentOptions.Right, new Vector2(160f, 36f));
            PositionBottomRight(ammunitionLabel.rectTransform, new Vector2(-30f, 30f));
            reloadLabel = CreateText("Reload", canvas.transform, font, string.Empty, 18,
                TextAlignmentOptions.Right, new Vector2(160f, 30f));
            PositionBottomRight(reloadLabel.rectTransform, new Vector2(-30f, 66f));
            SetHudVisible(false);
        }

        private static void PositionBottomRight(RectTransform rect, Vector2 position)
        {
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = position;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, TMP_FontAsset font, string value,
            int size, TextAlignmentOptions alignment, Vector2 dimensions)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;
            text.enableAutoSizing = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;
            text.rectTransform.sizeDelta = dimensions;
            return text;
        }

        private void OnValidate()
        {
            magazineCapacity = Mathf.Max(1, magazineCapacity);
            pistolDamage = Mathf.Max(1, pistolDamage);
            reloadDuration = Mathf.Max(0.01f, reloadDuration);
            mobileHitTolerancePixels = Mathf.Max(0f, mobileHitTolerancePixels);
            surfaceCrossingTolerance = Mathf.Max(0f, surfaceCrossingTolerance);
            sideBoundaryInset = Mathf.Max(0f, sideBoundaryInset);
            sideBoundaryBounce = Mathf.Clamp01(sideBoundaryBounce);
        }
    }
}
