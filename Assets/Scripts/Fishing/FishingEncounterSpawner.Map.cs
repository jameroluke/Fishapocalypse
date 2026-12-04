using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Fishapocalypse.Fishing
{
    public sealed partial class FishingEncounterSpawner
    {
        private const float SegmentMeters = 100f;

        [Header("Map Obstacles")]
        [Tooltip("Clear water reserved before the maximum-depth transition, in metres.")]
        [SerializeField, Min(0f)] private float obstacleEndDistance = 5f;
        [Tooltip("Extra clearance around the hook beyond its authored collision radius.")]
        [SerializeField, Min(0f)] private float routePadding = 0.35f;
        [Tooltip("Fraction of the playable half-width used for staggered gaps.")]
        [SerializeField, Range(0f, 1f)] private float routeSwing = 0.55f;
        [Tooltip("Fraction of full lateral speed a guaranteed route may require.")]
        [SerializeField, Range(0f, 1f)] private float routeSteeringFraction = 0.65f;
        [SerializeField, Range(1, 32)] private int placementAttempts = 12;

        private FishingMapDefinition castMap;
        private readonly List<MapObstacle> mapObstacles = new List<MapObstacle>();
        public int PlannedObstacleCount => mapObstacles.Count;

        // One record per accepted placement for the entire cast, not per pool checkout.
        private sealed class MapObstacle
        {
            public PrefabPool Pool;
            public float Depth, X, RotationOffset, VerticalExtent;
            public PooledEncounter Instance;
            public bool Consumed, EverSpawned;
        }

        private void PlanMapObstacles(Random rng)
        {
            var allowed = new List<PrefabPool>();
            AddAllowedPools(softHazardPools, allowed);
            AddAllowedPools(hardObstaclePools, allowed);
            if (allowed.Count == 0) return;

            float cap = Mathf.Min(castMap.MaxDepthMeters, runController.EffectiveMaxLineDepth);
            int remaining = castMap.ObstacleTarget;
            float limit = runController.CurrentHorizontalLimit;
            float width = Mathf.Max(0f, limit - horizontalPadding);
            float clearance = runController.HookClearanceRadius + routePadding + Physics2D.defaultContactOffset;
            float swing = Mathf.Max(0f, limit - clearance) * routeSwing;
            float maxSlope = routeSteeringFraction * runController.Config.HorizontalSpeed /
                Mathf.Max(0.01f, runController.Config.LineSpeed);
            float entryX = Mathf.Clamp(runController.HookPosition.x, -limit, limit);
            float gapX = entryX, lastSlabEnd = 0f;
            int side = rng.Next(2) == 0 ? -1 : 1;

            for (float start = 0f; start < cap && remaining > 0; start += SegmentMeters)
            {
                float end = Mathf.Min(start + SegmentMeters, cap);
                int quota = Mathf.Min(remaining,
                    Mathf.CeilToInt((end - start) * castMap.ObstaclesPer100Meters / SegmentMeters));
                remaining -= quota; // A skipped placement never increases another segment's density.
                float first = Mathf.Max(start, obstacleStartDistance);
                float last = Mathf.Min(end, cap - obstacleEndDistance);
                if (quota <= 0 || first >= last) continue;
                float slotLength = (last - first) / quota;

                for (int slot = 0; slot < quota; slot++)
                {
                    float slotStart = first + slot * slotLength;
                    for (int attempt = 0; attempt < placementAttempts; attempt++)
                    {
                        PrefabPool pool = allowed[rng.Next(allowed.Count)];
                        bool soft = pool.Category == EncounterCategory.SoftHazard;
                        float angle = soft ? Range(rng, minimumSoftHazardRotation, maximumSoftHazardRotation)
                            : Range(rng, minimumHardObstacleRotation, maximumHardObstacleRotation);
                        Quaternion rotation = pool.Prefab.transform.localRotation * Quaternion.Euler(0f, 0f, angle);
                        Rect shape = pool.Shape.BoundsAt(PoolRoot.localToWorldMatrix * Matrix4x4.Rotate(rotation));

                        // Fit the entire rotated collider AND hook in a disjoint depth slab.
                        // There can be no overlap between obstacles, including across segments.
                        float above = Mathf.Max(0f, shape.yMax) + clearance;
                        float below = Mathf.Max(0f, -shape.yMin) + clearance;
                        float minDepth = slotStart + above, maxDepth = slotStart + slotLength - below;
                        float minX = -width - Mathf.Min(0f, shape.xMin);
                        float maxX = width - Mathf.Max(0f, shape.xMax);
                        if (minDepth > maxDepth || minX > maxX) continue;
                        float depth = Range(rng, minDepth, maxDepth);

                        // Hold x through each entire slab. Between slabs the line segment from
                        // the previous gap has slope <= lateral speed / descent speed. The last
                        // gap must also leave enough travel to finish under the cast origin.
                        float travel = Mathf.Max(0f, depth - above - lastSlabEnd) * maxSlope;
                        float exitTravel = Mathf.Max(0f, cap - depth - below) * maxSlope;
                        float reachableMin = Mathf.Max(gapX - travel, entryX - exitTravel);
                        float reachableMax = Mathf.Min(gapX + travel, entryX + exitTravel);
                        if (reachableMin > reachableMax) continue;
                        float nextX = Mathf.Clamp(side * swing, reachableMin, reachableMax);
                        float leftMax = Mathf.Min(maxX, nextX - clearance - shape.xMax);
                        float rightMin = Mathf.Max(minX, nextX + clearance - shape.xMin);
                        if (leftMax < minX && rightMin > maxX) continue;
                        if (leftMax >= minX && (side > 0 || rightMin > maxX)) maxX = leftMax;
                        else minX = rightMin;

                        // Occasionally put the obstacle near midwater rather than protecting
                        // an accidental straight, permanently empty lane down the screen center.
                        float x = mapObstacles.Count % 3 == 1
                            ? Mathf.Clamp(-shape.center.x + Range(rng, -0.25f, 0.25f) * shape.width, minX, maxX)
                            : Range(rng, minX, maxX);
                        mapObstacles.Add(new MapObstacle
                        {
                            Pool = pool, Depth = depth, X = x, RotationOffset = angle,
                            VerticalExtent = Mathf.Max(above, below) - clearance
                        });
                        gapX = nextX;
                        lastSlabEnd = depth + below;
                        side = -side;
                        break;
                    }
                }
            }
        }

        private void AddAllowedPools(List<PrefabPool> pools, List<PrefabPool> allowed)
        {
            foreach (PrefabPool pool in pools)
            {
                if (pool.Shape != null && castMap.AllowsObstacle(pool.Prefab)) allowed.Add(pool);
            }
        }

        private static float Range(Random rng, float min, float max)
        {
            return Mathf.Lerp(min, max, (float)rng.NextDouble());
        }

        private void StreamMapObstacles(DepthWindow window)
        {
            foreach (MapObstacle obstacle in mapObstacles)
            {
                if (obstacle.Instance == null && !obstacle.Consumed &&
                    window.Contains(obstacle.Depth, obstacle.VerticalExtent))
                {
                    SpawnEncounter(obstacle.Pool, obstacle.Depth, obstacle.X, obstacle.RotationOffset,
                        placement: obstacle);
                }
            }
        }

        private readonly struct DepthWindow
        {
            private readonly Vector2 hook, view;
            public float HookMinimum => hook.x;
            public float HookMaximum => hook.y;
            public DepthWindow(Vector2 hook, Vector2 view) { this.hook = hook; this.view = view; }

            public bool Contains(float depth, float extent)
            {
                return (depth + extent >= hook.x && depth - extent <= hook.y + DepthEpsilon) ||
                    (depth + extent >= view.x && depth - extent <= view.y + DepthEpsilon);
            }
        }

        private DepthWindow GetDepthWindow(bool descending)
        {
            float depth = runController.CurrentDepth;
            var hook = new Vector2(depth - (descending ? recycleBehindDistance : lookAheadDistance),
                depth + (descending ? lookAheadDistance : recycleBehindDistance));
            Camera camera = castMap != null ? runController.WorldCamera : null;
            if (camera == null || !camera.orthographic) return new DepthWindow(hook, hook);

            // Keep the complete visible water column resident even when the camera lags the hook.
            // Two disjoint intervals avoid checking out the whole map on a fast seek/teleport.
            float center = surfaceY - camera.transform.position.y;
            float projectedHalfHeight = camera.orthographicSize *
                (Mathf.Abs(camera.transform.up.y) + camera.aspect * Mathf.Abs(camera.transform.right.y));
            float half = projectedHalfHeight + Mathf.Min(lookAheadDistance, recycleBehindDistance);
            return new DepthWindow(hook, new Vector2(center - half, center + half));
        }

        // Cache geometry from prefab-local shapes, not Collider2D.bounds (empty on inactive
        // prefabs). Points already include child transforms, offsets and the authored root scale.
        private sealed class ObstacleShape
        {
            private readonly List<Vector2> points = new List<Vector2>();
            private float rounding;

            public static ObstacleShape Read(Transform root)
            {
                var result = new ObstacleShape();
                Matrix4x4 toPivot = Matrix4x4.Scale(root.localScale) * root.worldToLocalMatrix;
                foreach (Collider2D collider in root.GetComponentsInChildren<Collider2D>(true))
                {
                    // ResetCollection re-enables child colliders after a catch. Include
                    // authored disabled shapes as well so a later checkout is still safe.
                    Matrix4x4 toLocal = toPivot * collider.transform.localToWorldMatrix;
                    Vector2 offset = collider.offset;
                    float radius = 0f;
                    if (collider is BoxCollider2D box)
                    {
                        Vector2 half = box.size * 0.5f;
                        result.points.Add(toLocal.MultiplyPoint3x4(offset + half));
                        result.points.Add(toLocal.MultiplyPoint3x4(offset - half));
                        half.x = -half.x;
                        result.points.Add(toLocal.MultiplyPoint3x4(offset + half));
                        result.points.Add(toLocal.MultiplyPoint3x4(offset - half));
                        radius = box.edgeRadius;
                    }
                    else if (collider is PolygonCollider2D polygon)
                    {
                        for (int path = 0; path < polygon.pathCount; path++)
                            foreach (Vector2 p in polygon.GetPath(path))
                                result.points.Add(toLocal.MultiplyPoint3x4(offset + p));
                    }
                    else if (collider is CircleCollider2D circle)
                    {
                        result.points.Add(toLocal.MultiplyPoint3x4(offset));
                        radius = circle.radius;
                    }
                    else return null; // An unknown footprint is not safe to place.
                    result.rounding = Mathf.Max(result.rounding, radius * MaxStretch(toLocal));
                }
                return result.points.Count == 0 ? null : result;
            }

            public Rect BoundsAt(Matrix4x4 pose)
            {
                Vector2 min = pose.MultiplyVector(points[0]), max = min;
                for (int i = 1; i < points.Count; i++)
                {
                    Vector2 p = pose.MultiplyVector(points[i]);
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                float r = rounding * MaxStretch(pose);
                return Rect.MinMaxRect(min.x - r, min.y - r, max.x + r, max.y + r);
            }

            private static float MaxStretch(Matrix4x4 m)
            {
                Vector2 x = m.MultiplyVector(Vector3.right), y = m.MultiplyVector(Vector3.up);
                // Upper bound on the largest planar scale, including skew from parent transforms.
                return Mathf.Sqrt(Mathf.Max(x.sqrMagnitude, y.sqrMagnitude) + Mathf.Abs(Vector2.Dot(x, y)));
            }
        }
    }
}
