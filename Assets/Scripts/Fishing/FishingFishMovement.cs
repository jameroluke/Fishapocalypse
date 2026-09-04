using UnityEngine;

namespace Fishapocalypse.Fishing
{
    public enum FishingFishMovementPattern
    {
        Steady,
        Surge,
        Dart
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(FishingCollectible))]
    public sealed class FishingFishMovement : MonoBehaviour
    {
        [SerializeField] private FishingFishMovementPattern pattern = FishingFishMovementPattern.Steady;
        [SerializeField, Min(0f)] private float movementSpeed = 1.5f;
        [SerializeField, Min(0.01f)] private float patternFrequency = 1.5f;
        [SerializeField, Range(0.05f, 0.95f)] private float dartActiveRatio = 0.3f;
        [SerializeField, Range(0f, 1f)] private float slowSpeedRatio = 0.35f;

        private FishingCollectible collectible;
        private float leftBoundary;
        private float rightBoundary;
        private float direction = 1f;
        private float patternTime;
        private bool isMovementActive;

        public FishingFishMovementPattern Pattern => pattern;
        public float MovementSpeed => movementSpeed;
        public float CurrentHorizontalSpeed { get; private set; }
        public bool IsMovementActive =>
            isMovementActive &&
            collectible != null &&
            collectible.Kind == FishingCollectibleKind.Fish &&
            !collectible.IsCaught &&
            !collectible.IsAirborne;

        private void Awake()
        {
            collectible = GetComponent<FishingCollectible>();
        }

        private void Update()
        {
            if (!IsMovementActive)
            {
                CurrentHorizontalSpeed = 0f;
                return;
            }

            float deltaTime = Mathf.Min(Time.deltaTime, 0.05f);
            patternTime += deltaTime;
            float speedMultiplier = GetSpeedMultiplier();
            CurrentHorizontalSpeed = direction * movementSpeed * speedMultiplier;

            Vector3 position = transform.position;
            position.x += CurrentHorizontalSpeed * deltaTime;
            if (position.x <= leftBoundary)
            {
                position.x = leftBoundary;
                SetDirection(1f);
            }
            else if (position.x >= rightBoundary)
            {
                position.x = rightBoundary;
                SetDirection(-1f);
            }

            transform.position = position;
        }

        public void BeginMovement(float minimumX, float maximumX, float initialDirection)
        {
            leftBoundary = Mathf.Min(minimumX, maximumX);
            rightBoundary = Mathf.Max(minimumX, maximumX);
            patternTime = 0f;
            isMovementActive = true;
            SetDirection(initialDirection);
        }

        public void StopMovement()
        {
            isMovementActive = false;
            CurrentHorizontalSpeed = 0f;
            patternTime = 0f;
        }

        private float GetSpeedMultiplier()
        {
            switch (pattern)
            {
                case FishingFishMovementPattern.Surge:
                    float wave = Mathf.Sin(patternTime * patternFrequency * Mathf.PI * 2f) * 0.5f + 0.5f;
                    return Mathf.Lerp(slowSpeedRatio, 1f, wave);
                case FishingFishMovementPattern.Dart:
                    float cycle = Mathf.Repeat(patternTime * patternFrequency, 1f);
                    return cycle < dartActiveRatio ? 1f : slowSpeedRatio;
                default:
                    return 1f;
            }
        }

        private void SetDirection(float newDirection)
        {
            direction = newDirection < 0f ? -1f : 1f;
            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * direction;
            transform.localScale = scale;
        }

        private void OnDisable()
        {
            StopMovement();
        }

        private void OnValidate()
        {
            movementSpeed = Mathf.Max(0f, movementSpeed);
            patternFrequency = Mathf.Max(0.01f, patternFrequency);
            dartActiveRatio = Mathf.Clamp(dartActiveRatio, 0.05f, 0.95f);
            slowSpeedRatio = Mathf.Clamp01(slowSpeedRatio);
        }
    }
}
