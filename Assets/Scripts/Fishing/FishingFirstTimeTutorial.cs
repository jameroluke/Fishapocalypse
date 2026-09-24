using System;
using System.Collections;
using Fishapocalypse.Platform;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    public enum FishingTutorialStep
    {
        None,
        FishingFish,
        FishingSoftHazard,
        FishingHardObstacle,
        ShootoutFish,
        ShootoutHazard
    }

    [DisallowMultipleComponent, DefaultExecutionOrder(100)]
    public sealed class FishingFirstTimeTutorial : MonoBehaviour
    {
        [SerializeField] private FishingRunController runController;
        [SerializeField] private FishingAirborneShootoutController shootoutController;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private FishingTutorialHighlight fishHighlight;
        [SerializeField] private FishingTutorialHighlight obstacleHighlight;
        [SerializeField] private FishingTutorialHighlight hardObstacleHighlight;
        [SerializeField] private CanvasGroup backdrop;
        [SerializeField] private TextMeshProUGUI titleLabel;
        [SerializeField] private TextMeshProUGUI instructionLabel;
        [SerializeField] private Button continueButton;
        [SerializeField] private RectTransform castButton;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private string progressKey = "Fishapocalypse.Tutorial.v3";

        [Header("Instructions")]
        [SerializeField, TextArea] private string fishingInstruction =
            "Drag left or right to catch fish.\nUse A / D or arrow keys on keyboard.";
        [SerializeField, TextArea] private string softHazardInstruction = "Avoid trash. It gets caught on your line.";
        [SerializeField, TextArea] private string hardObstacleInstruction = "Avoid rocks and mines. They end your dive.";
        [SerializeField, TextArea] private string shootoutInstruction = "Press on the fish to shoot them and earn coins.";
        [SerializeField, TextArea] private string airborneHazardInstruction = "Do not shoot hazards. They cost coins.";

        [Header("Visual Guidance")]
        [SerializeField, Min(0.05f)] private float scanInterval = 0.2f;
        [SerializeField, Min(0f)] private float fishingLeadDistance = 0.65f;
        [SerializeField, Min(0f)] private float minimumAirborneHeight = 0.8f;
        [SerializeField, Min(0f)] private float highlightPadding = 20f;
        [SerializeField, Min(1f)] private float minimumDiameter = 88f;
        [SerializeField] private Rect usableViewport = new Rect(0.1f, 0.3f, 0.8f, 0.48f);

        private readonly bool[] completed = new bool[6];
        private InputAction pointerPosition, pointerPress;
        private bool ownsPosition, ownsPress;
        private IDisposable pause;
        private FishingCollectible targetFish, softHazardTarget;
        private FishingHardObstacle hardObstacleTarget;
        private float nextScan;
        private Vector3 castScale = Vector3.one;
        private GameObject previousSelection;
        private Coroutine selectButtonRoutine;

        public FishingTutorialStep ActiveStep { get; private set; }
        public bool IsShowing => ActiveStep != FishingTutorialStep.None;
        public bool IsPaused => pause != null;
        public FishingCollectible TargetFish => targetFish;
        public FishingCollectible SoftHazardTarget => softHazardTarget;
        public FishingHardObstacle HardObstacleTarget => hardObstacleTarget;
        public Transform ObstacleTarget => ActiveStep == FishingTutorialStep.FishingHardObstacle
            ? hardObstacleTarget != null ? hardObstacleTarget.transform : null
            : softHazardTarget != null ? softHazardTarget.transform : null;

        private void OnEnable() => Bind();
        private void OnDisable()
        {
            Unbind();
            Hide();
            if (castButton != null) castButton.localScale = castScale;
        }

        public void Configure(FishingRunController run, FishingAirborneShootoutController shootout,
            Camera camera, FishingTutorialHighlight fishHighlight, FishingTutorialHighlight obstacleHighlight,
            InputActionAsset actions = null, RectTransform castButton = null,
            string progressKey = "Fishapocalypse.Tutorial.v3",
            FishingTutorialHighlight hardObstacleHighlight = null, CanvasGroup backdrop = null,
            TextMeshProUGUI title = null, TextMeshProUGUI instruction = null, Button continueButton = null)
        {
            Unbind();
            Hide();
            if (this.castButton != null) this.castButton.localScale = castScale;
            runController = run;
            shootoutController = shootout;
            worldCamera = camera;
            this.fishHighlight = fishHighlight;
            this.obstacleHighlight = obstacleHighlight;
            this.hardObstacleHighlight = hardObstacleHighlight;
            this.backdrop = backdrop;
            titleLabel = title;
            instructionLabel = instruction;
            this.continueButton = continueButton;
            inputActions = actions;
            this.castButton = castButton;
            this.progressKey = progressKey;
            if (isActiveAndEnabled) Bind();
        }

        private void Bind()
        {
            for (int i = 1; i < completed.Length; i++)
                completed[i] = PlayerPrefs.GetInt(KeyFor((FishingTutorialStep)i), 0) == 1;
            if (castButton != null) castScale = castButton.localScale;
            SetPresentationVisible(false);
            if (continueButton != null) continueButton.onClick.AddListener(ContinueTutorial);
            if (inputActions != null)
            {
                pointerPosition = inputActions.FindAction("Fishing/PointerPosition", false);
                pointerPress = inputActions.FindAction("Fishing/PointerPress", false);
                ownsPosition = EnableAction(pointerPosition);
                ownsPress = EnableAction(pointerPress);
            }
            if (runController == null) return;
            runController.PhaseChanged += OnPhaseChanged;
            OnPhaseChanged(runController.Phase);
        }

        private void Unbind()
        {
            if (runController != null) runController.PhaseChanged -= OnPhaseChanged;
            if (continueButton != null) continueButton.onClick.RemoveListener(ContinueTutorial);
            if (ownsPosition) pointerPosition?.Disable();
            if (ownsPress) pointerPress?.Disable();
            pointerPosition = pointerPress = null;
            ownsPosition = ownsPress = false;
        }

        private static bool EnableAction(InputAction action)
        {
            if (action == null || action.enabled) return false;
            action.Enable();
            return true;
        }

        private void OnPhaseChanged(FishingPhase phase)
        {
            Hide();
            nextScan = 0f;
        }

        private void Update()
        {
            if (runController == null) return;
            if (castButton != null)
            {
                float pulse = runController.Phase == FishingPhase.PreDive && !IsComplete(FishingTutorialStep.FishingFish)
                    ? 1f + 0.025f * Mathf.Sin(Time.unscaledTime * 3f) : 1f;
                castButton.localScale = castScale * pulse;
            }
            // Only a fresh press on the highlighted airborne fish can forward a shot.
            // Reading instructions is explicitly acknowledged with the UI button.
            if (ActiveStep == FishingTutorialStep.ShootoutFish && pointerPress != null)
                TryHandleGuidedInput(pointerPosition != null ? pointerPosition.ReadValue<Vector2>() : Vector2.zero,
                    pointerPress.WasPressedThisFrame(), 0f);
        }

        private void LateUpdate()
        {
            if (runController == null || worldCamera == null || fishHighlight == null) return;
            bool fishing = runController.Phase == FishingPhase.Descending;
            bool shooting = runController.Phase == FishingPhase.AirborneShootout &&
                shootoutController != null && shootoutController.IsActive && !shootoutController.IsCompleting;
            if (!fishing && !shooting) { if (IsShowing) Hide(); return; }

            if (IsShowing)
            {
                if (!PrimaryTargetIsValid(shooting)) { Hide(); nextScan = 0f; }
                else { RefreshHighlights(shooting); return; }
            }
            bool done = fishing
                ? IsComplete(FishingTutorialStep.FishingFish) && IsComplete(FishingTutorialStep.FishingSoftHazard) &&
                    IsComplete(FishingTutorialStep.FishingHardObstacle)
                : IsComplete(FishingTutorialStep.ShootoutFish) && IsComplete(FishingTutorialStep.ShootoutHazard);
            if (done || Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + scanInterval;
            FindTargets(shooting);
            FishingTutorialStep step = ChooseStep(shooting);
            if (step != FishingTutorialStep.None) Show(step, shooting);
        }

        private FishingTutorialStep ChooseStep(bool shooting)
        {
            if (shooting)
            {
                // Read the hazard warning before forwarding a shot that could end the shootout.
                if (softHazardTarget != null && !IsComplete(FishingTutorialStep.ShootoutHazard))
                    return FishingTutorialStep.ShootoutHazard;
                if (targetFish != null && !shootoutController.IsReloading && !IsComplete(FishingTutorialStep.ShootoutFish))
                    return FishingTutorialStep.ShootoutFish;
            }
            else
            {
                if (targetFish != null && !IsComplete(FishingTutorialStep.FishingFish))
                    return FishingTutorialStep.FishingFish;
                if (softHazardTarget != null && !IsComplete(FishingTutorialStep.FishingSoftHazard))
                    return FishingTutorialStep.FishingSoftHazard;
                if (hardObstacleTarget != null && !IsComplete(FishingTutorialStep.FishingHardObstacle))
                    return FishingTutorialStep.FishingHardObstacle;
            }
            return FishingTutorialStep.None;
        }

        private void Show(FishingTutorialStep step, bool shooting)
        {
            ActiveStep = step;
            previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            pause = FishingGameplayPause.Pause();
            string title;
            string instruction;
            switch (step)
            {
                case FishingTutorialStep.FishingFish: title = "CATCH FISH"; instruction = fishingInstruction; break;
                case FishingTutorialStep.FishingSoftHazard: title = "AVOID TRASH"; instruction = softHazardInstruction; break;
                case FishingTutorialStep.FishingHardObstacle: title = "WATCH OUT"; instruction = hardObstacleInstruction; break;
                case FishingTutorialStep.ShootoutHazard: title = "AVOID HAZARDS"; instruction = airborneHazardInstruction; break;
                default: title = "SHOOT FISH"; instruction = shootoutInstruction; break;
            }
            if (titleLabel != null) titleLabel.text = title;
            if (instructionLabel != null) instructionLabel.text = instruction;
            if (continueButton != null) continueButton.gameObject.SetActive(step != FishingTutorialStep.ShootoutFish);
            SetPresentationVisible(true);
            RefreshHighlights(shooting);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (continueButton != null && continueButton.gameObject.activeSelf)
                selectButtonRoutine = StartCoroutine(SelectContinueNextFrame());
        }

        private IEnumerator SelectContinueNextFrame()
        {
            yield return null;
            if (IsShowing && EventSystem.current != null && continueButton.gameObject.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(continueButton.gameObject);
            selectButtonRoutine = null;
        }

        public void ContinueTutorial()
        {
            if (!IsPaused || ActiveStep == FishingTutorialStep.ShootoutFish) return;
            CompleteStep(ActiveStep);
            Hide();
            nextScan = 0f;
        }

        public bool TryHandleGuidedInput(Vector2 screenPosition, bool pointerPressed, float steering)
        {
            if (!IsPaused || ActiveStep != FishingTutorialStep.ShootoutFish || !pointerPressed ||
                targetFish == null || shootoutController == null || !ContainsScreenPoint(screenPosition)) return false;
            FishingCollectible fish = targetFish;
            ReleasePause();
            if (FishingPokiService.InputBlocked)
            {
                pause = FishingGameplayPause.Pause();
                return false;
            }
            // Gameplay callbacks already ran while paused. This forwards the press exactly once.
            if (!shootoutController.TryShootCollectible(fish))
            {
                pause = FishingGameplayPause.Pause();
                return false;
            }
            CompleteStep(FishingTutorialStep.ShootoutFish);
            Hide();
            nextScan = 0f;
            return true;
        }

        private bool ContainsScreenPoint(Vector2 screenPosition)
        {
            Canvas canvas = fishHighlight.canvas;
            Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(fishHighlight.rectTransform,
                screenPosition, eventCamera, out Vector2 local) &&
                local.sqrMagnitude <= Mathf.Pow(fishHighlight.rectTransform.rect.width * 0.5f, 2f);
        }

        private bool PrimaryTargetIsValid(bool shooting)
        {
            switch (ActiveStep)
            {
                case FishingTutorialStep.FishingSoftHazard:
                case FishingTutorialStep.ShootoutHazard: return EligibleCollectible(softHazardTarget, shooting);
                case FishingTutorialStep.FishingHardObstacle:
                    return hardObstacleTarget != null && hardObstacleTarget.gameObject.activeInHierarchy && InView(hardObstacleTarget.transform);
                default: return EligibleCollectible(targetFish, shooting);
            }
        }

        private void FindTargets(bool shooting)
        {
            targetFish = softHazardTarget = null;
            hardObstacleTarget = null;
            float fishDistance = float.PositiveInfinity, softDistance = float.PositiveInfinity, hardDistance = float.PositiveInfinity;
            foreach (FishingCollectible item in FindObjectsByType<FishingCollectible>(FindObjectsSortMode.None))
            {
                if (!EligibleCollectible(item, shooting)) continue;
                float distance = Vector2.Distance(item.transform.position, runController.HookPosition);
                if (item.Kind == FishingCollectibleKind.Fish && distance < fishDistance)
                { targetFish = item; fishDistance = distance; }
                else if (item.Kind == FishingCollectibleKind.SoftHazard && distance < softDistance)
                { softHazardTarget = item; softDistance = distance; }
            }
            if (shooting) return;
            foreach (FishingHardObstacle obstacle in FindObjectsByType<FishingHardObstacle>(FindObjectsSortMode.None))
            {
                if (!InView(obstacle.transform) || obstacle.transform.position.y > runController.HookPosition.y - fishingLeadDistance) continue;
                float distance = Vector2.Distance(obstacle.transform.position, runController.HookPosition);
                if (distance < hardDistance) { hardObstacleTarget = obstacle; hardDistance = distance; }
            }
        }

        private bool EligibleCollectible(FishingCollectible item, bool shooting)
        {
            if (item == null || !item.gameObject.activeInHierarchy || item.IsResolved || !InView(item.transform)) return false;
            return shooting ? item.IsAirborne && item.transform.position.y >= runController.SurfaceY + minimumAirborneHeight
                : !item.IsCaught && !item.IsAirborne && item.transform.position.y <= runController.HookPosition.y - fishingLeadDistance;
        }

        private bool InView(Transform target)
        {
            Vector3 viewport = worldCamera.WorldToViewportPoint(target.position);
            return viewport.z > 0f && usableViewport.Contains(viewport);
        }

        private void RefreshHighlights(bool shooting)
        {
            SetVisible(fishHighlight, false);
            SetVisible(obstacleHighlight, false);
            SetVisible(hardObstacleHighlight, false);
            if ((shooting || ActiveStep == FishingTutorialStep.FishingFish) && EligibleCollectible(targetFish, shooting))
                PlaceHighlight(fishHighlight, targetFish.transform);
            if ((shooting || ActiveStep == FishingTutorialStep.FishingSoftHazard) && EligibleCollectible(softHazardTarget, shooting))
                PlaceHighlight(obstacleHighlight, softHazardTarget.transform);
            if (ActiveStep == FishingTutorialStep.FishingHardObstacle && hardObstacleTarget != null)
                PlaceHighlight(hardObstacleHighlight, hardObstacleTarget.transform);
        }

        private void PlaceHighlight(FishingTutorialHighlight highlight, Transform target)
        {
            if (highlight == null) return;
            Bounds bounds = new Bounds(target.position, Vector3.one * 0.5f);
            Collider2D collider = target.GetComponent<Collider2D>();
            if (collider != null && collider.enabled)
            {
                bounds = collider.bounds;
                // Bounds use the physics pose; the transform follows the rendered, interpolated fish.
                bounds.center = collider.transform.TransformPoint(collider.offset);
            }
            else
            {
                SpriteRenderer sprite = target.GetComponentInChildren<SpriteRenderer>();
                if (sprite != null) bounds = sprite.bounds;
            }
            Vector2 center = worldCamera.WorldToScreenPoint(bounds.center);
            Vector2 extent = (Vector2)worldCamera.WorldToScreenPoint(bounds.max) - center;
            Canvas canvas = highlight.canvas;
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            float diameter = Mathf.Max(minimumDiameter,
                2f * Mathf.Max(Mathf.Abs(extent.x), Mathf.Abs(extent.y)) / scale + highlightPadding);
            Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)highlight.rectTransform.parent,
                center, eventCamera, out Vector2 local);
            highlight.rectTransform.anchoredPosition = local;
            highlight.rectTransform.sizeDelta = Vector2.one * diameter;
            SetVisible(highlight, true);
        }

        private bool IsComplete(FishingTutorialStep step) => completed[(int)step];
        private string KeyFor(FishingTutorialStep step) => progressKey + "." + step;
        private void CompleteStep(FishingTutorialStep step)
        {
            completed[(int)step] = true;
            PlayerPrefs.SetInt(KeyFor(step), 1);
            PlayerPrefs.Save();
        }

        private void Hide()
        {
            if (selectButtonRoutine != null) StopCoroutine(selectButtonRoutine);
            selectButtonRoutine = null;
            bool wasShowing = IsShowing;
            ActiveStep = FishingTutorialStep.None;
            ReleasePause();
            targetFish = softHazardTarget = null;
            hardObstacleTarget = null;
            SetPresentationVisible(false);
            if (wasShowing && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
            previousSelection = null;
        }

        private void SetPresentationVisible(bool visible)
        {
            if (backdrop != null)
            {
                backdrop.alpha = visible ? 1f : 0f;
                backdrop.interactable = visible;
                backdrop.blocksRaycasts = visible;
            }
            if (!visible)
            {
                SetVisible(fishHighlight, false);
                SetVisible(obstacleHighlight, false);
                SetVisible(hardObstacleHighlight, false);
            }
        }

        private void ReleasePause() { pause?.Dispose(); pause = null; }
        private static void SetVisible(FishingTutorialHighlight highlight, bool visible)
        { if (highlight != null) highlight.enabled = visible; }
    }
}
