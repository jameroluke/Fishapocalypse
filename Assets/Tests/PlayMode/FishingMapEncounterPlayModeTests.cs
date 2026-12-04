#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingMapEncounterPlayModeTests
    {
        private GameObject root;
        private Transform encounters;
        private Camera camera;
        private RenderTexture portrait;
        private FishingRunConfig config;
        private FishingRunController run;
        private FishingHookMotor motor;
        private CircleCollider2D hookCollider;
        private FishingEconomyController economy;
        private FishingEncounterSpawner spawner;
        private FishingCollectible[] fish, soft;
        private FishingHardObstacle[] hard;
        private Dictionary<string, GameObject> obstaclesByName;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Map encounter test");
            root.SetActive(false);
            config = Object.Instantiate(AssetDatabase.LoadAssetAtPath<FishingRunConfig>(
                "Assets/Config/FishingRunConfig.asset"));
            var catalog = AssetDatabase.LoadAssetAtPath<FishingEconomyCatalog>("Assets/Config/FishingEconomyCatalog.asset");
            economy = root.AddComponent<FishingEconomyController>();
            Assert.That(economy.Initialize(catalog, new FishingTestSaveStore()), Is.True);
            encounters = Child("Pooled encounters");
            Transform surface = Child("Surface");
            surface.position = new Vector3(0f, 2.5f, 0f); // Depth is relative to the cast, not world zero.
            motor = Child("Hook").gameObject.AddComponent<FishingHookMotor>();
            motor.enabled = false; // The tests move the body; the real phase controller stays active.
            hookCollider = motor.gameObject.AddComponent<CircleCollider2D>();
            hookCollider.isTrigger = true;
            hookCollider.radius = 0.34f;
            hookCollider.offset = new Vector2(0.08f, -0.12f);
            camera = Child("9:16 world camera").gameObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 11f;
            portrait = new RenderTexture(360, 640, 0);
            camera.targetTexture = portrait;
            camera.aspect = 9f / 16f;
            camera.transform.position = new Vector3(0f, surface.position.y, -10f);
            run = root.AddComponent<FishingRunController>();
            var serialized = new SerializedObject(run);
            serialized.FindProperty("worldCamera").objectReferenceValue = camera;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            run.Configure(config, motor, surface);
            spawner = encounters.gameObject.AddComponent<FishingEncounterSpawner>();

            var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Fishing/Encounters" })
                .Select(id => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(id)))
                .OrderBy(prefab => prefab.name, System.StringComparer.Ordinal).ToArray();
            var collectibles = prefabs.Select(p => p.GetComponent<FishingCollectible>()).Where(c => c != null).ToArray();
            fish = collectibles.Where(c => c.Kind == FishingCollectibleKind.Fish).ToArray();
            soft = collectibles.Where(c => c.Kind == FishingCollectibleKind.SoftHazard).ToArray();
            hard = prefabs.Select(p => p.GetComponent<FishingHardObstacle>()).Where(c => c != null).ToArray();
            obstaclesByName = soft.Select(c => c.gameObject).Concat(hard.Select(c => c.gameObject)).ToDictionary(p => p.name);
            spawner.Configure(run, encounters, fish, soft, hard, 8141);
            root.SetActive(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(root);
            Object.Destroy(config);
            Object.Destroy(portrait);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AuthoredPortraitMapsMeetSegmentQuotasAndHaveAContinuousReachableRoute()
        {
            int[] targets = { 8, 24, 48 };
            for (int level = 0; level < targets.Length; level++)
            {
                FishingMapDefinition map = SelectMap(level);
                Assert.That(spawner.PlannedObstacleCount, Is.Zero, "Plan only when a cast actually starts.");
                Assert.That(run.TryCast(), Is.True);
                Assert.That(run.CurrentHorizontalLimit, Is.EqualTo(5.6875f).Within(0.002f));
                Assert.That(spawner.PlannedObstacleCount, Is.EqualTo(targets[level]));
                var all = new SortedDictionary<int, Obstacle>();
                for (int depth = 0; depth < map.MaxDepthMeters; depth += 10)
                {
                    PositionAt(depth, depth);
                    yield return null;
                    var visible = ObserveObstacles();
                    Assert.That(visible.Count, Is.LessThan(targets[level]), "Only nearby records should be resident.");
                    foreach (var pair in visible)
                    {
                        if (all.TryGetValue(pair.Key, out Obstacle previous)) previous.AssertSamePose(pair.Value);
                        else all.Add(pair.Key, pair.Value);
                    }
                    foreach (var item in encounters.GetComponentsInChildren<FishingCollectible>())
                        if (item.Kind == FishingCollectibleKind.Fish)
                        {
                            int expected = Mathf.Max(1, Mathf.CeilToInt(item.BaseMaxHealth * map.FishHealthMultiplier));
                            Assert.That(item.MaxHealth, Is.EqualTo(expected), item.name);
                            Assert.That(item.CurrentHealth, Is.EqualTo(expected), item.name);
                        }
                }
                Assert.That(all.Count, Is.EqualTo(targets[level]), "Every unique planned record should stream in.");
                for (int segment = 0; segment < map.MaxDepthMeters / 100; segment++)
                    Assert.That(all.Values.Count(s => (int)(s.Depth / 100f) == segment), Is.EqualTo(map.ObstaclesPer100Meters));
                Assert.That(all.Values.Any(s => s.Bounds.min.x < 0f && s.Bounds.max.x > 0f), Is.True,
                    "A permanently empty center is not a staggered route.");
                ProveRouteFromLiveBounds(all.Values, map.MaxDepthMeters);
            }
        }

        [UnityTest]
        public IEnumerator ReelRestoresTheSameCameraVisiblePlacementsExceptForCaughtSoftHazards()
        {
            FishingMapDefinition map = SelectMap(2);
            JsonUtility.FromJsonOverwrite("{\"lookAheadDistance\":1,\"recycleBehindDistance\":1}", spawner);
            spawner.Configure(run, encounters, null, soft, null, 7727);
            Assert.That(run.TryCast(), Is.True);
            const float near = 45f;
            PositionAt(near, near);
            yield return null;
            var before = ObserveObstacles();
            Assert.That(before.Count, Is.GreaterThanOrEqualTo(2));
            var consumed = encounters.GetComponentsInChildren<FishingCollectible>()[0];
            int key = DepthKey(run.SurfaceY - consumed.transform.position.y);
            Assert.That(run.TryCollect(consumed), Is.True);
            float far = map.MaxDepthMeters - 1f;
            PositionAt(far, far);
            yield return null;
            Assert.That(ObserveObstacles().Keys.Intersect(before.Keys), Is.Empty, "The old window must have been recycled.");
            PositionAt(map.MaxDepthMeters, far);
            yield return null;
            Assert.That(run.Phase, Is.EqualTo(FishingPhase.Reeling));
            int uniqueSpawns = spawner.SpawnedEncounterCount;
            PositionAt(far, near); // Deliberately several screens away from the hook on return.
            yield return null;
            var after = ObserveObstacles();
            Assert.That(after.ContainsKey(key), Is.False);
            Assert.That(consumed.IsCaught, Is.True);
            Assert.That(run.SoftHazardCount, Is.EqualTo(1));
            foreach (var pair in before)
                if (pair.Key != key)
                {
                    Assert.That(after.ContainsKey(pair.Key), Is.True, "A visible obstacle vanished on return.");
                    pair.Value.AssertSamePose(after[pair.Key]);
                }
            Assert.That(after.Count, Is.EqualTo(before.Count - 1), "No extra or rerolled return hazards.");
            Assert.That(spawner.SpawnedEncounterCount, Is.EqualTo(uniqueSpawns));
            Assert.That(spawner.PlannedObstacleCount, Is.EqualTo(map.ObstacleTarget));

            SelectMap(2);
            Assert.That(consumed.IsCaught, Is.False);
            Assert.That(spawner.ActiveEncounterCount, Is.Zero);
            spawner.enabled = false;
            Assert.That(run.TryCast(), Is.True);
            spawner.enabled = true; // An enable after the cast must recover that cast exactly once.
            PositionAt(near, near);
            yield return null;
            var replay = ObserveObstacles();
            Assert.That(replay.Keys, Is.EquivalentTo(before.Keys), "A new cast resets consumption.");
            foreach (var pair in before) pair.Value.AssertSamePose(replay[pair.Key]);
        }

        [UnityTest]
        public IEnumerator NoSteeringPreservesTheCastLaneAndImpossibleClearanceSkipsPlacements()
        {
            JsonUtility.FromJsonOverwrite("{\"horizontalSpeed\":0}", config);
            FishingMapDefinition map = SelectMap(2);
            Assert.That(run.TryCast(), Is.True);
            Assert.That(spawner.PlannedObstacleCount, Is.EqualTo(map.ObstacleTarget));
            float radius = hookCollider.radius + hookCollider.offset.magnitude;
            for (int depth = 0; depth < map.MaxDepthMeters; depth += 15)
            {
                PositionAt(depth, depth);
                yield return null;
                foreach (var s in ObserveObstacles().Values)
                    Assert.That(s.Bounds.max.x < -radius || s.Bounds.min.x > radius, Is.True,
                        "A stationary hook must fit without steering.");
            }
            hookCollider.radius = 20f;
            Physics2D.SyncTransforms();
            SelectMap(2);
            Assert.That(run.TryCast(), Is.True);
            Assert.That(run.HookClearanceRadius, Is.GreaterThanOrEqualTo(20f));
            Assert.That(spawner.PlannedObstacleCount, Is.Zero, "Skip unsafe slots, never force the target count.");
        }

        [Test]
        public void PooledFishScaleFromBaseAtSpawnAndKeepThatMaximumThroughCatchDamageAndReset()
        {
            GameObject template = Child("Three HP fish").gameObject;
            template.SetActive(false);
            template.AddComponent<CircleCollider2D>().isTrigger = true;
            FishingCollectible species = template.AddComponent<FishingCollectible>();
            species.ConfigureCombat(3, 19, 0);
            JsonUtility.FromJsonOverwrite("{\"minimumVerticalSpacing\":500,\"maximumVerticalSpacing\":500,\"fishPrewarmCapacity\":1}", spawner);
            spawner.Configure(run, encounters, new[] { species }, null, null, 42);
            FishingCollectible previous = null;
            foreach (int level in new[] { 0, 1, 2, 1, 0 })
            {
                SelectMap(level);
                Assert.That(run.TryCast(), Is.True);
                FishingCollectible actor = encounters.GetComponentsInChildren<FishingCollectible>().Single();
                if (previous != null) Assert.That(actor, Is.SameAs(previous));
                previous = actor;
                int expected = new[] { 3, 5, 6 }[level];
                Assert.That(actor.BaseMaxHealth, Is.EqualTo(3));
                Assert.That(actor.MaxHealth, Is.EqualTo(expected));
                Assert.That(actor.CurrentHealth, Is.EqualTo(expected));
                Assert.That(run.TryCollect(actor), Is.True);
                Assert.That(actor.CurrentHealth, Is.EqualTo(expected), "Catch must not reapply the multiplier.");
                Assert.That(actor.TryLaunch(root.transform, Vector2.zero, 0f, 0f), Is.True);
                Assert.That(actor.TryApplyPistolDamage(1, out _), Is.True);
                Assert.That(actor.CurrentHealth, Is.EqualTo(expected - 1));
                Assert.That(actor.FishReward, Is.EqualTo(19));
                run.PrepareRun();
                Assert.That(actor.CurrentHealth, Is.EqualTo(expected));
                Assert.That(species.MaxHealth, Is.EqualTo(3), "The species template is not run state.");
            }
        }

        [UnityTest]
        public IEnumerator FixedSeedMapKeepsLegacyFishRowsSpeciesAndMovement()
        {
            SelectMap(0);
            Assert.That(run.TryCast(), Is.True);

            // A separate no-map rig sees precisely the same row stream and playable width.
            var legacyConfig = ScriptableObject.CreateInstance<FishingRunConfig>();
            try
            {
                JsonUtility.FromJsonOverwrite("{\"maxLineDepth\":100}", legacyConfig);
                Transform pool = Child("Legacy encounters");
                var legacyRun = pool.gameObject.AddComponent<FishingRunController>();
                var serialized = new SerializedObject(legacyRun);
                serialized.FindProperty("worldCamera").objectReferenceValue = camera;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var hook = Child("Legacy hook").gameObject.AddComponent<FishingHookMotor>();
                hook.enabled = false;
                legacyRun.Configure(legacyConfig, hook, root.transform.Find("Surface"));
                var legacySpawner = pool.gameObject.AddComponent<FishingEncounterSpawner>();
                legacySpawner.Configure(legacyRun, pool, fish, soft, hard, 8141);
                Assert.That(legacyRun.TryCast(), Is.True);
                Assert.That(legacyRun.ActiveMap, Is.Null);
                int fishCompared = 0;
                foreach (float depth in new[] { 0f, 8f, 22f, 37f, 58f, 80f, 96f })
                {
                    // A camera already showing later obstacles must not advance the fish cursor.
                    PositionAt(depth, depth + 40f);
                    hook.Body.position = new Vector2(0f, legacyRun.SurfaceY - depth);
                    yield return null;
                    Assert.That(spawner.GeneratedThroughDepth, Is.EqualTo(legacySpawner.GeneratedThroughDepth));
                    var mapped = FishByDepth(encounters);
                    var legacy = FishByDepth(pool);
                    fishCompared += mapped.Length;
                    Assert.That(mapped.Length, Is.EqualTo(legacy.Length));
                    for (int i = 0; i < mapped.Length; i++)
                    {
                        Assert.That(mapped[i].name, Is.EqualTo(legacy[i].name));
                        Assert.That(mapped[i].transform.position.y, Is.EqualTo(legacy[i].transform.position.y));
                        var movement = mapped[i].GetComponent<FishingFishMovement>();
                        var before = legacy[i].GetComponent<FishingFishMovement>();
                        Assert.That(movement.IsMovementActive, Is.True);
                        Assert.That(movement.Pattern, Is.EqualTo(before.Pattern));
                        Assert.That(movement.MovementSpeed, Is.EqualTo(before.MovementSpeed));
                    }
                }
                Assert.That(fishCompared, Is.GreaterThan(0));
            }
            finally { Object.Destroy(legacyConfig); }
        }

        private static FishingCollectible[] FishByDepth(Transform pool) => pool.GetComponentsInChildren<FishingCollectible>()
            .Where(item => item.Kind == FishingCollectibleKind.Fish).OrderBy(item => item.transform.position.y).ToArray();

        private void ProveRouteFromLiveBounds(IEnumerable<Obstacle> obstacles, float cap)
        {
            // Independent witness search: real collider AABBs, real offset hook and motor speeds.
            // A witness holds x across a collider's entire expanded slab, steering only in free water.
            const int samples = 101;
            float limit = run.CurrentHorizontalLimit;
            float radius = hookCollider.radius + hookCollider.offset.magnitude;
            float maxSlope = motor.HorizontalSpeed / motor.DescentSpeed;
            float spacing = 2f * limit / (samples - 1);
            var reachable = new bool[samples];
            reachable[samples / 2] = true;
            float previousEnd = 0f;
            foreach (Obstacle obstacle in obstacles.OrderByDescending(o => o.Bounds.max.y))
            {
                Bounds b = obstacle.Bounds;
                Assert.That(b.min.x, Is.GreaterThanOrEqualTo(-limit));
                Assert.That(b.max.x, Is.LessThanOrEqualTo(limit));
                float top = run.SurfaceY - b.max.y - radius, bottom = run.SurfaceY - b.min.y + radius;
                Assert.That(top, Is.GreaterThanOrEqualTo(8f), "Opening clearance includes the entire collider.");
                Assert.That(bottom, Is.LessThanOrEqualTo(cap - 5f), "Terminal clearance includes the entire collider.");
                Assert.That(top, Is.GreaterThanOrEqualTo(previousEnd), "Inflated obstacle slabs overlap.");
                float lateral = (top - previousEnd) * maxSlope;
                var next = new bool[samples];
                for (int i = 0; i < samples; i++)
                {
                    float x = -limit + i * spacing;
                    if (x >= b.min.x - radius && x <= b.max.x + radius) continue;
                    for (int j = 0; j < samples; j++)
                        if (reachable[j] && Mathf.Abs(i - j) * spacing <= lateral)
                        {
                            next[i] = true;
                            break;
                        }
                }
                Assert.That(next.Any(ok => ok), Is.True, $"No reachable gap at {obstacle.Depth:F1} m.");
                reachable = next;
                previousEnd = bottom;
            }
            Assert.That(Enumerable.Range(0, samples).Any(i => reachable[i] &&
                Mathf.Abs(i - samples / 2) * spacing <= (cap - previousEnd) * maxSlope), Is.True,
                "The route must reach the terminal transition from the last gap.");
        }

        private Dictionary<int, Obstacle> ObserveObstacles()
        {
            Physics2D.SyncTransforms();
            var observed = new Dictionary<int, Obstacle>();
            foreach (Transform actor in encounters)
            {
                if (!actor.gameObject.activeInHierarchy || actor.TryGetComponent(out FishingCollectible c) &&
                    c.Kind == FishingCollectibleKind.Fish) continue;
                Assert.That(run.ActiveMap.AllowsObstacle(obstaclesByName[actor.name]), Is.True, actor.name);
                var colliders = actor.GetComponentsInChildren<Collider2D>();
                Assert.That(colliders, Is.Not.Empty);
                Bounds bounds = colliders[0].bounds;
                for (int i = 1; i < colliders.Length; i++) bounds.Encapsulate(colliders[i].bounds);
                float depth = run.SurfaceY - actor.position.y;
                int key = DepthKey(depth);
                Assert.That(observed.ContainsKey(key), Is.False, "Duplicate active placement.");
                observed.Add(key, new Obstacle(actor, depth, bounds));
            }
            return observed;
        }

        private readonly struct Obstacle
        {
            public readonly float Depth;
            public readonly Bounds Bounds;
            private readonly string name;
            private readonly Vector3 position;
            private readonly Quaternion rotation;
            public Obstacle(Transform actor, float depth, Bounds bounds)
            {
                Depth = depth; Bounds = bounds; name = actor.name; position = actor.position; rotation = actor.rotation;
            }
            public void AssertSamePose(Obstacle other)
            {
                Assert.That(other.name, Is.EqualTo(name));
                Assert.That(Vector3.Distance(position, other.position), Is.LessThan(0.001f));
                Assert.That(Quaternion.Angle(rotation, other.rotation), Is.LessThan(0.05f));
            }
        }

        private FishingMapDefinition SelectMap(int index)
        {
            run.PrepareRun();
            PositionAt(0f, 0f);
            var map = config.Maps[index];
            for (int i = 0; i < index; i++)
                Assert.That(economy.TryCompleteMap(config.Maps[i], out string error), Is.True, error);
            Assert.That(run.TrySelectMap(map), Is.True);
            Assert.That(run.ActiveMap, Is.SameAs(map));
            return map;
        }

        private void PositionAt(float hookDepth, float cameraDepth)
        {
            motor.Body.position = new Vector2(0f, run.SurfaceY - hookDepth);
            camera.transform.position = new Vector3(0f, run.SurfaceY - cameraDepth, -10f);
        }

        private static int DepthKey(float depth) => Mathf.RoundToInt(depth * 1000f);

        private Transform Child(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            return child.transform;
        }
    }
}
#endif
