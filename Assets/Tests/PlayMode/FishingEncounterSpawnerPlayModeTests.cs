using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingEncounterSpawnerPlayModeTests
    {
        private GameObject testRoot;
        private FishingRunConfig config;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            testRoot = new GameObject("Encounter Spawner Test Root");
            config = ScriptableObject.CreateInstance<FishingRunConfig>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(testRoot);
            Object.Destroy(config);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SerializedRangesControlRowsAndGenerationStopsAtMaximumDepth()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"maxLineDepth\":5.0,\"lineSpeed\":0.01,\"horizontalLimit\":3.0}",
                config);
            const string settings =
                "{\"initialSpawnDepth\":1.0," +
                "\"obstacleStartDistance\":8.0," +
                "\"minimumVerticalSpacing\":1.0,\"maximumVerticalSpacing\":1.0," +
                "\"horizontalPadding\":0.5," +
                "\"fishWeight\":1.0,\"softHazardWeight\":0.0,\"hardObstacleWeight\":0.0," +
                "\"minimumFishRotation\":17.0,\"maximumFishRotation\":17.0," +
                "\"mirrorFish\":true,\"fishMirrorProbability\":1.0," +
                "\"lookAheadDistance\":10.0,\"recycleBehindDistance\":2.0," +
                "\"fishPrewarmCapacity\":12,\"softHazardPrewarmCapacity\":1," +
                "\"hardObstaclePrewarmCapacity\":1}";

            FishingEncounterSpawner spawner = CreateSpawnerRig(
                "Bounds Rig",
                settings,
                8128,
                out FishingRunController controller,
                out _,
                out Transform encounterRoot);

            Assert.That(spawner.CreatedEncounterCount, Is.EqualTo(14),
                "Configure should eagerly prewarm each category to its serialized capacity.");
            Assert.That(controller.TryCast(), Is.True);
            yield return null;

            FishingCollectible[] encounters =
                encounterRoot.GetComponentsInChildren<FishingCollectible>(false);
            Assert.That(encounters, Has.Length.EqualTo(5));
            Assert.That(encounterRoot.GetComponentsInChildren<FishingHardObstacle>(false), Is.Empty);
            Assert.That(spawner.ActiveEncounterCount, Is.EqualTo(5));
            Assert.That(spawner.SpawnedEncounterCount, Is.EqualTo(5));
            Assert.That(spawner.CreatedEncounterCount, Is.EqualTo(14));
            Assert.That(spawner.GeneratedThroughDepth, Is.EqualTo(5f).Within(0.001f));
            Assert.That(spawner.IsGenerationComplete, Is.True);

            List<float> depths = new List<float>();
            for (int i = 0; i < encounters.Length; i++)
            {
                FishingCollectible encounter = encounters[i];
                float depth = -encounter.transform.position.y;
                depths.Add(depth);

                Assert.That(encounter.Kind, Is.EqualTo(FishingCollectibleKind.Fish));
                Assert.That(Mathf.Abs(encounter.transform.position.x), Is.LessThanOrEqualTo(2.5f + 0.001f));
                Assert.That(depth, Is.LessThanOrEqualTo(config.MaxLineDepth + 0.001f));
                Assert.That(
                    Mathf.Abs(Mathf.DeltaAngle(encounter.transform.eulerAngles.z, 17f)),
                    Is.LessThan(0.01f));
                Assert.That(encounter.transform.localScale.x, Is.LessThan(0f));
            }

            depths.Sort();
            Assert.That(depths, Is.EqualTo(new[] { 1f, 2f, 3f, 4f, 5f }).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator ObstacleStartDistanceKeepsBothHazardTypesClearAcrossStreamingAndNewCasts()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"maxLineDepth\":30.0,\"lineSpeed\":0.01,\"horizontalLimit\":3.0}",
                config);
            const string settings =
                "{\"initialSpawnDepth\":1.0,\"obstacleStartDistance\":8.0," +
                "\"minimumVerticalSpacing\":1.0,\"maximumVerticalSpacing\":1.0," +
                "\"fishWeight\":0.0,\"softHazardWeight\":1.0,\"hardObstacleWeight\":1.0," +
                "\"lookAheadDistance\":4.0,\"recycleBehindDistance\":100.0}";
            FishingEncounterSpawner spawner = CreateSpawnerRig(
                "Obstacle Clearance Rig",
                settings,
                24681357,
                out FishingRunController controller,
                out FishingHookMotor motor,
                out Transform encounterRoot);

            Assert.That(controller.TryCast(), Is.True);
            yield return null;

            Assert.That(spawner.ActiveEncounterCount, Is.Zero);
            Assert.That(spawner.SpawnedEncounterCount, Is.Zero);

            motor.Body.position = new Vector2(0f, -20f);
            yield return null;

            FishingCollectible[] softHazards =
                encounterRoot.GetComponentsInChildren<FishingCollectible>(false);
            FishingHardObstacle[] hardObstacles =
                encounterRoot.GetComponentsInChildren<FishingHardObstacle>(false);
            Assert.That(softHazards, Is.Not.Empty);
            Assert.That(hardObstacles, Is.Not.Empty);
            Assert.That(spawner.SpawnedEncounterCount, Is.EqualTo(17),
                "Only rows at depths 8 through 24 should spawn obstacles.");
            List<float> depths = new List<float>();
            foreach (FishingCollectible hazard in softHazards)
            {
                Assert.That(hazard.Kind, Is.EqualTo(FishingCollectibleKind.SoftHazard));
                depths.Add(-hazard.transform.position.y);
            }
            foreach (FishingHardObstacle obstacle in hardObstacles)
            {
                depths.Add(-obstacle.transform.position.y);
            }
            Assert.That(depths, Has.All.GreaterThanOrEqualTo(8f));
            Assert.That(depths, Does.Contain(8f),
                "The first eligible row is exactly the configured start distance.");

            controller.PrepareRun();
            yield return null;
            Assert.That(spawner.ActiveEncounterCount, Is.Zero);
            Assert.That(controller.TryCast(), Is.True);
            yield return null;
            Assert.That(spawner.ActiveEncounterCount, Is.Zero);
            Assert.That(spawner.SpawnedEncounterCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator FixedSeedReproducesTheCompleteRandomizedLayout()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"maxLineDepth\":12.0,\"lineSpeed\":0.01,\"horizontalLimit\":4.0}",
                config);
            const string settings =
                "{\"initialSpawnDepth\":0.75," +
                "\"minimumVerticalSpacing\":0.8,\"maximumVerticalSpacing\":1.4," +
                "\"horizontalPadding\":0.4," +
                "\"fishWeight\":6.0,\"softHazardWeight\":3.0,\"hardObstacleWeight\":2.0," +
                "\"minimumFishRotation\":-10.0,\"maximumFishRotation\":10.0," +
                "\"minimumSoftHazardRotation\":-30.0,\"maximumSoftHazardRotation\":30.0," +
                "\"minimumHardObstacleRotation\":-8.0,\"maximumHardObstacleRotation\":8.0," +
                "\"mirrorFish\":true,\"fishMirrorProbability\":0.5," +
                "\"lookAheadDistance\":20.0,\"recycleBehindDistance\":2.0," +
                "\"fishPrewarmCapacity\":16,\"softHazardPrewarmCapacity\":16," +
                "\"hardObstaclePrewarmCapacity\":16}";

            FishingEncounterSpawner firstSpawner = CreateSpawnerRig(
                "First Seed Rig",
                settings,
                24681357,
                out FishingRunController firstController,
                out _,
                out Transform firstEncounterRoot);
            FishingEncounterSpawner secondSpawner = CreateSpawnerRig(
                "Second Seed Rig",
                settings,
                24681357,
                out FishingRunController secondController,
                out _,
                out Transform secondEncounterRoot);

            Assert.That(firstController.TryCast(), Is.True);
            Assert.That(secondController.TryCast(), Is.True);
            yield return null;

            Assert.That(firstSpawner.IsGenerationComplete, Is.True);
            Assert.That(secondSpawner.IsGenerationComplete, Is.True);
            Assert.That(firstSpawner.SpawnedEncounterCount, Is.GreaterThan(1));
            Assert.That(secondSpawner.SpawnedEncounterCount, Is.EqualTo(firstSpawner.SpawnedEncounterCount));
            Assert.That(BuildLayoutFingerprint(secondEncounterRoot),
                Is.EqualTo(BuildLayoutFingerprint(firstEncounterRoot)));
        }

        [UnityTest]
        public IEnumerator PassedEncountersAreReusedWhileCaughtFishRemainCheckedOutUntilPrepareRun()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"maxLineDepth\":50.0,\"lineSpeed\":0.01,\"horizontalLimit\":3.0}",
                config);
            const string settings =
                "{\"initialSpawnDepth\":1.0," +
                "\"minimumVerticalSpacing\":1.0,\"maximumVerticalSpacing\":1.0," +
                "\"fishWeight\":1.0,\"softHazardWeight\":0.0,\"hardObstacleWeight\":0.0," +
                "\"lookAheadDistance\":4.0,\"recycleBehindDistance\":1.0," +
                "\"fishPrewarmCapacity\":8,\"softHazardPrewarmCapacity\":1," +
                "\"hardObstaclePrewarmCapacity\":1}";

            FishingEncounterSpawner spawner = CreateSpawnerRig(
                "Reuse Rig",
                settings,
                99,
                out FishingRunController controller,
                out FishingHookMotor motor,
                out Transform encounterRoot);

            Assert.That(controller.TryCast(), Is.True);
            yield return null;

            FishingCollectible[] initialEncounters =
                encounterRoot.GetComponentsInChildren<FishingCollectible>(false);
            Assert.That(initialEncounters, Has.Length.EqualTo(4));
            HashSet<int> initialIds = new HashSet<int>();
            FishingCollectible caughtFish = initialEncounters[0];
            for (int i = 0; i < initialEncounters.Length; i++)
            {
                initialIds.Add(initialEncounters[i].GetInstanceID());
                if (initialEncounters[i].transform.position.y > caughtFish.transform.position.y)
                {
                    caughtFish = initialEncounters[i];
                }
            }

            Assert.That(controller.TryCollect(caughtFish), Is.True);
            int createdAfterPrewarm = spawner.CreatedEncounterCount;
            motor.Body.position = new Vector2(0f, -7f);
            yield return null;

            Assert.That(caughtFish.IsCaught, Is.True);
            Assert.That(caughtFish.gameObject.activeSelf, Is.True);
            Assert.That(caughtFish.transform.parent, Is.Not.EqualTo(encounterRoot));
            Assert.That(spawner.CreatedEncounterCount, Is.EqualTo(createdAfterPrewarm),
                "A warmed streaming window should recycle instead of allocating.");

            FishingCollectible[] streamedEncounters =
                encounterRoot.GetComponentsInChildren<FishingCollectible>(false);
            bool reusedInitialInstance = false;
            for (int i = 0; i < streamedEncounters.Length; i++)
            {
                if (initialIds.Contains(streamedEncounters[i].GetInstanceID()))
                {
                    reusedInitialInstance = true;
                    break;
                }
            }

            Assert.That(reusedInitialInstance, Is.True);

            controller.PrepareRun();
            yield return null;

            Assert.That(caughtFish.IsCaught, Is.False);
            Assert.That(caughtFish.gameObject.activeSelf, Is.False);
            Assert.That(caughtFish.transform.parent, Is.EqualTo(encounterRoot));
            Assert.That(spawner.ActiveEncounterCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator HardObstacleReelStopsGenerationAndDefersPoolCleanupUntilLateUpdate()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"maxLineDepth\":50.0,\"lineSpeed\":0.01,\"horizontalLimit\":3.0}",
                config);
            const string settings =
                "{\"initialSpawnDepth\":1.0," +
                "\"minimumVerticalSpacing\":1.0,\"maximumVerticalSpacing\":1.0," +
                "\"fishWeight\":0.0,\"softHazardWeight\":0.0,\"hardObstacleWeight\":1.0," +
                "\"lookAheadDistance\":4.0,\"recycleBehindDistance\":1.0," +
                "\"fishPrewarmCapacity\":1,\"softHazardPrewarmCapacity\":1," +
                "\"hardObstaclePrewarmCapacity\":8}";

            FishingEncounterSpawner spawner = CreateSpawnerRig(
                "Hard Obstacle Rig",
                settings,
                123,
                out FishingRunController controller,
                out FishingHookMotor motor,
                out Transform encounterRoot);

            Assert.That(controller.TryCast(), Is.True);
            yield return null;

            FishingHardObstacle[] obstacles =
                encounterRoot.GetComponentsInChildren<FishingHardObstacle>(false);
            Assert.That(obstacles, Has.Length.EqualTo(4));
            int activeBeforeReel = spawner.ActiveEncounterCount;
            int spawnedBeforeReel = spawner.SpawnedEncounterCount;

            Assert.That(controller.HitHardObstacle(obstacles[0]), Is.True);
            Assert.That(spawner.ActiveEncounterCount, Is.EqualTo(activeBeforeReel),
                "Pool releases must not occur inside the hard-obstacle callback.");
            motor.Body.position = new Vector2(0f, -20f);

            yield return null;

            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Reeling));
            Assert.That(spawner.SpawnedEncounterCount, Is.EqualTo(spawnedBeforeReel));
            Assert.That(spawner.ActiveEncounterCount, Is.Zero);
            Assert.That(encounterRoot.GetComponentsInChildren<FishingHardObstacle>(false), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FishMovementChangesOnlyHorizontalPosition()
        {
            FishingFishMovement movement = CreateMovingFish(
                "Horizontal Fish",
                "{\"pattern\":0,\"movementSpeed\":2.0}",
                new Vector3(-1f, -3f, 2f));
            Vector3 start = movement.transform.position;

            movement.BeginMovement(-4f, 4f, 1f);
            yield return new WaitForSeconds(0.1f);

            Vector3 end = movement.transform.position;
            Assert.That(end.x, Is.GreaterThan(start.x));
            Assert.That(end.y, Is.EqualTo(start.y).Within(0.0001f));
            Assert.That(end.z, Is.EqualTo(start.z).Within(0.0001f));
        }

        [UnityTest]
        public IEnumerator FishProfilesProduceDifferentHorizontalSpeeds()
        {
            FishingFishMovement smallFry = CreateMovingFish(
                "Small Fry Profile",
                "{\"pattern\":1,\"movementSpeed\":0.8,\"patternFrequency\":0.65,\"slowSpeedRatio\":0.3}",
                new Vector3(-2f, -2f, 0f));
            FishingFishMovement mediumSwimmer = CreateMovingFish(
                "Medium Swimmer Profile",
                "{\"pattern\":0,\"movementSpeed\":1.6}",
                new Vector3(-2f, -4f, 0f));

            smallFry.BeginMovement(-5f, 5f, 1f);
            mediumSwimmer.BeginMovement(-5f, 5f, 1f);
            yield return new WaitForSeconds(0.1f);

            Assert.That(smallFry.Pattern, Is.EqualTo(FishingFishMovementPattern.Surge));
            Assert.That(mediumSwimmer.Pattern, Is.EqualTo(FishingFishMovementPattern.Steady));
            Assert.That(mediumSwimmer.MovementSpeed, Is.GreaterThan(smallFry.MovementSpeed));
            Assert.That(
                mediumSwimmer.transform.position.x + 2f,
                Is.GreaterThan(smallFry.transform.position.x + 2f));
        }

        [UnityTest]
        public IEnumerator CaughtFishStopsSwimmingImmediately()
        {
            FishingFishMovement movement = CreateMovingFish(
                "Caught Fish",
                "{\"pattern\":0,\"movementSpeed\":3.0}",
                new Vector3(0f, -2f, 0f));
            movement.BeginMovement(-5f, 5f, 1f);
            yield return null;

            GameObject attachment = new GameObject("Catch Attachment");
            attachment.transform.SetParent(testRoot.transform);
            FishingCollectible collectible = movement.GetComponent<FishingCollectible>();
            Assert.That(collectible.TryAttach(attachment.transform, 0, config), Is.True);
            Vector3 attachedPosition = movement.transform.localPosition;

            yield return new WaitForSeconds(0.1f);

            Assert.That(movement.IsMovementActive, Is.False);
            Assert.That(movement.CurrentHorizontalSpeed, Is.Zero);
            Assert.That(movement.transform.localPosition, Is.EqualTo(attachedPosition));
        }

        [Test]
        public void OnValidateSanitizesEverySerializedRangeAndCapacity()
        {
            JsonUtility.FromJsonOverwrite("{\"horizontalLimit\":3.0}", config);
            GameObject rigRoot = new GameObject("Validation Rig");
            rigRoot.transform.SetParent(testRoot.transform);
            FishingRunController controller = CreateConfiguredController(rigRoot.transform, out _);
            FishingEncounterSpawner spawner = rigRoot.AddComponent<FishingEncounterSpawner>();
            JsonUtility.FromJsonOverwrite(
                "{\"initialSpawnDepth\":-1.0," +
                "\"obstacleStartDistance\":-8.0," +
                "\"minimumVerticalSpacing\":4.0,\"maximumVerticalSpacing\":-2.0," +
                "\"horizontalPadding\":100.0," +
                "\"fishWeight\":-1.0,\"softHazardWeight\":-2.0,\"hardObstacleWeight\":-3.0," +
                "\"minimumFishRotation\":10.0,\"maximumFishRotation\":-10.0," +
                "\"minimumSoftHazardRotation\":30.0,\"maximumSoftHazardRotation\":-30.0," +
                "\"minimumHardObstacleRotation\":8.0,\"maximumHardObstacleRotation\":-8.0," +
                "\"fishMirrorProbability\":2.0," +
                "\"lookAheadDistance\":-4.0,\"recycleBehindDistance\":-1.0," +
                "\"fishPrewarmCapacity\":0,\"softHazardPrewarmCapacity\":-1," +
                "\"hardObstaclePrewarmCapacity\":0}",
                spawner);
            SetSerializedField(spawner, "runController", controller);

            spawner.SendMessage("OnValidate", SendMessageOptions.RequireReceiver);

            Assert.That(GetSerializedField<float>(spawner, "initialSpawnDepth"), Is.GreaterThanOrEqualTo(0f));
            Assert.That(GetSerializedField<float>(spawner, "obstacleStartDistance"), Is.Zero);
            AssertOrderedNonNegativeRange(spawner, "minimumVerticalSpacing", "maximumVerticalSpacing");
            AssertOrderedRange(spawner, "minimumFishRotation", "maximumFishRotation");
            AssertOrderedRange(spawner, "minimumSoftHazardRotation", "maximumSoftHazardRotation");
            AssertOrderedRange(spawner, "minimumHardObstacleRotation", "maximumHardObstacleRotation");
            Assert.That(GetSerializedField<float>(spawner, "horizontalPadding"),
                Is.InRange(0f, config.HorizontalLimit));
            Assert.That(GetSerializedField<float>(spawner, "fishWeight"), Is.GreaterThanOrEqualTo(0f));
            Assert.That(GetSerializedField<float>(spawner, "softHazardWeight"), Is.GreaterThanOrEqualTo(0f));
            Assert.That(GetSerializedField<float>(spawner, "hardObstacleWeight"), Is.GreaterThanOrEqualTo(0f));
            Assert.That(
                GetSerializedField<float>(spawner, "fishWeight") +
                GetSerializedField<float>(spawner, "softHazardWeight") +
                GetSerializedField<float>(spawner, "hardObstacleWeight"),
                Is.GreaterThan(0f));
            Assert.That(GetSerializedField<float>(spawner, "fishMirrorProbability"), Is.InRange(0f, 1f));
            Assert.That(GetSerializedField<float>(spawner, "lookAheadDistance"), Is.GreaterThanOrEqualTo(0f));
            Assert.That(GetSerializedField<float>(spawner, "recycleBehindDistance"), Is.GreaterThanOrEqualTo(0f));
            Assert.That(GetSerializedField<int>(spawner, "fishPrewarmCapacity"), Is.GreaterThanOrEqualTo(1));
            Assert.That(GetSerializedField<int>(spawner, "softHazardPrewarmCapacity"), Is.GreaterThanOrEqualTo(1));
            Assert.That(GetSerializedField<int>(spawner, "hardObstaclePrewarmCapacity"), Is.GreaterThanOrEqualTo(1));
        }

        private FishingEncounterSpawner CreateSpawnerRig(
            string rigName,
            string serializedSettings,
            int seed,
            out FishingRunController controller,
            out FishingHookMotor motor,
            out Transform encounterRoot)
        {
            GameObject rigRoot = new GameObject(rigName);
            rigRoot.transform.SetParent(testRoot.transform);
            controller = CreateConfiguredController(rigRoot.transform, out motor);

            GameObject encounterRootObject = new GameObject("Encounter Root");
            encounterRootObject.transform.SetParent(rigRoot.transform);
            encounterRoot = encounterRootObject.transform;

            FishingCollectible fishPrefab = CreateCollectibleTemplate(
                rigRoot.transform,
                "Fish Template",
                FishingCollectibleKind.Fish);
            FishingCollectible softHazardPrefab = CreateCollectibleTemplate(
                rigRoot.transform,
                "Soft Hazard Template",
                FishingCollectibleKind.SoftHazard);
            FishingHardObstacle hardObstaclePrefab = CreateHardObstacleTemplate(rigRoot.transform);

            FishingEncounterSpawner spawner = rigRoot.AddComponent<FishingEncounterSpawner>();
            JsonUtility.FromJsonOverwrite("{\"obstacleStartDistance\":0.0}", spawner);
            JsonUtility.FromJsonOverwrite(serializedSettings, spawner);
            spawner.Configure(
                controller,
                encounterRoot,
                new[] { fishPrefab },
                new[] { softHazardPrefab },
                new[] { hardObstaclePrefab },
                seed);
            return spawner;
        }

        private FishingRunController CreateConfiguredController(
            Transform rigRoot,
            out FishingHookMotor motor)
        {
            GameObject surface = new GameObject("Surface Anchor");
            surface.transform.SetParent(rigRoot);
            surface.transform.position = Vector3.zero;

            GameObject hook = new GameObject("Hook");
            hook.transform.SetParent(rigRoot);
            motor = hook.AddComponent<FishingHookMotor>();

            GameObject catchAnchor = new GameObject("Catch Anchor");
            catchAnchor.transform.SetParent(hook.transform, false);

            FishingRunController controller = rigRoot.gameObject.AddComponent<FishingRunController>();
            controller.Configure(config, motor, surface.transform, catchAnchor.transform);
            return controller;
        }

        private static FishingCollectible CreateCollectibleTemplate(
            Transform parent,
            string templateName,
            FishingCollectibleKind kind)
        {
            GameObject template = new GameObject(templateName);
            template.transform.SetParent(parent);
            template.AddComponent<CircleCollider2D>().isTrigger = true;
            FishingCollectible collectible = template.AddComponent<FishingCollectible>();
            collectible.Configure(kind, templateName, 0.5f);
            if (kind == FishingCollectibleKind.Fish)
            {
                template.AddComponent<FishingFishMovement>();
            }
            template.SetActive(false);
            return collectible;
        }

        private FishingFishMovement CreateMovingFish(
            string fishName,
            string serializedMovement,
            Vector3 position)
        {
            GameObject fish = new GameObject(fishName);
            fish.transform.SetParent(testRoot.transform);
            fish.transform.position = position;
            fish.AddComponent<CircleCollider2D>().isTrigger = true;
            FishingCollectible collectible = fish.AddComponent<FishingCollectible>();
            collectible.Configure(FishingCollectibleKind.Fish, fishName, 0.5f);
            FishingFishMovement movement = fish.AddComponent<FishingFishMovement>();
            JsonUtility.FromJsonOverwrite(serializedMovement, movement);
            return movement;
        }

        private static FishingHardObstacle CreateHardObstacleTemplate(Transform parent)
        {
            GameObject template = new GameObject("Hard Obstacle Template");
            template.transform.SetParent(parent);
            template.AddComponent<BoxCollider2D>();
            FishingHardObstacle obstacle = template.AddComponent<FishingHardObstacle>();
            obstacle.Configure("Hard Obstacle Template");
            template.SetActive(false);
            return obstacle;
        }

        private static string BuildLayoutFingerprint(Transform encounterRoot)
        {
            List<LayoutEntry> entries = new List<LayoutEntry>();
            FishingCollectible[] collectibles =
                encounterRoot.GetComponentsInChildren<FishingCollectible>(false);
            for (int i = 0; i < collectibles.Length; i++)
            {
                FishingCollectible collectible = collectibles[i];
                entries.Add(new LayoutEntry(
                    -collectible.transform.position.y,
                    collectible.Kind == FishingCollectibleKind.Fish ? "Fish" : "Soft",
                    collectible.DisplayName,
                    collectible.transform));
            }

            FishingHardObstacle[] obstacles =
                encounterRoot.GetComponentsInChildren<FishingHardObstacle>(false);
            for (int i = 0; i < obstacles.Length; i++)
            {
                FishingHardObstacle obstacle = obstacles[i];
                entries.Add(new LayoutEntry(
                    -obstacle.transform.position.y,
                    "Hard",
                    obstacle.DisplayName,
                    obstacle.transform));
            }

            entries.Sort((left, right) => left.Depth.CompareTo(right.Depth));
            List<string> serializedEntries = new List<string>();
            for (int i = 0; i < entries.Count; i++)
            {
                serializedEntries.Add(entries[i].ToFingerprint());
            }

            return string.Join("|", serializedEntries);
        }

        private static void AssertOrderedNonNegativeRange(
            FishingEncounterSpawner spawner,
            string minimumField,
            string maximumField)
        {
            float minimum = GetSerializedField<float>(spawner, minimumField);
            float maximum = GetSerializedField<float>(spawner, maximumField);
            Assert.That(minimum, Is.GreaterThanOrEqualTo(0f));
            Assert.That(maximum, Is.GreaterThanOrEqualTo(minimum));
        }

        private static void AssertOrderedRange(
            FishingEncounterSpawner spawner,
            string minimumField,
            string maximumField)
        {
            float minimum = GetSerializedField<float>(spawner, minimumField);
            float maximum = GetSerializedField<float>(spawner, maximumField);
            Assert.That(maximum, Is.GreaterThanOrEqualTo(minimum));
        }

        private static T GetSerializedField<T>(FishingEncounterSpawner spawner, string fieldName)
        {
            FieldInfo field = typeof(FishingEncounterSpawner).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Missing serialized field '{fieldName}'.");
            return (T)field.GetValue(spawner);
        }

        private static void SetSerializedField<T>(
            FishingEncounterSpawner spawner,
            string fieldName,
            T value)
        {
            FieldInfo field = typeof(FishingEncounterSpawner).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Missing serialized field '{fieldName}'.");
            field.SetValue(spawner, value);
        }

        private readonly struct LayoutEntry
        {
            public LayoutEntry(float depth, string kind, string displayName, Transform transform)
            {
                Depth = depth;
                this.kind = kind;
                this.displayName = displayName;
                x = transform.position.x;
                rotation = transform.eulerAngles.z;
                scaleX = transform.localScale.x;
            }

            public float Depth { get; }

            private readonly string kind;
            private readonly string displayName;
            private readonly float x;
            private readonly float rotation;
            private readonly float scaleX;

            public string ToFingerprint()
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}:{1}:{2:F4}:{3:F4}:{4:F4}:{5:F4}",
                    kind,
                    displayName,
                    Depth,
                    x,
                    rotation,
                    scaleX);
            }
        }
    }
}
