using UnityEngine;

namespace Fishapocalypse.Fishing
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class FishingHookMotor : MonoBehaviour
    {
        [SerializeField] private Transform hookVisual;

        private Rigidbody2D hookBody;
        private float descentSpeed;
        private float descentFloorY;
        private float reelSpeed;
        private float reelTargetY;
        private float reelTargetX;
        private float reelStartX;
        private float reelCenterDuration;
        private float reelElapsed;
        private float horizontalSpeed;
        private float horizontalLimit = 7.2f;
        private float steering;
        private Quaternion descentVisualRotation;
        private bool hasDescentVisualRotation;

        public Rigidbody2D Body => hookBody != null ? hookBody : hookBody = GetComponent<Rigidbody2D>();
        public bool IsDescending { get; private set; }
        public bool IsReeling { get; private set; }
        public bool HasReachedReelTarget => IsReeling && Body.position.y >= reelTargetY;
        public float DescentSpeed => descentSpeed;
        public float ReelSpeed => reelSpeed;
        public float ReelTargetY => reelTargetY;
        public float HorizontalSpeed => horizontalSpeed;
        public float HorizontalLimit => horizontalLimit;
        public float Steering => steering;
        public Transform HookVisual => hookVisual;

        // Measured at cast time, before any catches are attached. Include offsets from the steering pivot.
        public float CollisionRadius
        {
            get
            {
                float radius = 0f;
                foreach (Collider2D collider in GetComponentsInChildren<Collider2D>())
                {
                    if (!collider.enabled || collider.attachedRigidbody != Body) continue;
                    if (collider is CircleCollider2D circle)
                    {
                        Vector2 center = circle.transform.TransformPoint(circle.offset);
                        Vector3 scale = circle.transform.lossyScale;
                        radius = Mathf.Max(radius, Vector2.Distance(center, transform.position) +
                            circle.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
                    }
                    else
                    {
                        Bounds bounds = collider.bounds;
                        radius = Mathf.Max(radius, Vector2.Distance(bounds.center, transform.position) +
                            ((Vector2)bounds.extents).magnitude);
                    }
                }
                return radius;
            }
        }

        private void Awake()
        {
            ConfigureBody();
            FindAndCacheHookVisual();
        }

        private void FixedUpdate()
        {
            if (IsDescending)
            {
                Vector2 movement = new Vector2(steering * horizontalSpeed, -descentSpeed) * Time.fixedDeltaTime;
                Vector2 nextPosition = Body.position + movement;
                nextPosition.x = Mathf.Clamp(nextPosition.x, -horizontalLimit, horizontalLimit);
                nextPosition.y = Mathf.Max(descentFloorY, nextPosition.y);
                Body.MovePosition(nextPosition);
                return;
            }

            if (!IsReeling || Body.position.y >= reelTargetY)
            {
                return;
            }

            Vector2 reelPosition = Body.position;
            reelElapsed += Time.fixedDeltaTime;
            float centerProgress = reelCenterDuration > 0f ? Mathf.Clamp01(reelElapsed / reelCenterDuration) : 1f;
            reelPosition.x = Mathf.Lerp(reelStartX, reelTargetX, Mathf.SmoothStep(0f, 1f, centerProgress));
            reelPosition.y = Mathf.MoveTowards(reelPosition.y, reelTargetY, reelSpeed * Time.fixedDeltaTime);
            Body.MovePosition(reelPosition);
        }

        public void HoldAtSurface(Vector2 surfacePosition)
        {
            ConfigureBody();
            IsDescending = false;
            IsReeling = false;
            descentSpeed = 0f;
            reelSpeed = 0f;
            reelTargetY = surfacePosition.y;
            horizontalSpeed = 0f;
            steering = 0f;
            Body.linearVelocity = Vector2.zero;
            Body.angularVelocity = 0f;
            Body.position = surfacePosition;
            Body.SetRotation(0f);
            ResetHookVisual();
        }

        public void BeginDescent(float speed, float lateralSpeed, float floorY = float.NegativeInfinity)
        {
            descentFloorY = floorY;
            descentSpeed = Mathf.Max(0.01f, speed);
            horizontalSpeed = Mathf.Max(0f, lateralSpeed);
            steering = 0f;
            Body.linearVelocity = Vector2.zero;
            IsReeling = false;
            IsDescending = true;
        }

        public void BeginReel(float speed, Vector2 surfacePosition, float centerDuration)
        {
            FindAndCacheHookVisual();
            IsDescending = false;
            IsReeling = true;
            steering = 0f;
            reelSpeed = Mathf.Max(0.01f, speed);
            reelTargetY = surfacePosition.y;
            reelTargetX = surfacePosition.x;
            reelStartX = Body.position.x;
            reelElapsed = 0f;
            // Finish centering before reaching the surface, including very shallow reels.
            float remainingTravelTime = Mathf.Max(0f, reelTargetY - Body.position.y) / reelSpeed;
            reelCenterDuration = Mathf.Min(Mathf.Max(0f, centerDuration), remainingTravelTime);
            Body.linearVelocity = Vector2.zero;
            Body.angularVelocity = 0f;

            if (hookVisual != null)
            {
                hookVisual.localRotation = descentVisualRotation * Quaternion.Euler(0f, 0f, 180f);
            }
        }

        public void CompleteReel()
        {
            Vector2 position = Body.position;
            position.x = reelTargetX;
            position.y = reelTargetY;
            Body.position = position;
            StopMovement();
        }

        public void ConfigureVisual(Transform visual)
        {
            hookVisual = visual;
            hasDescentVisualRotation = false;
            FindAndCacheHookVisual();
        }

        public void SetSteering(float input)
        {
            steering = IsDescending ? Mathf.Clamp(input, -1f, 1f) : 0f;
        }

        public void SetHorizontalLimit(float limit)
        {
            horizontalLimit = Mathf.Max(0.5f, limit);
        }

        public void ClampToDepth(float surfaceY, float maximumDepth)
        {
            Vector2 position = Body.position;
            position.y = surfaceY - Mathf.Max(0f, maximumDepth);
            Body.position = position;
        }

        public void StopMovement()
        {
            IsDescending = false;
            IsReeling = false;
            steering = 0f;
            Body.linearVelocity = Vector2.zero;
            Body.angularVelocity = 0f;
        }

        private void ConfigureBody()
        {
            Body.bodyType = RigidbodyType2D.Kinematic;
            Body.gravityScale = 0f;
            Body.constraints = RigidbodyConstraints2D.FreezeRotation;
            Body.interpolation = RigidbodyInterpolation2D.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            Body.simulated = true;
        }

        private void FindAndCacheHookVisual()
        {
            if (hookVisual == null)
            {
                hookVisual = transform.Find("Hook Visual");
            }

            if (hookVisual != null && !hasDescentVisualRotation)
            {
                descentVisualRotation = hookVisual.localRotation;
                hasDescentVisualRotation = true;
            }
        }

        private void ResetHookVisual()
        {
            FindAndCacheHookVisual();
            if (hookVisual != null)
            {
                hookVisual.localRotation = descentVisualRotation;
            }
        }
    }
}
