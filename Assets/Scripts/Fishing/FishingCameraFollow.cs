using System;
using UnityEngine;

namespace Fishapocalypse.Fishing
{
    public sealed class FishingCameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private FishingRunController runController;
        [Tooltip("Distance in metres to look below the grapple. Positive values frame the grapple above center, revealing more water ahead.")]
        [SerializeField, Min(0f)] private float verticalLookAhead = 1.5f;
        [SerializeField, Min(0.01f)] private float smoothTime = 0.2f;
        [Tooltip("Seconds to ease from the current framing into centered reel follow. Zero centers immediately.")]
        [SerializeField, Min(0f)] private float reelTransitionDuration = 0.35f;
        [Tooltip("Seconds to ease into a new airborne fish's framing while tracking its movement immediately. Zero centers immediately.")]
        [SerializeField, Min(0f)] private float shootoutTransitionDuration = 0.2f;
        [SerializeField, Min(0f)] private float tensionShakeMagnitude = 0.06f;
        [SerializeField, Min(0.01f)] private float tensionShakeFrequency = 22f;

        private Vector3 surfaceCameraPosition;
        private float smoothedY;
        private float verticalVelocity;
        private Vector2 currentShakeOffset;
        private Transform shootoutTarget;
        private Vector3 preShootoutPosition;
        private float shootoutVelocity;
        private float shootoutStartOffset;
        private float shootoutTransitionElapsed;
        private Action restoreCompleted;
        private bool wasReeling;
        private Vector2 reelStartOffset;
        private float reelTransitionElapsed;

        public bool IsTensionShakeActive =>
            runController != null &&
            runController.Phase == FishingPhase.Reeling &&
            tensionShakeMagnitude > 0f;
        public Vector2 CurrentShakeOffset => currentShakeOffset;
        public float TensionShakeMagnitude => tensionShakeMagnitude;
        public bool IsShootoutMode { get; private set; }
        public bool IsRestoringShootout { get; private set; }
        public Transform ShootoutTarget => shootoutTarget;

        private void Awake()
        {
            CaptureSurfaceCameraPosition();
        }

        private void LateUpdate()
        {
            if (IsShootoutMode || IsRestoringShootout)
            {
                wasReeling = false;
                UpdateShootoutCamera();
                return;
            }

            if (target == null)
            {
                return;
            }

            bool isReeling = runController != null && runController.Phase == FishingPhase.Reeling;
            Vector2 reelOffset = Vector2.zero;
            if (isReeling)
            {
                if (!wasReeling)
                {
                    reelStartOffset = (Vector2)(transform.position - target.position) - currentShakeOffset;
                    reelTransitionElapsed = 0f;
                }
                else
                {
                    reelTransitionElapsed += Time.deltaTime;
                }

                // Tween only the framing offset, so a fast-moving grapple never outruns follow.
                float progress = reelTransitionDuration > 0f
                    ? Mathf.Clamp01(reelTransitionElapsed / reelTransitionDuration)
                    : 1f;
                reelOffset = Vector2.Lerp(reelStartOffset, Vector2.zero, Mathf.SmoothStep(0f, 1f, progress));
                smoothedY = target.position.y + reelOffset.y;
                verticalVelocity = 0f;
            }
            else
            {
                float targetY = runController != null ? runController.HookPosition.y : target.position.y;
                float desiredY = Mathf.Min(surfaceCameraPosition.y, targetY - verticalLookAhead);
                smoothedY = Mathf.SmoothDamp(smoothedY, desiredY, ref verticalVelocity, smoothTime);
            }

            wasReeling = isReeling;
            currentShakeOffset = Vector2.zero;
            if (IsTensionShakeActive)
            {
                float tensionTime = Time.unscaledTime * tensionShakeFrequency;
                currentShakeOffset = new Vector2(
                    Mathf.Sin(tensionTime) * tensionShakeMagnitude * 0.7f,
                    Mathf.Sin(tensionTime * 1.47f + 0.8f) * tensionShakeMagnitude * 0.5f);
            }

            Vector3 position = surfaceCameraPosition;
            if (isReeling) position.x = target.position.x + reelOffset.x;
            position.x += currentShakeOffset.x;
            position.y = smoothedY + currentShakeOffset.y;
            transform.position = position;
        }

        public void BeginShootoutFollow()
        {
            preShootoutPosition = transform.position;
            shootoutVelocity = 0f;
            shootoutTarget = null;
            restoreCompleted = null;
            IsShootoutMode = true;
            IsRestoringShootout = false;
            currentShakeOffset = Vector2.zero;
        }

        public void SetShootoutTarget(Transform newTarget)
        {
            if (IsShootoutMode && shootoutTarget != newTarget)
            {
                shootoutTarget = newTarget;
                shootoutStartOffset = newTarget != null ? transform.position.y - newTarget.position.y : 0f;
                shootoutTransitionElapsed = 0f;
            }
        }

        public void RestoreFromShootout(Action onCompleted)
        {
            if (!IsShootoutMode && !IsRestoringShootout)
            {
                onCompleted?.Invoke();
                return;
            }

            shootoutTarget = null;
            IsShootoutMode = false;
            IsRestoringShootout = true;
            restoreCompleted = onCompleted;
        }

        private void UpdateShootoutCamera()
        {
            Vector3 current = transform.position;
            float desiredY = IsRestoringShootout
                ? preShootoutPosition.y
                : shootoutTarget != null ? shootoutTarget.position.y : current.y;
            current.x = preShootoutPosition.x;
            current.z = preShootoutPosition.z;
            if (IsRestoringShootout)
            {
                current.y = Mathf.SmoothDamp(current.y, desiredY, ref shootoutVelocity, smoothTime);
            }
            else if (shootoutTarget != null)
            {
                // Ease the framing offset, not the moving fish: damping its position trails fast launches.
                shootoutTransitionElapsed += Time.deltaTime;
                float progress = shootoutTransitionDuration > 0f
                    ? Mathf.Clamp01(shootoutTransitionElapsed / shootoutTransitionDuration)
                    : 1f;
                current.y = desiredY + Mathf.Lerp(shootoutStartOffset, 0f, Mathf.SmoothStep(0f, 1f, progress));
            }
            transform.position = current;

            if (!IsRestoringShootout || Mathf.Abs(current.y - desiredY) > 0.01f)
            {
                return;
            }

            transform.position = preShootoutPosition;
            IsRestoringShootout = false;
            shootoutVelocity = 0f;
            Action callback = restoreCompleted;
            restoreCompleted = null;
            callback?.Invoke();
        }

        public void Configure(Transform followTarget, FishingRunController controller = null)
        {
            target = followTarget;
            runController = controller;
            CaptureSurfaceCameraPosition();
        }

        private void CaptureSurfaceCameraPosition()
        {
            wasReeling = false;
            reelTransitionElapsed = 0f;
            reelStartOffset = Vector2.zero;
            surfaceCameraPosition = transform.position;
            smoothedY = surfaceCameraPosition.y;
            verticalVelocity = 0f;
            currentShakeOffset = Vector2.zero;
        }
    }
}
