using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace Fishapocalypse.Fishing
{
    [DisallowMultipleComponent]
    public sealed partial class FishingEncounterSpawner : MonoBehaviour
    {
        private enum EncounterCategory
        {
            Fish,
            SoftHazard,
            HardObstacle
        }

        private sealed class PrefabPool
        {
            public GameObject Prefab;
            public EncounterCategory Category;
            public ObjectPool<GameObject> Pool;
            public ObstacleShape Shape;
        }

        private sealed class PooledEncounter
        {
            public GameObject GameObject;
            public FishingCollectible Collectible;
            public FishingFishMovement FishMovement;
            public PrefabPool Owner;
            public Vector3 AuthoredLocalPosition;
            public Quaternion AuthoredLocalRotation;
            public Vector3 AuthoredLocalScale;
            public float Depth;
            public bool IsCheckedOut;
            public MapObstacle Placement;
        }

        private const float MinimumSpacing = 0.01f;
        private const float DepthEpsilon = 0.0001f;
        private const int MaximumPoolSize = 10000;

        [Header("References")]
        [SerializeField] private FishingRunController runController;
        [SerializeField] private Transform encounterRoot;
        [SerializeField] private FishingCollectible[] fishPrefabs = new FishingCollectible[0];
        [SerializeField] private FishingCollectible[] softHazardPrefabs = new FishingCollectible[0];
        [SerializeField] private FishingHardObstacle[] hardObstaclePrefabs = new FishingHardObstacle[0];

        [Header("Layout")]
        [SerializeField, Min(0f)] private float initialSpawnDepth = 1.5f;
        [Tooltip("Minimum depth in metres below the grapple's starting surface for soft hazards and hard obstacle spawn positions. Fish are unaffected. Zero disables the starting clear zone.")]
        [SerializeField, Min(0f)] private float obstacleStartDistance = 8f;
        [SerializeField, Min(MinimumSpacing)] private float minimumVerticalSpacing = 1.25f;
        [SerializeField, Min(MinimumSpacing)] private float maximumVerticalSpacing = 2.25f;
        [SerializeField, Min(0f)] private float horizontalPadding = 0.75f;
        [SerializeField, Min(0f)] private float lookAheadDistance = 12f;
        [SerializeField, Min(0f)] private float recycleBehindDistance = 7f;

        [Header("Category Weights")]
        [SerializeField, Min(0f)] private float fishWeight = 60f;
        [SerializeField, Min(0f)] private float softHazardWeight = 25f;
        [SerializeField, Min(0f)] private float hardObstacleWeight = 15f;

        [Header("Rotation")]
        [SerializeField] private float minimumFishRotation = -10f;
        [SerializeField] private float maximumFishRotation = 10f;
        [SerializeField] private float minimumSoftHazardRotation = -30f;
        [SerializeField] private float maximumSoftHazardRotation = 30f;
        [SerializeField] private float minimumHardObstacleRotation = -8f;
        [SerializeField] private float maximumHardObstacleRotation = 8f;

        [Header("Fish Facing")]
        [SerializeField] private bool mirrorFish = true;
        [SerializeField, Range(0f, 1f)] private float fishMirrorProbability = 0.5f;

        [Header("Randomization")]
        [Tooltip("Zero creates a fresh layout for each run. Nonzero seeds create repeatable layouts.")]
        [SerializeField] private int randomSeed;

        [Header("Pool Prewarm")]
        [SerializeField, Min(1)] private int fishPrewarmCapacity = 32;
        [SerializeField, Min(1)] private int softHazardPrewarmCapacity = 64;
        [SerializeField, Min(1)] private int hardObstaclePrewarmCapacity = 16;

        private readonly List<PrefabPool> fishPools = new List<PrefabPool>();
        private readonly List<PrefabPool> softHazardPools = new List<PrefabPool>();
        private readonly List<PrefabPool> hardObstaclePools = new List<PrefabPool>();
        private readonly List<PooledEncounter> activeEncounters = new List<PooledEncounter>();
        private readonly Dictionary<GameObject, PooledEncounter> encountersByObject =
            new Dictionary<GameObject, PooledEncounter>();

        private System.Random random;
        private string preparedRunId;
        private bool isInitialized;
        private bool cleanupPending;
        private int zeroSeedRunSequence;
        private float nextSpawnDepth;
        private float surfaceY;

        public int ActiveEncounterCount => activeEncounters.Count;
        public int CreatedEncounterCount { get; private set; }
        public int SpawnedEncounterCount { get; private set; }
        public float GeneratedThroughDepth { get; private set; }
        public bool IsGenerationComplete { get; private set; }

        private Transform PoolRoot => encounterRoot != null ? encounterRoot : transform;

        private void Awake()
        {
            TryInitialize();
        }

        private void OnEnable()
        {
            SubscribeToRunController();
            if (!isInitialized || runController == null) return;
            if (preparedRunId != runController.CurrentRunId) ResetForRun();
            if (runController.Phase == FishingPhase.Descending) OnPhaseChanged(FishingPhase.Descending);
        }

        private void Start()
        {
            if (!TryInitialize())
            {
                if (enabled)
                {
                    Debug.LogError(
                        "FishingEncounterSpawner requires a configured FishingRunController.",
                        this);
                    enabled = false;
                }

                return;
            }

            if (runController.Phase == FishingPhase.Descending)
            {
                OnPhaseChanged(FishingPhase.Descending);
            }
        }

        private void Update()
        {
            if (!isInitialized || runController == null) return;
            if (runController.Phase == FishingPhase.Descending ||
                (castMap != null && runController.Phase == FishingPhase.Reeling))
            {
                StreamEncounters();
            }
        }

        private void LateUpdate()
        {
            if (!cleanupPending)
            {
                return;
            }

            cleanupPending = false;
            ReleaseUncaughtEncounters();
        }

        private void OnDisable()
        {
            UnsubscribeFromRunController();
        }

        private void OnDestroy()
        {
            UnsubscribeFromRunController();
            DisposeGeneratedObjects();
        }

        private void OnValidate()
        {
            ValidateSettings();
        }

        public void Configure(
            FishingRunController runController,
            Transform encounterRoot,
            FishingCollectible[] fishPrefabs,
            FishingCollectible[] softObstaclePrefabs,
            FishingHardObstacle[] hardObstaclePrefabs,
            int randomSeed = 0)
        {
            UnsubscribeFromRunController();
            DisposeGeneratedObjects();

            this.runController = runController;
            this.encounterRoot = encounterRoot != null ? encounterRoot : transform;
            this.fishPrefabs = fishPrefabs ?? new FishingCollectible[0];
            softHazardPrefabs = softObstaclePrefabs ?? new FishingCollectible[0];
            this.hardObstaclePrefabs = hardObstaclePrefabs ?? new FishingHardObstacle[0];
            this.randomSeed = randomSeed;

            ValidateSettings();
            enabled = true;
            TryInitialize();
            SubscribeToRunController();

            if (isInitialized && runController.Phase == FishingPhase.Descending)
            {
                OnPhaseChanged(FishingPhase.Descending);
            }
        }

        private bool TryInitialize()
        {
            if (isInitialized)
            {
                return true;
            }

            if (runController == null || runController.Config == null)
            {
                return false;
            }

            ValidateSettings();
            BuildPools(fishPrefabs, EncounterCategory.Fish, fishPools);
            BuildPools(softHazardPrefabs, EncounterCategory.SoftHazard, softHazardPools);
            BuildPools(hardObstaclePrefabs, EncounterCategory.HardObstacle, hardObstaclePools);

            if (fishPools.Count + softHazardPools.Count + hardObstaclePools.Count == 0)
            {
                Debug.LogError(
                    "FishingEncounterSpawner requires at least one valid encounter prefab.",
                    this);
                DisposeGeneratedObjects();
                enabled = false;
                return false;
            }

            Prewarm(fishPools, fishPrewarmCapacity);
            Prewarm(softHazardPools, softHazardPrewarmCapacity);
            Prewarm(hardObstaclePools, hardObstaclePrewarmCapacity);

            isInitialized = true;
            ResetForRun();
            return true;
        }

        private void BuildPools<T>(
            T[] prefabs,
            EncounterCategory category,
            List<PrefabPool> destination)
            where T : Component
        {
            destination.Clear();
            if (prefabs == null)
            {
                return;
            }

            HashSet<GameObject> addedPrefabs = new HashSet<GameObject>();
            for (int i = 0; i < prefabs.Length; i++)
            {
                T component = prefabs[i];
                if (component == null || !addedPrefabs.Add(component.gameObject))
                {
                    continue;
                }

                FishingCollectible collectible = component as FishingCollectible;
                if (collectible != null &&
                    ((category == EncounterCategory.Fish &&
                      collectible.Kind != FishingCollectibleKind.Fish) ||
                     (category == EncounterCategory.SoftHazard &&
                      collectible.Kind != FishingCollectibleKind.SoftHazard)))
                {
                    continue;
                }

                PrefabPool prefabPool = new PrefabPool
                {
                    Prefab = component.gameObject,
                    Category = category,
                    Shape = category == EncounterCategory.Fish ? null : ObstacleShape.Read(component.transform)
                };
                prefabPool.Pool = new ObjectPool<GameObject>(
                    () => CreateEncounter(prefabPool),
                    OnTakeFromPool,
                    OnReturnedToPool,
                    DestroyEncounter,
                    true,
                    1,
                    MaximumPoolSize);
                destination.Add(prefabPool);
            }
        }

        private GameObject CreateEncounter(PrefabPool owner)
        {
            GameObject instance = Instantiate(owner.Prefab, PoolRoot, false);
            instance.name = owner.Prefab.name;

            PooledEncounter encounter = new PooledEncounter
            {
                GameObject = instance,
                Collectible = instance.GetComponent<FishingCollectible>(),
                FishMovement = instance.GetComponent<FishingFishMovement>(),
                Owner = owner,
                AuthoredLocalPosition = instance.transform.localPosition,
                AuthoredLocalRotation = instance.transform.localRotation,
                AuthoredLocalScale = instance.transform.localScale
            };
            encountersByObject.Add(instance, encounter);
            CreatedEncounterCount++;
            instance.SetActive(false);
            return instance;
        }

        private void OnTakeFromPool(GameObject instance)
        {
            if (instance == null || !encountersByObject.TryGetValue(instance, out PooledEncounter encounter))
            {
                return;
            }

            Transform instanceTransform = instance.transform;
            instanceTransform.SetParent(PoolRoot, false);
            instanceTransform.localPosition = encounter.AuthoredLocalPosition;
            instanceTransform.localRotation = encounter.AuthoredLocalRotation;
            instanceTransform.localScale = encounter.AuthoredLocalScale;
            encounter.IsCheckedOut = true;
            encounter.FishMovement?.StopMovement();
        }

        private void OnReturnedToPool(GameObject instance)
        {
            if (instance == null || !encountersByObject.TryGetValue(instance, out PooledEncounter encounter))
            {
                return;
            }

            instance.SetActive(false);
            Transform instanceTransform = instance.transform;
            instanceTransform.SetParent(PoolRoot, false);
            instanceTransform.localPosition = encounter.AuthoredLocalPosition;
            instanceTransform.localRotation = encounter.AuthoredLocalRotation;
            instanceTransform.localScale = encounter.AuthoredLocalScale;
            encounter.IsCheckedOut = false;
            if (encounter.Placement != null)
            {
                encounter.Placement.Instance = null;
                encounter.Placement = null;
            }
            encounter.Depth = 0f;
            encounter.FishMovement?.StopMovement();
        }

        private void DestroyEncounter(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            encountersByObject.Remove(instance);
            DestroyGeneratedObject(instance);
        }

        private static void Prewarm(List<PrefabPool> pools, int capacity)
        {
            if (pools.Count == 0)
            {
                return;
            }

            List<GameObject> checkedOutInstances = new List<GameObject>(capacity);
            for (int i = 0; i < capacity; i++)
            {
                ObjectPool<GameObject> pool = pools[i % pools.Count].Pool;
                checkedOutInstances.Add(pool.Get());
            }

            for (int i = 0; i < checkedOutInstances.Count; i++)
            {
                PrefabPool pool = pools[i % pools.Count];
                pool.Pool.Release(checkedOutInstances[i]);
            }
        }

        private void ResetForRun()
        {
            ReleaseUncaughtEncounters();
            preparedRunId = runController.CurrentRunId;
            mapObstacles.Clear();
            castMap = null;
            random = null;
            cleanupPending = false;
            nextSpawnDepth = initialSpawnDepth;
            SpawnedEncounterCount = 0;
            GeneratedThroughDepth = 0f;
            IsGenerationComplete = nextSpawnDepth > runController.EffectiveMaxLineDepth;
        }

        private void BeginCast()
        {
            if (random != null) return; // A cast can precede this component's Start.
            surfaceY = runController.SurfaceY;
            castMap = runController.ActiveMap;
            IsGenerationComplete = nextSpawnDepth > runController.EffectiveMaxLineDepth;
            int seed = randomSeed;
            if (seed == 0)
            {
                zeroSeedRunSequence++;
                seed = unchecked(Environment.TickCount ^ (GetInstanceID() * 397) ^ zeroSeedRunSequence);
            }

            random = new System.Random(seed);
            if (castMap != null)
            {
                // Layout retries must not alter the existing fish row/species rolls.
                PlanMapObstacles(new System.Random(seed ^ 0x4D4150));
            }
        }

        private void StreamEncounters()
        {
            bool descending = runController.Phase == FishingPhase.Descending;
            DepthWindow window = GetDepthWindow(descending);
            RecycleOutsideWindow(window, descending);
            if (castMap != null) StreamMapObstacles(window);
            if (descending) GenerateThroughDepth(window);
        }

        private void GenerateThroughDepth(DepthWindow window)
        {
            if (IsGenerationComplete || random == null) return;
            float maxDepth = runController.EffectiveMaxLineDepth;
            // Fish still enter play at their original hook-relative depths. Letting a
            // detached camera advance this one-way cursor would permanently skip fish rows.
            float boundedTarget = Mathf.Clamp(window.HookMaximum, 0f, maxDepth);

            while (nextSpawnDepth <= boundedTarget + DepthEpsilon &&
                   nextSpawnDepth <= maxDepth + DepthEpsilon)
            {
                if (nextSpawnDepth < window.HookMinimum)
                {
                    ConsumeSkippedRowRandomization();
                }
                else
                {
                    SpawnRow(nextSpawnDepth);
                }

                GeneratedThroughDepth = Mathf.Min(nextSpawnDepth, maxDepth);
                nextSpawnDepth += NextFloat(minimumVerticalSpacing, maximumVerticalSpacing);
            }

            if (nextSpawnDepth > maxDepth + DepthEpsilon)
            {
                IsGenerationComplete = true;
            }
        }

        private void SpawnRow(float depth)
        {
            EncounterCategory category = ChooseCategory();
            PrefabPool selectedPool = ChoosePool(category);
            if (selectedPool == null)
            {
                return;
            }

            float horizontalRange = Mathf.Max(0f, runController.CurrentHorizontalLimit - horizontalPadding);
            float x = NextFloat(-horizontalRange, horizontalRange);
            float rotationOffset = NextRotation(category);
            bool shouldMirror = category == EncounterCategory.Fish &&
                mirrorFish &&
                random.NextDouble() < fishMirrorProbability;

            // Maps replace only obstacle rows. Roll the entire legacy row first so fish
            // probability, spacing, species selection and movement keep their own stream.
            if (category != EncounterCategory.Fish && (castMap != null || depth < obstacleStartDistance))
                return;

            SpawnEncounter(selectedPool, depth, x, rotationOffset, shouldMirror);
        }

        private void SpawnEncounter(PrefabPool pool, float depth, float x, float rotationOffset,
            bool shouldMirror = false, MapObstacle placement = null)
        {
            GameObject instance = pool.Pool.Get();
            PooledEncounter encounter = encountersByObject[instance];
            Transform instanceTransform = instance.transform;
            instanceTransform.position = new Vector3(x, surfaceY - depth, instanceTransform.position.z);
            Vector3 localPosition = instanceTransform.localPosition;
            localPosition.z = encounter.AuthoredLocalPosition.z;
            instanceTransform.localPosition = localPosition;
            instanceTransform.localRotation = encounter.AuthoredLocalRotation *
                Quaternion.Euler(0f, 0f, rotationOffset);
            Vector3 scale = encounter.AuthoredLocalScale;
            if (shouldMirror)
            {
                scale.x = -scale.x;
            }

            instanceTransform.localScale = scale;
            if (encounter.FishMovement != null)
            {
                float horizontalRange = Mathf.Max(0f, runController.CurrentHorizontalLimit - horizontalPadding);
                encounter.FishMovement.BeginMovement(-horizontalRange, horizontalRange, shouldMirror ? -1f : 1f);
            }
            encounter.Collectible?.InitializeSpawnHealth(castMap != null ? castMap.FishHealthMultiplier : 1f);
            encounter.Depth = depth;
            encounter.Placement = placement;
            if (placement == null || !placement.EverSpawned) SpawnedEncounterCount++;
            if (placement != null)
            {
                placement.Instance = encounter;
                placement.EverSpawned = true;
            }
            activeEncounters.Add(encounter);
            instance.SetActive(true);
        }

        private void ConsumeSkippedRowRandomization()
        {
            EncounterCategory category = ChooseCategory();
            ChoosePool(category);
            NextFloat(-1f, 1f);
            NextRotation(category);
            if (category == EncounterCategory.Fish && mirrorFish)
            {
                random.NextDouble();
            }
        }

        private EncounterCategory ChooseCategory()
        {
            float availableFishWeight = fishPools.Count > 0 ? fishWeight : 0f;
            float availableSoftWeight = softHazardPools.Count > 0 ? softHazardWeight : 0f;
            float availableHardWeight = hardObstaclePools.Count > 0 ? hardObstacleWeight : 0f;
            float totalWeight = availableFishWeight + availableSoftWeight + availableHardWeight;

            if (totalWeight <= 0f)
            {
                int availableCategoryCount =
                    (fishPools.Count > 0 ? 1 : 0) +
                    (softHazardPools.Count > 0 ? 1 : 0) +
                    (hardObstaclePools.Count > 0 ? 1 : 0);
                if (availableCategoryCount == 0)
                {
                    return EncounterCategory.Fish;
                }

                int selection = random.Next(availableCategoryCount);
                if (fishPools.Count > 0 && selection-- == 0)
                {
                    return EncounterCategory.Fish;
                }

                if (softHazardPools.Count > 0 && selection-- == 0)
                {
                    return EncounterCategory.SoftHazard;
                }

                return EncounterCategory.HardObstacle;
            }

            double roll = random.NextDouble() * totalWeight;
            if (roll < availableFishWeight)
            {
                return EncounterCategory.Fish;
            }

            roll -= availableFishWeight;
            return roll < availableSoftWeight
                ? EncounterCategory.SoftHazard
                : EncounterCategory.HardObstacle;
        }

        private PrefabPool ChoosePool(EncounterCategory category)
        {
            List<PrefabPool> pools = GetPools(category);
            if (pools.Count == 0)
            {
                return null;
            }

            int availableCount = 0;
            for (int i = 0; i < pools.Count; i++)
            {
                if (pools[i].Pool.CountInactive > 0)
                {
                    availableCount++;
                }
            }

            if (availableCount == 0)
            {
                return pools[random.Next(pools.Count)];
            }

            int availableIndex = random.Next(availableCount);
            for (int i = 0; i < pools.Count; i++)
            {
                if (pools[i].Pool.CountInactive > 0 && availableIndex-- == 0)
                {
                    return pools[i];
                }
            }

            return pools[0];
        }

        private List<PrefabPool> GetPools(EncounterCategory category)
        {
            switch (category)
            {
                case EncounterCategory.SoftHazard:
                    return softHazardPools;
                case EncounterCategory.HardObstacle:
                    return hardObstaclePools;
                default:
                    return fishPools;
            }
        }

        private float NextRotation(EncounterCategory category)
        {
            switch (category)
            {
                case EncounterCategory.SoftHazard:
                    return NextFloat(minimumSoftHazardRotation, maximumSoftHazardRotation);
                case EncounterCategory.HardObstacle:
                    return NextFloat(minimumHardObstacleRotation, maximumHardObstacleRotation);
                default:
                    return NextFloat(minimumFishRotation, maximumFishRotation);
            }
        }

        private float NextFloat(float minimum, float maximum)
        {
            if (maximum <= minimum)
            {
                return minimum;
            }

            return minimum + (float)random.NextDouble() * (maximum - minimum);
        }

        private void RecycleOutsideWindow(DepthWindow window, bool descending)
        {
            for (int i = activeEncounters.Count - 1; i >= 0; i--)
            {
                PooledEncounter encounter = activeEncounters[i];
                if (!IsEncounterAlive(encounter))
                {
                    activeEncounters.RemoveAt(i);
                    continue;
                }

                MapObstacle placement = encounter.Placement;
                if (IsCaught(encounter))
                {
                    if (placement != null) placement.Consumed = true;
                    continue; // The run controller owns this checkout through the shootout.
                }

                // Fish and legacy weighted rows keep their original hook-relative lifetime.
                bool keep = placement == null ? descending && encounter.Depth >= window.HookMinimum :
                    window.Contains(encounter.Depth, placement.VerticalExtent);
                if (!keep) ReleaseEncounterAt(i);
            }
        }

        private void ReleaseUncaughtEncounters()
        {
            for (int i = activeEncounters.Count - 1; i >= 0; i--)
            {
                PooledEncounter encounter = activeEncounters[i];
                if (!IsEncounterAlive(encounter))
                {
                    activeEncounters.RemoveAt(i);
                }
                else if (!IsCaught(encounter))
                {
                    ReleaseEncounterAt(i);
                }
            }
        }

        private void ReleaseEncounterAt(int index)
        {
            PooledEncounter encounter = activeEncounters[index];
            activeEncounters.RemoveAt(index);
            if (!encounter.IsCheckedOut || encounter.GameObject == null)
            {
                return;
            }

            encounter.Owner.Pool.Release(encounter.GameObject);
        }

        private static bool IsEncounterAlive(PooledEncounter encounter)
        {
            return encounter != null && encounter.GameObject != null;
        }

        private static bool IsCaught(PooledEncounter encounter)
        {
            return encounter.Collectible != null && encounter.Collectible.IsCaught;
        }

        private void OnPhaseChanged(FishingPhase phase)
        {
            if (!TryInitialize()) return;
            switch (phase)
            {
                case FishingPhase.PreDive:
                    ResetForRun();
                    break;
                case FishingPhase.Descending:
                    BeginCast();
                    StreamEncounters();
                    break;
                case FishingPhase.Reeling:
                    // On a map the same obstacle records continue streaming on the way up.
                    cleanupPending = castMap == null;
                    break;
                case FishingPhase.SurfaceLaunch:
                    cleanupPending = true;
                    break;
            }
        }

        private void SubscribeToRunController()
        {
            if (!isActiveAndEnabled || runController == null)
            {
                return;
            }

            runController.PhaseChanged -= OnPhaseChanged;
            runController.PhaseChanged += OnPhaseChanged;
        }

        private void UnsubscribeFromRunController()
        {
            if (runController != null)
            {
                runController.PhaseChanged -= OnPhaseChanged;
            }
        }

        private void ValidateSettings()
        {
            initialSpawnDepth = Mathf.Max(0f, initialSpawnDepth);
            obstacleStartDistance = Mathf.Max(0f, obstacleStartDistance);
            obstacleEndDistance = Mathf.Max(0f, obstacleEndDistance);
            routePadding = Mathf.Max(0f, routePadding);
            routeSwing = Mathf.Clamp01(routeSwing);
            routeSteeringFraction = Mathf.Clamp01(routeSteeringFraction);
            placementAttempts = Mathf.Clamp(placementAttempts, 1, 32);
            minimumVerticalSpacing = Mathf.Max(MinimumSpacing, minimumVerticalSpacing);
            maximumVerticalSpacing = Mathf.Max(MinimumSpacing, maximumVerticalSpacing);
            OrderRange(ref minimumVerticalSpacing, ref maximumVerticalSpacing);

            horizontalPadding = Mathf.Max(0f, horizontalPadding);
            lookAheadDistance = Mathf.Max(0f, lookAheadDistance);
            recycleBehindDistance = Mathf.Max(0f, recycleBehindDistance);

            fishWeight = Mathf.Max(0f, fishWeight);
            softHazardWeight = Mathf.Max(0f, softHazardWeight);
            hardObstacleWeight = Mathf.Max(0f, hardObstacleWeight);
            if (fishWeight + softHazardWeight + hardObstacleWeight <= 0f)
            {
                fishWeight = 1f;
            }

            OrderRange(ref minimumFishRotation, ref maximumFishRotation);
            OrderRange(ref minimumSoftHazardRotation, ref maximumSoftHazardRotation);
            OrderRange(ref minimumHardObstacleRotation, ref maximumHardObstacleRotation);
            fishMirrorProbability = Mathf.Clamp01(fishMirrorProbability);

            fishPrewarmCapacity = Mathf.Max(1, fishPrewarmCapacity);
            softHazardPrewarmCapacity = Mathf.Max(1, softHazardPrewarmCapacity);
            hardObstaclePrewarmCapacity = Mathf.Max(1, hardObstaclePrewarmCapacity);

            if (runController != null && runController.Config != null)
            {
                horizontalPadding = Mathf.Min(
                    horizontalPadding,
                    Mathf.Max(0f, runController.CurrentHorizontalLimit - DepthEpsilon));
            }
        }

        private static void OrderRange(ref float minimum, ref float maximum)
        {
            if (minimum <= maximum)
            {
                return;
            }

            float previousMinimum = minimum;
            minimum = maximum;
            maximum = previousMinimum;
        }

        private void DisposeGeneratedObjects()
        {
            if (encountersByObject.Count > 0)
            {
                List<GameObject> generatedObjects = new List<GameObject>(encountersByObject.Keys);
                for (int i = 0; i < generatedObjects.Count; i++)
                {
                    GameObject generatedObject = generatedObjects[i];
                    if (generatedObject == null)
                    {
                        continue;
                    }

                    generatedObject.SetActive(false);
                    DestroyGeneratedObject(generatedObject);
                }
            }

            activeEncounters.Clear();
            mapObstacles.Clear();
            castMap = null;
            encountersByObject.Clear();
            fishPools.Clear();
            softHazardPools.Clear();
            hardObstaclePools.Clear();
            random = null;
            isInitialized = false;
            cleanupPending = false;
            CreatedEncounterCount = 0;
            SpawnedEncounterCount = 0;
            GeneratedThroughDepth = 0f;
            IsGenerationComplete = false;
        }

        private static void DestroyGeneratedObject(UnityEngine.Object target)
        {
            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}
