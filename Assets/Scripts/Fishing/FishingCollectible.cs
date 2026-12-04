using UnityEngine;

namespace Fishapocalypse.Fishing
{
    public enum FishingCollectibleKind
    {
        Fish,
        SoftHazard
    }

    [DisallowMultipleComponent]
    public sealed class FishingCollectible : MonoBehaviour
    {
        [SerializeField] private FishingCollectibleKind kind = FishingCollectibleKind.Fish;
        [SerializeField] private string contentId = "small_fry";

        [SerializeField] private string displayName = "Small Fry";
        [SerializeField, Min(0.01f)] private float weight = 0.5f;
        [Tooltip("Base health of this species before map difficulty is applied.")]
        [SerializeField, Min(1)] private int maxHealth = 1;
        [SerializeField, Min(0)] private int fishReward = 10;
        [SerializeField, Min(0)] private int softHazardCashPenalty = 5;

        private Transform originalParent;
        private Vector3 originalPosition;
        private Quaternion originalRotation;
        private Vector3 originalScale;
        private Collider2D[] colliders;
        private Rigidbody2D airborneBody;
        private FishingRunConfig presentationConfig;
        private int attachmentIndex;
        private Vector3 reelLocalVelocity;
        private float reelAngularVelocity;
        private float reelPresentationTime;
        private int spawnMaxHealth;

        public FishingCollectibleKind Kind => kind;
        public string ContentId => string.IsNullOrWhiteSpace(contentId) ? displayName : contentId;

        public string DisplayName => displayName;
        public float Weight => weight;
        public bool IsCaught { get; private set; }
        public bool IsAirborne { get; private set; }
        public Rigidbody2D AirborneBody => airborneBody;
        public int BaseMaxHealth => Mathf.Max(1, maxHealth);
        public int MaxHealth => spawnMaxHealth > 0 ? spawnMaxHealth : BaseMaxHealth;
        public int CurrentHealth { get; private set; }
        public int FishReward => fishReward;
        public int SoftHazardCashPenalty => softHazardCashPenalty;
        public bool IsResolved { get; private set; }
        public bool IsEliminated { get; private set; }
        public bool HasEscaped { get; private set; }
        public bool IsReelPresentationActive { get; private set; }
        public string RunSourceId { get; private set; } = string.Empty;

        private void Awake()
        {
            // An inactive pooled clone may already have been initialized for this cast.
            ResetCombatState();
        }

