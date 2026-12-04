using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fishapocalypse.Fishing
{
    [CreateAssetMenu(fileName = "FishingRunConfig", menuName = "Fishapocalypse/Fishing Run Config")]
    public sealed class FishingRunConfig : ScriptableObject
    {
        [Header("Line")]
        [SerializeField, Min(1f)] private float maxLineDepth = 300f;
        [SerializeField, Min(0.01f)] private float lineSpeed = 1.5f;
        [SerializeField, Min(0.01f)] private float reelSpeedMultiplier = 2.5f;
        [Tooltip("Seconds to ease the hook beneath the surface anchor when reeling starts. Short reels finish centering by the surface.")]
        [SerializeField, Min(0f)] private float reelCenterDuration = 0.35f;
        [SerializeField, Min(0f)] private float horizontalSpeed = 6f;
        [SerializeField, Min(0.5f)] private float horizontalLimit = 7.2f;

        [Header("Surface Launch")]
        [SerializeField, Min(0.01f)] private float maxLineWeight = 50f;
        [SerializeField] private Vector2 baseLaunchVelocity = new Vector2(0f, 22f);
        [SerializeField, Min(0f)] private float launchHorizontalSpread = 2.5f;
        [SerializeField, Min(0f)] private float airborneGravityScale = 0.75f;
        [SerializeField, Min(0f)] private float launchAngularSpeed = 90f;
        [SerializeField, Min(0f)] private float minimumAirborneApexHeight = 20f;

        [Header("Catch")]
        [SerializeField, Min(1)] private int hookCapacity = 30;

        [Header("Caught Item Presentation")]
        [SerializeField] private Vector2 caughtBackOffset = new Vector2(0.12f, 0.18f);
        [SerializeField] private Vector2 caughtBackRowStep = new Vector2(0.05f, 0.06f);
        [SerializeField] private Vector2 reelHangOffset = new Vector2(0.42f, -0.65f);
        [SerializeField] private Vector2 reelHangRowStep = new Vector2(0.06f, -0.3f);
        [SerializeField, Min(0.01f)] private float caughtItemScale = 0.7f;
        [Tooltip("Depth separation between hooked items to keep overlapping animated sprites in a stable draw order.")]
        [SerializeField, Min(0.001f)] private float caughtItemDepthSpacing = 0.01f;
        [SerializeField, Min(0.01f)] private float reelSpringStrength = 45f;
        [SerializeField, Min(0f)] private float reelDamping = 8f;
        [SerializeField, Min(0f)] private float reelSwayAmplitude = 0.1f;
        [SerializeField, Min(0f)] private float reelSwayFrequency = 4f;
        [SerializeField, Min(0f)] private float reelMaximumTilt = 20f;

        [Header("Dive Maps (in selection order)")]
        [SerializeField] private FishingMapDefinition[] maps = Array.Empty<FishingMapDefinition>();

        public IReadOnlyList<FishingMapDefinition> Maps => maps;
        public bool ContainsMap(FishingMapDefinition map) => map != null && Array.IndexOf(maps, map) >= 0;

        public bool TryValidateMaps(out string error)
        {
            var previous = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < maps.Length; i++)
            {
                FishingMapDefinition map = maps[i];
                if (map == null || string.IsNullOrWhiteSpace(map.Id) || string.IsNullOrWhiteSpace(map.DisplayName) ||
                    string.IsNullOrWhiteSpace(map.Difficulty) || map.MaxDepthMeters < 1 || map.ObstaclesPer100Meters < 0 ||
                    !(map.FishHealthMultiplier > 0f) || float.IsInfinity(map.FishHealthMultiplier))
                {
                    error = $"Map entry {i + 1} needs a stable ID, name, difficulty and valid balance values.";
                    return false;
                }
                if ((!string.IsNullOrEmpty(map.RequiredCompletedMapId) && !previous.Contains(map.RequiredCompletedMapId)) ||
                    !previous.Add(map.Id))
                {
                    error = $"Map '{map.Id}' has a duplicate ID or a prerequisite that does not precede it.";
                    return false;
                }
            }
            error = string.Empty;
            return true;
        }

        public float MaxLineDepth => maxLineDepth;
        public float LineSpeed => lineSpeed;
        public float ReelSpeedMultiplier => reelSpeedMultiplier;
        public float ReelSpeed => lineSpeed * reelSpeedMultiplier;
        public float ReelCenterDuration => reelCenterDuration;
        public float HorizontalSpeed => horizontalSpeed;
        public float HorizontalLimit => horizontalLimit;
        public int HookCapacity => hookCapacity;
        public float MaxLineWeight => maxLineWeight;
        public Vector2 BaseLaunchVelocity => baseLaunchVelocity;
        public float LaunchHorizontalSpread => launchHorizontalSpread;
        public float AirborneGravityScale => airborneGravityScale;
        public float LaunchAngularSpeed => launchAngularSpeed;
        public float MinimumAirborneApexHeight => minimumAirborneApexHeight;
        public float CaughtItemScale => caughtItemScale;
        public float CaughtItemDepthSpacing => Mathf.Max(0.001f, caughtItemDepthSpacing);
        public float ReelSpringStrength => reelSpringStrength;
        public float ReelDamping => reelDamping;
        public float ReelSwayAmplitude => reelSwayAmplitude;
        public float ReelSwayFrequency => reelSwayFrequency;
        public float ReelMaximumTilt => reelMaximumTilt;

        public Vector2 GetCaughtBackLocalPosition(int attachmentIndex)
        {
            return GetAlternatingLayoutPosition(caughtBackOffset, caughtBackRowStep, attachmentIndex);
        }

        public Vector2 GetReelHangLocalPosition(int attachmentIndex)
        {
            return GetAlternatingLayoutPosition(reelHangOffset, reelHangRowStep, attachmentIndex);
        }

        public float GetLaunchVelocityScale(float totalWeight)
        {
            float capacity = Mathf.Max(0.01f, maxLineWeight);
            return Mathf.Clamp01(1f - Mathf.Max(0f, totalWeight) / capacity);
        }

        public float GetMinimumUpwardLaunchSpeed()
        {
            float gravity = Mathf.Abs(Physics2D.gravity.y) * airborneGravityScale;
            return gravity <= Mathf.Epsilon
                ? Mathf.Max(0.01f, baseLaunchVelocity.y)
                : Mathf.Sqrt(2f * gravity * minimumAirborneApexHeight);
        }

        public Vector2 GetLaunchVelocity(float totalWeight, float horizontalOffset)
        {
            float scale = GetLaunchVelocityScale(totalWeight);
            return new Vector2(
                baseLaunchVelocity.x * scale + horizontalOffset,
                Mathf.Max(baseLaunchVelocity.y * scale, GetMinimumUpwardLaunchSpeed()));
        }

        private void OnValidate()
        {
            maxLineDepth = Mathf.Max(1f, maxLineDepth);
            lineSpeed = Mathf.Max(0.01f, lineSpeed);
            reelSpeedMultiplier = Mathf.Max(0.01f, reelSpeedMultiplier);
            horizontalSpeed = Mathf.Max(0f, horizontalSpeed);
            horizontalLimit = Mathf.Max(0.5f, horizontalLimit);
            hookCapacity = Mathf.Max(1, hookCapacity);
            maxLineWeight = Mathf.Max(0.01f, maxLineWeight);
            launchHorizontalSpread = Mathf.Max(0f, launchHorizontalSpread);
            airborneGravityScale = Mathf.Max(0f, airborneGravityScale);
            launchAngularSpeed = Mathf.Max(0f, launchAngularSpeed);
            minimumAirborneApexHeight = Mathf.Max(0f, minimumAirborneApexHeight);
            caughtItemScale = Mathf.Max(0.01f, caughtItemScale);
            caughtItemDepthSpacing = Mathf.Max(0.001f, caughtItemDepthSpacing);
            reelSpringStrength = Mathf.Max(0.01f, reelSpringStrength);
            reelDamping = Mathf.Max(0f, reelDamping);
            reelSwayAmplitude = Mathf.Max(0f, reelSwayAmplitude);
            reelSwayFrequency = Mathf.Max(0f, reelSwayFrequency);
            reelMaximumTilt = Mathf.Max(0f, reelMaximumTilt);
        }

        private static Vector2 GetAlternatingLayoutPosition(
            Vector2 firstRowOffset,
            Vector2 rowStep,
            int attachmentIndex)
        {
            int safeIndex = Mathf.Max(0, attachmentIndex);
            float side = safeIndex % 2 == 0 ? -1f : 1f;
            int row = safeIndex / 2;
            return new Vector2(
                side * (Mathf.Abs(firstRowOffset.x) + row * Mathf.Abs(rowStep.x)),
                firstRowOffset.y + row * rowStep.y);
        }
    }
}
