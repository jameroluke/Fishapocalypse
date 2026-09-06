using System.Collections;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingPhase2PlayModeTests
    {
        private GameObject testRoot;
        private FishingRunConfig config;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            testRoot = new GameObject("Phase 2 Test Root");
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
        public IEnumerator DescendingSteeringMovesHorizontallyAndClampsToBounds()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"lineSpeed\":2.0,\"horizontalSpeed\":4.0,\"horizontalLimit\":0.5}",
                config);
            FishingRunController controller = CreateConfiguredController(out FishingHookMotor motor, out _);

            Assert.That(controller.SetSteering(1f), Is.False);
            Assert.That(controller.TryCast(), Is.True);
            Assert.That(controller.SetSteering(1f), Is.True);
            float initialY = motor.Body.position.y;

            yield return new WaitForFixedUpdate();

            Assert.That(motor.Body.position.x, Is.GreaterThan(0f));
            Assert.That(motor.Body.position.y, Is.LessThan(initialY));

            motor.Body.position = new Vector2(0.49f, motor.Body.position.y);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.That(motor.Body.position.x, Is.EqualTo(0.5f).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator FishAndSoftHazardsAttachOnceWithSeparateCapacityRules()
        {
            JsonUtility.FromJsonOverwrite("{\"hookCapacity\":2}", config);
            FishingRunController controller = CreateConfiguredController(out FishingHookMotor motor, out _);
            controller.TryCast();
            motor.Body.position = new Vector2(0f, -10f);
            int reelRequests = 0;
            controller.ReelRequested += reason =>
            {
                reelRequests++;
                Assert.That(reason, Is.EqualTo(FishingReelReason.HookCapacityReached));
            };

            FishingCollectible fishA = CreateCollectible("Fish A", FishingCollectibleKind.Fish);
            FishingCollectible fishB = CreateCollectible("Fish B", FishingCollectibleKind.Fish);
            FishingCollectible fishC = CreateCollectible("Fish C", FishingCollectibleKind.Fish);
            FishingCollectible trash = CreateCollectible("Plastic", FishingCollectibleKind.SoftHazard);

            Assert.That(controller.TryCollect(fishA), Is.True);
            Assert.That(controller.TryCollect(fishA), Is.False);
            Assert.That(controller.TryCollect(trash), Is.True);
            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Descending));
            Assert.That(fishA.transform.localPosition.y, Is.GreaterThan(0f));
            Assert.That(trash.transform.localPosition.y, Is.GreaterThan(0f));
            Assert.That(controller.TryCollect(fishB), Is.True);
            Assert.That(controller.TryCollect(fishC), Is.False);
            Assert.That(controller.TryCollect(CreateCollectible("Late Trash", FishingCollectibleKind.SoftHazard)), Is.False);

            Assert.That(controller.CatchCount, Is.EqualTo(2));
            Assert.That(controller.SoftHazardCount, Is.EqualTo(1));
            Assert.That(controller.CaughtItems.Count, Is.EqualTo(3));
            Assert.That(fishA.IsCaught, Is.True);
            Assert.That(fishC.IsCaught, Is.False);
            Assert.That(trash.IsCaught, Is.True);
            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Reeling));
            Assert.That(controller.LineDamaged, Is.False);
            Assert.That(reelRequests, Is.EqualTo(1));
            Assert.That(motor.IsDescending, Is.False);
            Assert.That(motor.IsReeling, Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator StartingCapacityReelsOnThirtiethFish()
        {
            yield return AssertCapacityTriggersReel(30);
        }

        [UnityTest]
        public IEnumerator UpgradedCapacityReelsOnFiftiethFish()
        {
            yield return AssertCapacityTriggersReel(50);
        }

        private IEnumerator AssertCapacityTriggersReel(int capacity)
        {
            JsonUtility.FromJsonOverwrite("{\"hookCapacity\":" + capacity + "}", config);
            FishingRunController controller = CreateConfiguredController(out FishingHookMotor motor, out _);
            Assert.That(controller.TryCast(), Is.True);
            motor.Body.position = new Vector2(0f, -10f);
            int reelRequests = 0;
            int lastNotifiedCatchCount = 0;
            controller.CatchChanged += () => lastNotifiedCatchCount = controller.CatchCount;
            controller.ReelRequested += reason =>
            {
                reelRequests++;
                Assert.That(reason, Is.EqualTo(FishingReelReason.HookCapacityReached));
                Assert.That(lastNotifiedCatchCount, Is.EqualTo(capacity));
            };

            for (int index = 0; index < capacity - 1; index++)
            {
                Assert.That(controller.TryCollect(CreateCollectible("Fish " + index, FishingCollectibleKind.Fish)), Is.True);
                Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Descending));
            }

            Assert.That(reelRequests, Is.Zero);
            Assert.That(controller.TryCollect(CreateCollectible("Final Fish", FishingCollectibleKind.Fish)), Is.True);
            Assert.That(controller.TryCollect(CreateCollectible("Overflow Fish", FishingCollectibleKind.Fish)), Is.False);
            Assert.That(controller.CatchCount, Is.EqualTo(capacity));
            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Reeling));
            Assert.That(controller.LineDamaged, Is.False);
            Assert.That(reelRequests, Is.EqualTo(1));

            float startY = motor.Body.position.y;
            yield return new WaitForFixedUpdate();
            Assert.That(motor.Body.position.y, Is.GreaterThan(startY));
            Assert.That(reelRequests, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator TriggerContactCollectsFishWithoutStoppingDescent()
        {
            FishingRunController controller = CreateConfiguredController(out FishingHookMotor motor, out FishingHookCollector collector);
            controller.TryCast();

            GameObject fishObject = new GameObject("Collision Fish");
            fishObject.transform.SetParent(testRoot.transform);
            fishObject.transform.position = motor.Body.position;
            CircleCollider2D fishCollider = fishObject.AddComponent<CircleCollider2D>();
            fishCollider.radius = 0.75f;
            fishCollider.isTrigger = true;
            FishingCollectible fish = fishObject.AddComponent<FishingCollectible>();
            fish.Configure(FishingCollectibleKind.Fish, "Collision Fish", 0.5f);

            Physics2D.SyncTransforms();
            Assert.That(collector.ResolveContact(fishCollider), Is.True);

            Assert.That(controller.CatchCount, Is.EqualTo(1));
            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Descending));
            Assert.That(motor.IsDescending, Is.True);
            yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator HardObstacleStopsDescentAndRequestsReelOnce()
        {
            FishingRunController controller = CreateConfiguredController(out FishingHookMotor motor, out FishingHookCollector collector);
            controller.TryCast();
            motor.Body.position = new Vector2(0f, -3f);

            GameObject obstacleObject = new GameObject("Rock");
            obstacleObject.transform.SetParent(testRoot.transform);
            BoxCollider2D obstacleCollider = obstacleObject.AddComponent<BoxCollider2D>();
            FishingHardObstacle obstacle = obstacleObject.AddComponent<FishingHardObstacle>();
            obstacle.Configure("Rock");
            int reelRequests = 0;
            controller.ReelRequested += _ => reelRequests++;

            Assert.That(collector.ResolveContact(obstacleCollider), Is.True);
            Assert.That(collector.ResolveContact(obstacleCollider), Is.False);
            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Reeling));
            Assert.That(controller.ReelReason, Is.EqualTo(FishingReelReason.HardObstacle));
            Assert.That(controller.LineDamaged, Is.True);
            Assert.That(motor.IsDescending, Is.False);
            Assert.That(motor.IsReeling, Is.True);
            Assert.That(reelRequests, Is.EqualTo(1));
            Vector2 reelStartPosition = motor.Body.position;

            yield return new WaitForFixedUpdate();

            Assert.That(motor.Body.position.x, Is.EqualTo(reelStartPosition.x).Within(0.001f));
            Assert.That(motor.Body.position.y, Is.GreaterThan(reelStartPosition.y));
        }

        [UnityTest]
        public IEnumerator MaxDepthClampsAndRequestsReelWithoutLineDamage()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"maxLineDepth\":1.0,\"lineSpeed\":0.1}",
                config);
            FishingRunController controller = CreateConfiguredController(out FishingHookMotor motor, out _);
            float depthWhenReelRequested = -1f;
            controller.ReelRequested += _ => depthWhenReelRequested = controller.CurrentDepth;
            controller.TryCast();
            motor.Body.position = new Vector2(0f, 1.8f);

            yield return null;

            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Reeling));
            Assert.That(controller.ReelReason, Is.EqualTo(FishingReelReason.MaxDepth));
            Assert.That(depthWhenReelRequested, Is.EqualTo(1f).Within(0.001f));
            Assert.That(controller.LineDamaged, Is.False);
            Assert.That(motor.IsDescending, Is.False);
            Assert.That(motor.IsReeling, Is.True);
        }

        private FishingRunController CreateConfiguredController(
            out FishingHookMotor motor,
            out FishingHookCollector collector)
        {
            GameObject surface = new GameObject("Surface Anchor");
            surface.transform.SetParent(testRoot.transform);
            surface.transform.position = new Vector3(0f, 3f, 0f);

            GameObject hook = new GameObject("Hook");
            hook.transform.SetParent(testRoot.transform);
            CircleCollider2D hookCollider = hook.AddComponent<CircleCollider2D>();
            hookCollider.isTrigger = true;
            motor = hook.AddComponent<FishingHookMotor>();

            GameObject catchAnchor = new GameObject("Catch Anchor");
            catchAnchor.transform.SetParent(hook.transform, false);

            FishingRunController controller = testRoot.AddComponent<FishingRunController>();
            controller.Configure(config, motor, surface.transform, catchAnchor.transform);
            collector = hook.AddComponent<FishingHookCollector>();
            collector.Configure(controller);
            return controller;
        }

        private FishingCollectible CreateCollectible(string itemName, FishingCollectibleKind kind)
        {
            GameObject collectibleObject = new GameObject(itemName);
            collectibleObject.transform.SetParent(testRoot.transform);
            FishingCollectible collectible = collectibleObject.AddComponent<FishingCollectible>();
            collectible.Configure(kind, itemName, 0.5f);
            return collectible;
        }
    }
}