        private void LateUpdate()
        {
            if (!IsCaught || IsAirborne || !IsReelPresentationActive || presentationConfig == null)
            {
                return;
            }

            float deltaTime = Mathf.Min(Time.deltaTime, 0.05f);
            reelPresentationTime += deltaTime;
            Vector3 target = presentationConfig.GetReelHangLocalPosition(attachmentIndex);
            target.z = attachmentIndex * presentationConfig.CaughtItemDepthSpacing;
            float swayPhase = reelPresentationTime * presentationConfig.ReelSwayFrequency + attachmentIndex * 0.85f;
            target.x += Mathf.Sin(swayPhase) * presentationConfig.ReelSwayAmplitude;

            Vector3 displacement = target - transform.localPosition;
            reelLocalVelocity += displacement * (presentationConfig.ReelSpringStrength * deltaTime);
            reelLocalVelocity *= Mathf.Exp(-presentationConfig.ReelDamping * deltaTime);
            transform.localPosition += reelLocalVelocity * deltaTime;

            float targetAngle = Mathf.Clamp(
                -reelLocalVelocity.x * 30f,
                -presentationConfig.ReelMaximumTilt,
                presentationConfig.ReelMaximumTilt);
            float angle = Mathf.SmoothDampAngle(
                transform.localEulerAngles.z,
                targetAngle,
                ref reelAngularVelocity,
                0.1f,
                Mathf.Infinity,
                deltaTime);
            transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        public void Configure(FishingCollectibleKind collectibleKind, string itemName, float itemWeight)
        {
            kind = collectibleKind;
            displayName = itemName;
            weight = Mathf.Max(0.01f, itemWeight);
            InitializeSpawnHealth(1f);
        }

        public void ConfigureCombat(int health, int reward, int hazardPenalty)
        {
            maxHealth = Mathf.Max(1, health);
            fishReward = Mathf.Max(0, reward);
            softHazardCashPenalty = Mathf.Max(0, hazardPenalty);
            InitializeSpawnHealth(1f);
        }

        internal void InitializeSpawnHealth(float fishHealthMultiplier)
        {
            spawnMaxHealth = kind == FishingCollectibleKind.Fish
                ? Mathf.Max(1, Mathf.CeilToInt(BaseMaxHealth * fishHealthMultiplier))
                : BaseMaxHealth;
            ResetCombatState();
        }

        public void AssignRunSourceId(string sourceId)
        {
            RunSourceId = sourceId ?? string.Empty;
        }

        public bool TryAttach(
            Transform attachmentRoot,
            int itemIndex,
            FishingRunConfig runConfig)
        {
            if (IsCaught || attachmentRoot == null || runConfig == null)
            {
                return false;
            }

            originalParent = transform.parent;
            originalPosition = transform.position;
            originalRotation = transform.rotation;
            originalScale = transform.localScale;
            colliders = GetComponentsInChildren<Collider2D>(true);

            if (airborneBody != null)
            {
                airborneBody.linearVelocity = Vector2.zero;
                airborneBody.angularVelocity = 0f;
                airborneBody.simulated = false;
            }

            IsCaught = true;
            IsAirborne = false;
            IsReelPresentationActive = false;
            presentationConfig = runConfig;
            attachmentIndex = Mathf.Max(0, itemIndex);
            reelLocalVelocity = Vector3.zero;
            reelAngularVelocity = 0f;
            reelPresentationTime = 0f;
            ResetCombatState();
            SetCollidersEnabled(false);
            transform.SetParent(attachmentRoot, false);

            Vector2 backPosition = runConfig.GetCaughtBackLocalPosition(attachmentIndex);
            transform.localPosition = new Vector3(
                backPosition.x, backPosition.y, attachmentIndex * runConfig.CaughtItemDepthSpacing);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * runConfig.CaughtItemScale;
            return true;
        }

        public void BeginReelPresentation()
        {
            if (!IsCaught || IsAirborne || presentationConfig == null) return;

            IsReelPresentationActive = true;
            reelLocalVelocity = new Vector3(
                attachmentIndex % 2 == 0 ? -presentationConfig.ReelSwayAmplitude : presentationConfig.ReelSwayAmplitude,
                0f,
                0f);
            reelAngularVelocity = 0f;
            reelPresentationTime = 0f;
        }

        public bool TryLaunch(
            Transform launchParent,
            Vector2 velocity,
            float gravityScale,
            float angularVelocity)
        {
            if (!IsCaught || IsAirborne)
            {
                return false;
            }

            transform.SetParent(launchParent, true);
            transform.localScale = originalScale;
            IsReelPresentationActive = false;
            reelLocalVelocity = Vector3.zero;
            reelAngularVelocity = 0f;
            SetCollidersEnabled(true);

            if (airborneBody == null)
            {
                airborneBody = gameObject.GetComponent<Rigidbody2D>();
                if (airborneBody == null)
                {
                    airborneBody = gameObject.AddComponent<Rigidbody2D>();
                }
            }

            airborneBody.simulated = false;
            airborneBody.bodyType = RigidbodyType2D.Dynamic;
            airborneBody.gravityScale = Mathf.Max(0f, gravityScale);
            airborneBody.mass = weight;
            airborneBody.constraints = RigidbodyConstraints2D.None;
            airborneBody.interpolation = RigidbodyInterpolation2D.Interpolate;
            airborneBody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            airborneBody.position = transform.position;
            airborneBody.SetRotation(transform.eulerAngles.z);
            airborneBody.simulated = true;
            airborneBody.linearVelocity = velocity;
            airborneBody.angularVelocity = angularVelocity;
            IsAirborne = true;
            return true;
        }

        public bool TryApplyPistolDamage(int damage, out bool eliminated)
        {
            eliminated = false;
            if (kind != FishingCollectibleKind.Fish || !IsAirborne || IsResolved || damage <= 0)
            {
                return false;
            }

            CurrentHealth = Mathf.Max(0, CurrentHealth - damage);
            if (CurrentHealth == 0)
            {
                IsResolved = true;
                IsEliminated = true;
                eliminated = true;
            }

            return true;
        }

        public bool TryMarkEscaped()
        {
            if (kind != FishingCollectibleKind.Fish || !IsAirborne || IsResolved)
            {
                return false;
            }

            IsResolved = true;
            HasEscaped = true;
            return true;
        }

        public bool TryGetColliderBounds(out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            if (colliders == null)
            {
                colliders = GetComponentsInChildren<Collider2D>(true);
            }

            for (int i = 0; i < colliders.Length; i++)
            {
                Collider2D itemCollider = colliders[i];
                if (itemCollider == null || !itemCollider.enabled)
                {
                    continue;
                }

                if (!found)
                {
                    bounds = itemCollider.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(itemCollider.bounds);
                }
            }

            return found;
        }

        public void ResetCollection()
        {
            if (!IsCaught)
            {
                return;
            }

            if (airborneBody != null)
            {
                airborneBody.linearVelocity = Vector2.zero;
                airborneBody.angularVelocity = 0f;
                airborneBody.simulated = false;
                airborneBody.bodyType = RigidbodyType2D.Kinematic;
                airborneBody.gravityScale = 0f;
                airborneBody.constraints = RigidbodyConstraints2D.FreezeRotation;
            }

            transform.SetParent(originalParent, true);
            transform.position = originalPosition;
            transform.rotation = originalRotation;
            transform.localScale = originalScale;

            if (airborneBody != null)
            {
                airborneBody.position = originalPosition;
                airborneBody.SetRotation(originalRotation.eulerAngles.z);
                airborneBody.simulated = true;
            }

            SetCollidersEnabled(true);
            IsAirborne = false;
            IsCaught = false;
            IsReelPresentationActive = false;
            presentationConfig = null;
            reelLocalVelocity = Vector3.zero;
            reelAngularVelocity = 0f;
            reelPresentationTime = 0f;
            ResetCombatState();
            RunSourceId = string.Empty;
            gameObject.SetActive(true);
        }

        private void ResetCombatState()
        {
            CurrentHealth = MaxHealth;
            IsResolved = false;
            IsEliminated = false;
            HasEscaped = false;
        }

        private void SetCollidersEnabled(bool value)
        {
            if (colliders == null)
            {
                return;
            }

            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    colliders[i].enabled = value;
                }
            }
        }

        private void OnValidate()
        {
            weight = Mathf.Max(0.01f, weight);
            maxHealth = Mathf.Max(1, maxHealth);
            fishReward = Mathf.Max(0, fishReward);
            softHazardCashPenalty = Mathf.Max(0, softHazardCashPenalty);
        }
    }
}
