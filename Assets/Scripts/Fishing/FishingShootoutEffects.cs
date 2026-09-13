using UnityEngine;

namespace Fishapocalypse.Fishing
{
    /// <summary>Reusable world-space emitters, independent of fish pooling and run completion.</summary>
    [DisallowMultipleComponent]
    public sealed class FishingShootoutEffects : MonoBehaviour
    {
        [SerializeField] private ParticleSystem shotSparkles;
        [SerializeField] private ParticleSystem hitBubbles;
        [SerializeField] private ParticleSystem celebrationStars;
        [SerializeField] private ParticleSystem celebrationBubbles;
        [SerializeField, Range(1, 32)] private int shotParticleCount = 7;
        [SerializeField, Range(1, 32)] private int hitParticleCount = 6;
        [SerializeField, Range(1, 64)] private int celebrationParticleCount = 20;
        [SerializeField, Min(0.01f)] private float shotSpread = 0.18f;
        [SerializeField, Min(0.01f)] private float hitSpread = 0.22f;
        [SerializeField, Min(0.01f)] private float celebrationSpread = 0.45f;
        [SerializeField] private Color pistolColor = new Color(1f, 0.88f, 0.4f);
        [SerializeField] private Color shotgunColor = new Color(1f, 0.7f, 0.4f);
        [SerializeField] private Color laserColor = new Color(0.4f, 0.95f, 1f);
        [SerializeField] private Color bubbleColor = new Color(0.55f, 0.92f, 1f);
        [SerializeField] private Color[] celebrationColors =
        {
            new Color(1f, 0.86f, 0.35f), new Color(0.45f, 1f, 0.8f),
            new Color(0.72f, 0.6f, 1f), new Color(1f, 0.65f, 0.8f)
        };

        public void PlayShot(Vector3 position, string weaponId, float radius)
        {
            if (!isActiveAndEnabled) return;
            Color color = weaponId == "laser" ? laserColor : weaponId == "shotgun" ? shotgunColor : pistolColor;
            float spread = weaponId == "pistol" ? shotSpread : Mathf.Max(shotSpread, radius * 0.55f);
            Emit(shotSparkles, position, shotParticleCount, spread, color, false);
        }

        public void PlayFishHit(FishingCollectible fish, bool eliminated)
        {
            if (!isActiveAndEnabled || fish == null) return;
            Vector3 position = fish.transform.position;
            if (fish.TryGetColliderBounds(out Bounds bounds)) position = bounds.center;
            if (!eliminated)
            {
                Emit(hitBubbles, position, hitParticleCount, hitSpread, bubbleColor, false);
                return;
            }
            Emit(celebrationStars, position, celebrationParticleCount, celebrationSpread, Color.white, true);
            Emit(celebrationBubbles, position, celebrationParticleCount / 2, celebrationSpread, bubbleColor, false);
        }

        private void Emit(ParticleSystem system, Vector3 position, int count, float spread, Color color, bool rainbow)
        {
            if (system == null || !system.gameObject.activeInHierarchy) return;
            // Reuse bounded systems. Even a held laser allocates no GameObjects or materials.
            if (!system.isPlaying) system.Play(false);
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.399963f; // Golden angle, without changing gameplay's random state.
                Vector3 direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                float variation = (i % 5) / 4f;
                var particle = new ParticleSystem.EmitParams
                {
                    position = position + direction * spread * (0.15f + variation * 0.35f),
                    velocity = direction * spread * (1.8f + variation * 1.4f) + Vector3.up * spread * 0.6f,
                    startColor = rainbow && celebrationColors != null && celebrationColors.Length > 0
                        ? celebrationColors[i % celebrationColors.Length] : color,
                    rotation = i * 47f,
                    applyShapeToPosition = false
                };
                system.Emit(particle, 1);
            }
        }

        private void OnDisable()
        {
            Clear(shotSparkles);
            Clear(hitBubbles);
            Clear(celebrationStars);
            Clear(celebrationBubbles);
        }

        private static void Clear(ParticleSystem system)
        {
            if (system != null) system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
