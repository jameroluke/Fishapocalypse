using System;
using UnityEngine;

namespace Fishapocalypse.Fishing
{
    [Serializable]
    public sealed class FishingMapDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private string difficulty;
        [SerializeField] private Color difficultyColor = Color.green;
        [SerializeField, Min(1)] private int maxDepthMeters = 100;
        [SerializeField, Min(0.01f)] private float fishHealthMultiplier = 1f;
        [SerializeField, Min(0)] private int obstaclesPer100Meters = 8;
        [Tooltip("Underwater colour grade. Alpha controls its strength; sky and gameplay sprites are unaffected.")]
        [SerializeField] private Color underwaterTint = Color.clear;
        [Tooltip("Encounter prefabs eligible for this map. The spawner reuses its existing pools.")]
        [SerializeField] private GameObject[] obstaclePrefabs = Array.Empty<GameObject>();
        [Tooltip("Stable ID of the earlier map that must be finished, or blank for an initially available map.")]
        [SerializeField] private string requiredCompletedMapId;

        public string Id => id;
        public string DisplayName => displayName;
        public string Difficulty => difficulty;
        public Color DifficultyColor => difficultyColor;
        public int MaxDepthMeters => maxDepthMeters;
        public float FishHealthMultiplier => fishHealthMultiplier;
        public int ObstaclesPer100Meters => obstaclesPer100Meters;
        public int ObstacleTarget => Mathf.CeilToInt(maxDepthMeters / 100f * obstaclesPer100Meters);
        public Color UnderwaterTint => underwaterTint;
        public string RequiredCompletedMapId => requiredCompletedMapId;

        public bool AllowsObstacle(GameObject prefab) => prefab != null && obstaclePrefabs != null &&
            Array.IndexOf(obstaclePrefabs, prefab) >= 0;
    }
}
