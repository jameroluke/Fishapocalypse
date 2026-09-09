using TMPro;
using System.Collections;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingPhase4PlayModeTests
    {
        private GameObject testRoot;
        private FishingRunConfig config;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            testRoot = new GameObject("Phase 4 Test Root");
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

        [TestCase(-5f, 1f)]
        [TestCase(0f, 1f)]
        [TestCase(10f, 0.5f)]
        [TestCase(20f, 0f)]
        [TestCase(25f, 0f)]
        public void LaunchVelocityScaleUsesTotalWeightAndClampsToValidRange(
            float totalWeight,
            float expectedScale)
        {
            JsonUtility.FromJsonOverwrite("{\"maxLineWeight\":20.0}", config);

            Assert.That(config.GetLaunchVelocityScale(totalWeight), Is.EqualTo(expectedScale).Within(0.0001f));
        }

        [Test]
        public void MaximumWeightStillReceivesConfiguredMinimumAirborneApex()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"maxLineWeight\":20.0,\"baseLaunchVelocity\":{\"x\":0.0,\"y\":10.0}," +
                "\"airborneGravityScale\":0.75,\"minimumAirborneApexHeight\":20.0}",
                config);

            Vector2 velocity = config.GetLaunchVelocity(20f, 3f);
            float gravity = Mathf.Abs(Physics2D.gravity.y) * config.AirborneGravityScale;
            float resultingApex = velocity.y * velocity.y / (2f * gravity);

            Assert.That(config.GetLaunchVelocityScale(20f), Is.Zero);
            Assert.That(velocity.x, Is.EqualTo(3f).Within(0.0001f));
            Assert.That(resultingApex, Is.GreaterThanOrEqualTo(19.999f));
        }

        [UnityTest]
        public IEnumerator SurfaceLaunchConvertsEveryCaughtItemAndHandsOffExactlyOnce()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"lineSpeed\":4.0,\"reelSpeedMultiplier\":2.5," +
                "\"maxLineWeight\":20.0,\"baseLaunchVelocity\":{\"x\":0.0,\"y\":10.0}," +
                "\"launchHorizontalSpread\":4.0,\"airborneGravityScale\":0.75," +
                "\"launchAngularSpeed\":90.0,\"minimumAirborneApexHeight\":0.0}",
                config);

            FishingRunController runController = CreateConfiguredController(
                out FishingHookMotor motor,
                out Transform catchAnchor);

            GameObject airborneRootObject = new GameObject("Airborne Root");
            airborneRootObject.transform.SetParent(testRoot.transform);
            FishingAirborneShootoutController shootoutController =
                testRoot.AddComponent<FishingAirborneShootoutController>();
            shootoutController.Configure(runController, airborneRootObject.transform);

            FishingCollectible fish = CreateCollectible("Fish", FishingCollectibleKind.Fish, 2f);
            FishingCollectible trash = CreateCollectible("Trash", FishingCollectibleKind.SoftHazard, 8f);

            Assert.That(runController.TryCast(), Is.True);
            Assert.That(runController.TryCollect(fish), Is.True);
            Assert.That(runController.TryCollect(trash), Is.True);
            Assert.That(fish.transform.parent, Is.EqualTo(catchAnchor));
            Assert.That(trash.transform.parent, Is.EqualTo(catchAnchor));

            int shootoutStarts = 0;
            int surfaceNotifications = 0;
            int airborneNotifications = 0;
            bool surfaceNotificationMatchedState = false;
            shootoutController.ShootoutStarted += () => shootoutStarts++;
            runController.PhaseChanged += phase =>
            {
                if (phase == FishingPhase.SurfaceLaunch)
                {
                    surfaceNotifications++;
                    surfaceNotificationMatchedState = runController.Phase == phase;
                }
                else if (phase == FishingPhase.AirborneShootout)
                {
                    airborneNotifications++;
                }
            };

            GameObject obstacleObject = new GameObject("Rock");
            obstacleObject.transform.SetParent(testRoot.transform);
            FishingHardObstacle obstacle = obstacleObject.AddComponent<FishingHardObstacle>();
            Assert.That(runController.HitHardObstacle(obstacle), Is.True);
            motor.Body.position = new Vector2(1.5f, 0f);

            yield return null;

            Assert.That(runController.Phase, Is.EqualTo(FishingPhase.AirborneShootout));
            Assert.That(shootoutController.IsActive, Is.True);
            Assert.That(shootoutController.AirborneItems, Has.Count.EqualTo(2));
            Assert.That(shootoutController.TotalLaunchWeight, Is.EqualTo(10f).Within(0.0001f));
            Assert.That(shootoutController.LastLaunchVelocityScale, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(shootoutStarts, Is.EqualTo(1));
            Assert.That(surfaceNotifications, Is.EqualTo(1));
            Assert.That(airborneNotifications, Is.EqualTo(1));
            Assert.That(surfaceNotificationMatchedState, Is.True);

            Vector2 lightItemVelocity = config.GetLaunchVelocity(fish.Weight, -4f);
            Vector2 heavyItemVelocity = config.GetLaunchVelocity(trash.Weight, 4f);
            Assert.That(lightItemVelocity.y, Is.GreaterThan(heavyItemVelocity.y));
            AssertLaunched(
                fish,
                airborneRootObject.transform,
                2f,
                lightItemVelocity,
                -90f);
            AssertLaunched(
                trash,
                airborneRootObject.transform,
                8f,
                heavyItemVelocity,
                90f);

            Assert.That(shootoutController.BeginAirborneShootout(), Is.False);
            yield return null;
            Assert.That(shootoutStarts, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator PreparingNextRunResetsAirborneStateAndItems()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"maxLineWeight\":20.0,\"baseLaunchVelocity\":{\"x\":0.0,\"y\":8.0}}",
                config);
            FishingRunController runController = CreateConfiguredController(
                out FishingHookMotor motor,
                out _);
            FishingAirborneShootoutController shootoutController =
                testRoot.AddComponent<FishingAirborneShootoutController>();
            shootoutController.Configure(runController);

            FishingCollectible fish = CreateCollectible("Reusable Fish", FishingCollectibleKind.Fish, 2f);
            Transform originalParent = fish.transform.parent;
            Vector3 originalPosition = fish.transform.position;

            runController.TryCast();
            runController.TryCollect(fish);
            GameObject obstacleObject = new GameObject("Mine");
            obstacleObject.transform.SetParent(testRoot.transform);
            FishingHardObstacle obstacle = obstacleObject.AddComponent<FishingHardObstacle>();
            runController.HitHardObstacle(obstacle);
            motor.Body.position = Vector2.zero;
            yield return null;

            Assert.That(fish.IsAirborne, Is.True);
            Assert.That(shootoutController.IsActive, Is.True);

            runController.PrepareRun();

            Assert.That(runController.Phase, Is.EqualTo(FishingPhase.PreDive));
            Assert.That(shootoutController.IsActive, Is.False);
            Assert.That(shootoutController.AirborneItems, Is.Empty);
            Assert.That(shootoutController.TotalLaunchWeight, Is.Zero);
            Assert.That(shootoutController.LastLaunchVelocityScale, Is.Zero);
            Assert.That(fish.IsCaught, Is.False);
            Assert.That(fish.IsAirborne, Is.False);
            Assert.That(fish.transform.parent, Is.EqualTo(originalParent));
            Assert.That(fish.transform.position, Is.EqualTo(originalPosition));
        }

        [UnityTest]
        public IEnumerator CameraRetargetsWheneverAnotherFishBecomesClosestToSurface()
        {
            FishingRunController runController = CreateConfiguredController(
                out FishingHookMotor motor,
                out _);
            GameObject cameraObject = new GameObject("Shootout Camera");
            cameraObject.transform.SetParent(testRoot.transform);
            cameraObject.transform.position = new Vector3(4f, 6f, -10f);
            FishingCameraFollow cameraFollow = cameraObject.AddComponent<FishingCameraFollow>();
            JsonUtility.FromJsonOverwrite(
                "{\"smoothTime\":0.01,\"tensionShakeMagnitude\":0.0}",
                cameraFollow);
            cameraFollow.Configure(motor.transform, runController);
            FishingAirborneShootoutController shootoutController =
                testRoot.AddComponent<FishingAirborneShootoutController>();
            shootoutController.Configure(runController, follow: cameraFollow);
            TextMeshProUGUI heightLabel = new GameObject("Shootout Height Label", typeof(RectTransform), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>();
            heightLabel.transform.SetParent(testRoot.transform);
            FishingPhase1Hud phaseHud = new GameObject("Shared Fishing HUD")
                .AddComponent<FishingPhase1Hud>();
            phaseHud.Configure(
                runController,
                null,
                null,
                null,
                null,
                null,
                shootout: shootoutController,
                shootoutHeight: heightLabel);
            int targetChangeCount = 0;
            shootoutController.TargetChanged += _ => targetChangeCount++;

            FishingCollectible fartherFish = CreateCollectible("Farther Fish", FishingCollectibleKind.Fish, 1f);
            FishingCollectible closestFish = CreateCollectible("Closest Fish", FishingCollectibleKind.Fish, 1f);
            runController.TryCast();
            runController.TryCollect(fartherFish);
            runController.TryCollect(closestFish);
            fartherFish.transform.position = new Vector3(0f, 4f, 0f);
            closestFish.transform.position = new Vector3(0f, 1f, 0f);

            BeginSurfaceLaunch(runController, motor);
            yield return null;

            Assert.That(shootoutController.CurrentTarget, Is.SameAs(closestFish));
            Assert.That(cameraFollow.ShootoutTarget, Is.SameAs(closestFish.transform));
            float shootoutStartX = cameraObject.transform.position.x;
            Assert.That(shootoutController.CurrentTargetHeightMeters,
                Is.EqualTo(closestFish.AirborneBody.position.y - runController.SurfaceY).Within(0.001f));
            Assert.That(heightLabel.enabled, Is.True);
            Assert.That(heightLabel.text,
                Is.EqualTo($"HEIGHT {shootoutController.CurrentTargetHeightMeters:0.0} m"));
            Assert.That(shootoutController.RemainingFishCount, Is.EqualTo(2));
            Assert.That(targetChangeCount, Is.EqualTo(1));
            fartherFish.AirborneBody.gravityScale = 0f;
            fartherFish.AirborneBody.linearVelocity = Vector2.zero;
            closestFish.AirborneBody.gravityScale = 0f;
            closestFish.AirborneBody.linearVelocity = Vector2.zero;
            closestFish.AirborneBody.position = new Vector2(0f, 1f);

            yield return new WaitForEndOfFrame();

            Assert.That(cameraObject.transform.position.y, Is.LessThan(6f));
            Assert.That(cameraObject.transform.position.x,
                Is.EqualTo(shootoutStartX).Within(0.0001f),
                "Shootout preserves the horizontal framing established while centering the reeling grapple.");
            Assert.That(cameraObject.transform.position.z, Is.EqualTo(-10f).Within(0.0001f));
            Assert.That(targetChangeCount, Is.EqualTo(1));

            fartherFish.AirborneBody.position = new Vector2(0f, 0.25f);
            closestFish.AirborneBody.position = new Vector2(0f, 5f);
            yield return null;

            Assert.That(shootoutController.CurrentTarget, Is.SameAs(fartherFish),
                "Focus should transfer when another fish becomes closer to the surface.");
            Assert.That(cameraFollow.ShootoutTarget, Is.SameAs(fartherFish.transform));
            Assert.That(shootoutController.CurrentTargetHeightMeters, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(targetChangeCount, Is.EqualTo(2));

            fartherFish.AirborneBody.position = new Vector2(0f, 4f);
            closestFish.AirborneBody.position = new Vector2(0f, 0.5f);
            yield return null;

            Assert.That(shootoutController.CurrentTarget, Is.SameAs(closestFish));
            Assert.That(cameraFollow.ShootoutTarget, Is.SameAs(closestFish.transform));
            Assert.That(targetChangeCount, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator LowGravityFishStaysCenteredThroughoutAscentAndDescent()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"baseLaunchVelocity\":{\"x\":0.0,\"y\":35.0}," +
                "\"airborneGravityScale\":0.45,\"launchHorizontalSpread\":0.0," +
                "\"minimumAirborneApexHeight\":0.0}", config);
            FishingRunController runController = CreateConfiguredController(
                out FishingHookMotor motor, out _);
            GameObject cameraObject = new GameObject("Low Gravity Shootout Camera");
            cameraObject.transform.SetParent(testRoot.transform);
            cameraObject.transform.position = new Vector3(0f, -6f, -10f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            FishingCameraFollow cameraFollow = cameraObject.AddComponent<FishingCameraFollow>();
            JsonUtility.FromJsonOverwrite(
                "{\"shootoutTransitionDuration\":0.2,\"tensionShakeMagnitude\":0.0}", cameraFollow);
            cameraFollow.Configure(motor.transform, runController);
            FishingAirborneShootoutController shootoutController =
                testRoot.AddComponent<FishingAirborneShootoutController>();
            shootoutController.Configure(runController, follow: cameraFollow);
            FishingCollectible fish = CreateCollectible("Low Gravity Fish", FishingCollectibleKind.Fish, 0f);
            runController.TryCast();
            runController.TryCollect(fish);
            fish.transform.position = new Vector3(0f, 1f, 0f);
            BeginSurfaceLaunch(runController, motor);
            yield return null;

            Assert.That(cameraFollow.ShootoutTarget, Is.SameAs(fish.transform));
            Assert.That(fish.AirborneBody.gravityScale, Is.EqualTo(0.45f));
            Assert.That(fish.AirborneBody.interpolation, Is.EqualTo(RigidbodyInterpolation2D.Interpolate));
            float flightDuration = config.GetLaunchVelocity(fish.Weight, 0f).y /
                (Mathf.Abs(Physics2D.gravity.y) * config.AirborneGravityScale) + 1f;
            float startTime = Time.time;
            bool observedAscent = false;
            bool observedDescent = false;
            while (Time.time - startTime < flightDuration)
            {
                yield return new WaitForEndOfFrame();
                if (Time.time - startTime >= 0.25f)
                {
                    Assert.That(camera.WorldToViewportPoint(fish.transform.position).y,
                        Is.EqualTo(0.5f).Within(0.005f),
                        "The rendered fish must stay centered after the brief acquisition, including sustained fast flight.");
                    observedAscent |= fish.AirborneBody.linearVelocity.y > 1f;
                    observedDescent |= fish.AirborneBody.linearVelocity.y < -1f;
                }
                yield return null;
            }

            Assert.That(observedAscent, Is.True);
            Assert.That(observedDescent, Is.True);
        }

        [UnityTest]
        public IEnumerator SwitchingToMovingFishCentersWithinConfiguredTransition()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"baseLaunchVelocity\":{\"x\":0.0,\"y\":35.0}," +
                "\"airborneGravityScale\":0.45,\"launchHorizontalSpread\":0.0}", config);
            FishingRunController runController = CreateConfiguredController(
                out FishingHookMotor motor, out _);
            GameObject cameraObject = new GameObject("Retargeting Shootout Camera");
            cameraObject.transform.SetParent(testRoot.transform);
            cameraObject.transform.position = new Vector3(0f, -6f, -10f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            FishingCameraFollow cameraFollow = cameraObject.AddComponent<FishingCameraFollow>();
            JsonUtility.FromJsonOverwrite(
                "{\"shootoutTransitionDuration\":0.2,\"tensionShakeMagnitude\":0.0}", cameraFollow);
            cameraFollow.Configure(motor.transform, runController);
            FishingAirborneShootoutController shootoutController =
                testRoot.AddComponent<FishingAirborneShootoutController>();
            shootoutController.Configure(runController, follow: cameraFollow);
            FishingCollectible firstFish = CreateCollectible("First Moving Fish", FishingCollectibleKind.Fish, 0f);
            FishingCollectible nextFish = CreateCollectible("Next Moving Fish", FishingCollectibleKind.Fish, 0f);
            firstFish.ConfigureCombat(1, 0, 0);
            runController.TryCast();
            runController.TryCollect(firstFish);
            runController.TryCollect(nextFish);
            firstFish.transform.position = new Vector3(0f, 1f, 0f);
            nextFish.transform.position = new Vector3(0f, 9f, 0f);
            BeginSurfaceLaunch(runController, motor);
            yield return new WaitForSeconds(0.3f);
            yield return new WaitForEndOfFrame();

            Assert.That(cameraFollow.ShootoutTarget, Is.SameAs(firstFish.transform));
            Assert.That(shootoutController.TryShootCollectible(firstFish), Is.True);
            Assert.That(cameraFollow.ShootoutTarget, Is.SameAs(nextFish.transform));
            yield return new WaitForSeconds(0.25f);
            float endTime = Time.time + 0.5f;
            while (Time.time < endTime)
            {
                yield return new WaitForEndOfFrame();
                Assert.That(camera.WorldToViewportPoint(nextFish.transform.position).y,
                    Is.EqualTo(0.5f).Within(0.005f),
                    "Retargeting must settle on the moving fish without restarting its transition each frame.");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator InitiallySubmergedFishAreAcquiredOnlyAfterTheyRiseAboveSurface()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"baseLaunchVelocity\":{\"x\":0.0,\"y\":0.01}," +
                "\"airborneGravityScale\":0.0,\"minimumAirborneApexHeight\":0.0}",
                config);
            FishingRunController runController = CreateConfiguredController(
                out FishingHookMotor motor,
                out _);
            GameObject cameraObject = new GameObject("Shootout Camera");
            cameraObject.transform.SetParent(testRoot.transform);
            FishingCameraFollow cameraFollow = cameraObject.AddComponent<FishingCameraFollow>();
            cameraFollow.Configure(motor.transform, runController);
            FishingAirborneShootoutController shootoutController =
                testRoot.AddComponent<FishingAirborneShootoutController>();
            shootoutController.Configure(runController, follow: cameraFollow);

            FishingCollectible fartherFish = CreateCollectible("Farther Fish", FishingCollectibleKind.Fish, 1f);
            FishingCollectible closestFish = CreateCollectible("Closest Fish", FishingCollectibleKind.Fish, 1f);
            runController.TryCast();
            runController.TryCollect(fartherFish);
            runController.TryCollect(closestFish);
            fartherFish.transform.position = new Vector3(0f, -3f, 0f);
            closestFish.transform.position = new Vector3(0f, -2f, 0f);

            BeginSurfaceLaunch(runController, motor);
            yield return null;

            Assert.That(shootoutController.CurrentTarget, Is.Null);
            Assert.That(cameraFollow.ShootoutTarget, Is.Null);

            fartherFish.AirborneBody.linearVelocity = Vector2.zero;
            closestFish.AirborneBody.linearVelocity = Vector2.zero;
            fartherFish.AirborneBody.position = new Vector2(0f, 3f);
            closestFish.AirborneBody.position = new Vector2(0f, 1f);
            yield return null;

            Assert.That(shootoutController.CurrentTarget, Is.SameAs(closestFish));
            Assert.That(cameraFollow.ShootoutTarget, Is.SameAs(closestFish.transform));
        }

        [UnityTest]
        public IEnumerator EliminatingTargetRetriesUntilClosestRemainingFishIsAboveSurface()
        {
            FishingRunController runController = CreateConfiguredController(
                out FishingHookMotor motor,
                out _);
            GameObject cameraObject = new GameObject("Shootout Camera");
            cameraObject.transform.SetParent(testRoot.transform);
            FishingCameraFollow cameraFollow = cameraObject.AddComponent<FishingCameraFollow>();
            cameraFollow.Configure(motor.transform, runController);
            FishingAirborneShootoutController shootoutController =
                testRoot.AddComponent<FishingAirborneShootoutController>();
            shootoutController.Configure(runController, follow: cameraFollow);

            FishingCollectible firstFish = CreateCollectible("First Fish", FishingCollectibleKind.Fish, 1f);
            FishingCollectible fartherFish = CreateCollectible("Farther Fish", FishingCollectibleKind.Fish, 1f);
            FishingCollectible closestFish = CreateCollectible("Closest Fish", FishingCollectibleKind.Fish, 1f);
            firstFish.ConfigureCombat(1, 10, 0);
            runController.TryCast();
            runController.TryCollect(firstFish);
            runController.TryCollect(fartherFish);
            runController.TryCollect(closestFish);
            firstFish.transform.position = new Vector3(0f, 1f, 0f);
            fartherFish.transform.position = new Vector3(0f, 3f, 0f);
            closestFish.transform.position = new Vector3(0f, 4f, 0f);

            BeginSurfaceLaunch(runController, motor);
            yield return null;

            Assert.That(shootoutController.CurrentTarget, Is.SameAs(firstFish));
            fartherFish.AirborneBody.gravityScale = 0f;
            fartherFish.AirborneBody.linearVelocity = Vector2.zero;
            closestFish.AirborneBody.gravityScale = 0f;
            closestFish.AirborneBody.linearVelocity = Vector2.zero;
            fartherFish.AirborneBody.position = new Vector2(0f, -2f);
            closestFish.AirborneBody.position = new Vector2(0f, -1f);

            Assert.That(shootoutController.TryShootCollectible(firstFish), Is.True);
            Assert.That(shootoutController.CurrentTarget, Is.Null);
            Assert.That(cameraFollow.ShootoutTarget, Is.Null);

            fartherFish.AirborneBody.position = new Vector2(0f, 3f);
            closestFish.AirborneBody.position = new Vector2(0f, 1f);
            yield return null;

            Assert.That(shootoutController.CurrentTarget, Is.SameAs(closestFish));
            Assert.That(cameraFollow.ShootoutTarget, Is.SameAs(closestFish.transform));
        }

        [UnityTest]
        public IEnumerator EliminatingFishAwardsEachRewardTransfersTargetAndCompletesOnce()
        {
            FishingRunController runController = CreateConfiguredController(
                out FishingHookMotor motor,
                out _);
            FishingAirborneShootoutController shootoutController =
                testRoot.AddComponent<FishingAirborneShootoutController>();
            shootoutController.Configure(runController);

            FishingCollectible firstFish = CreateCollectible("First Fish", FishingCollectibleKind.Fish, 1f);
            firstFish.ConfigureCombat(1, 30, 0);
            FishingCollectible secondFish = CreateCollectible("Second Fish", FishingCollectibleKind.Fish, 1f);
            secondFish.ConfigureCombat(1, 20, 0);
            runController.TryCast();
            runController.TryCollect(firstFish);
            runController.TryCollect(secondFish);
            firstFish.transform.position = new Vector3(0f, 1f, 0f);
            secondFish.transform.position = new Vector3(0f, 3f, 0f);

            int completedCount = 0;
            int greatestObservedCash = 0;
            shootoutController.ShootoutCompleted += () => completedCount++;
            runController.RunCashChanged += cash => greatestObservedCash = Mathf.Max(greatestObservedCash, cash);

            BeginSurfaceLaunch(runController, motor);
            yield return null;

            Assert.That(shootoutController.CurrentTarget, Is.SameAs(firstFish));
            Assert.That(shootoutController.TryShootCollectible(firstFish), Is.True);
            Assert.That(runController.RunCash, Is.EqualTo(30));
            Assert.That(shootoutController.CurrentTarget, Is.SameAs(secondFish));
            Assert.That(shootoutController.RemainingFishCount, Is.EqualTo(1));

            Assert.That(shootoutController.TryShootCollectible(secondFish), Is.True);
            Assert.That(greatestObservedCash, Is.EqualTo(50));
            Assert.That(completedCount, Is.EqualTo(1));
            Assert.That(runController.Phase, Is.EqualTo(FishingPhase.PreDive));
            Assert.That(shootoutController.TryShootCollectible(secondFish), Is.False);
            yield return null;
            Assert.That(completedCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator FishCrossingBackThroughSurfaceEscapesWithoutReward()
        {
            FishingRunController runController = CreateConfiguredController(
                out FishingHookMotor motor,
                out _);
            FishingAirborneShootoutController shootoutController =
                testRoot.AddComponent<FishingAirborneShootoutController>();
            shootoutController.Configure(runController);

            FishingCollectible fish = CreateCollectible("Escaping Fish", FishingCollectibleKind.Fish, 1f);
            fish.ConfigureCombat(10, 100, 0);
            runController.TryCast();
            runController.TryCollect(fish);
            fish.transform.position = new Vector3(0f, 2f, 0f);

            int completedCount = 0;
            int greatestObservedCash = 0;
            shootoutController.ShootoutCompleted += () => completedCount++;
            runController.RunCashChanged += cash => greatestObservedCash = Mathf.Max(greatestObservedCash, cash);

            BeginSurfaceLaunch(runController, motor);
            yield return null;

            fish.AirborneBody.linearVelocity = Vector2.zero;
            fish.AirborneBody.position = new Vector2(0f, 1f);
            yield return null;
            fish.AirborneBody.position = new Vector2(0f, -1f);
            yield return null;

            Assert.That(greatestObservedCash, Is.Zero);
            Assert.That(completedCount, Is.EqualTo(1));
            Assert.That(runController.Phase, Is.EqualTo(FishingPhase.PreDive));
        }

        [UnityTest]
        public IEnumerator SevenRoundsTriggerReloadAndGateShotsUntilMagazineRefills()
        {
            FishingRunController runController = CreateConfiguredController(
                out FishingHookMotor motor,
                out _);
            FishingAirborneShootoutController shootoutController =
                testRoot.AddComponent<FishingAirborneShootoutController>();
            JsonUtility.FromJsonOverwrite("{\"reloadDuration\":0.05}", shootoutController);
            shootoutController.Configure(runController);

            FishingCollectible fish = CreateCollectible("Durable Fish", FishingCollectibleKind.Fish, 1f);
            fish.ConfigureCombat(100, 10, 0);
            runController.TryCast();
            runController.TryCollect(fish);
            fish.transform.position = new Vector3(0f, 2f, 0f);
            BeginSurfaceLaunch(runController, motor);
            yield return null;

            Assert.That(shootoutController.MagazineCapacity, Is.EqualTo(7));
            for (int shot = 0; shot < 7; shot++)
            {
                Assert.That(shootoutController.TryShootCollectible(fish), Is.True);
            }

            Assert.That(shootoutController.CurrentRounds, Is.Zero);
            Assert.That(shootoutController.IsReloading, Is.True);
            Assert.That(shootoutController.TryShootCollectible(fish), Is.False);

            yield return new WaitForSeconds(0.06f);
            yield return null;

            Assert.That(shootoutController.IsReloading, Is.False);
            Assert.That(shootoutController.CurrentRounds, Is.EqualTo(7));
            Assert.That(shootoutController.TryShootCollectible(fish), Is.True);
            Assert.That(shootoutController.CurrentRounds, Is.EqualTo(6));
        }

        [UnityTest]
        public IEnumerator SoftHazardOnlyHaulCompletesImmediatelyAndExactlyOnce()
        {
            FishingRunController runController = CreateConfiguredController(
                out FishingHookMotor motor,
                out _);
            FishingAirborneShootoutController shootoutController =
                testRoot.AddComponent<FishingAirborneShootoutController>();
            shootoutController.Configure(runController);
            FishingCollectible hazard = CreateCollectible("Paper", FishingCollectibleKind.SoftHazard, 0.2f);

            int startedCount = 0;
            int completedCount = 0;
            shootoutController.ShootoutStarted += () => startedCount++;
            shootoutController.ShootoutCompleted += () => completedCount++;
            runController.TryCast();
            runController.TryCollect(hazard);

            BeginSurfaceLaunch(runController, motor);
            yield return null;

            Assert.That(startedCount, Is.EqualTo(1));
            Assert.That(completedCount, Is.EqualTo(1));
            Assert.That(runController.Phase, Is.EqualTo(FishingPhase.PreDive));
            Assert.That(shootoutController.IsActive, Is.False);
            Assert.That(shootoutController.RemainingFishCount, Is.Zero);
            yield return null;
            Assert.That(completedCount, Is.EqualTo(1));
        }

        private FishingRunController CreateConfiguredController(
            out FishingHookMotor motor,
            out Transform catchAnchor)
        {
            GameObject surface = new GameObject("Surface Anchor");
            surface.transform.SetParent(testRoot.transform);
            surface.transform.position = Vector3.zero;

            GameObject hook = new GameObject("Hook");
            hook.transform.SetParent(testRoot.transform);
            motor = hook.AddComponent<FishingHookMotor>();

            GameObject attachment = new GameObject("Catch Anchor");
            attachment.transform.SetParent(hook.transform, false);
            catchAnchor = attachment.transform;

            FishingRunController controller = testRoot.AddComponent<FishingRunController>();
            controller.Configure(config, motor, surface.transform, catchAnchor);
            return controller;
        }

        private FishingCollectible CreateCollectible(
            string itemName,
            FishingCollectibleKind kind,
            float weight)
        {
            GameObject collectibleObject = new GameObject(itemName);
            collectibleObject.transform.SetParent(testRoot.transform);
            collectibleObject.AddComponent<CircleCollider2D>();
            FishingCollectible collectible = collectibleObject.AddComponent<FishingCollectible>();
            collectible.Configure(kind, itemName, weight);
            return collectible;
        }

        private void BeginSurfaceLaunch(FishingRunController controller, FishingHookMotor motor)
        {
            GameObject obstacleObject = new GameObject("Surface Launch Trigger");
            obstacleObject.transform.SetParent(testRoot.transform);
            FishingHardObstacle obstacle = obstacleObject.AddComponent<FishingHardObstacle>();
            Assert.That(controller.HitHardObstacle(obstacle), Is.True);
            motor.Body.position = new Vector2(motor.Body.position.x, controller.SurfaceY);
        }

        private static void AssertLaunched(
            FishingCollectible item,
            Transform expectedParent,
            float expectedMass,
            Vector2 expectedVelocity,
            float expectedAngularVelocity)
        {
            Assert.That(item.IsCaught, Is.True);
            Assert.That(item.IsAirborne, Is.True);
            Assert.That(item.IsReelPresentationActive, Is.False);
            Assert.That(item.transform.parent, Is.EqualTo(expectedParent));
            Assert.That(item.AirborneBody, Is.Not.Null);
            Assert.That(item.AirborneBody.bodyType, Is.EqualTo(RigidbodyType2D.Dynamic));
            Assert.That(item.AirborneBody.simulated, Is.True);
            Assert.That(item.AirborneBody.gravityScale, Is.EqualTo(0.75f).Within(0.0001f));
            Assert.That(item.AirborneBody.mass, Is.EqualTo(expectedMass).Within(0.0001f));
            Assert.That(item.AirborneBody.linearVelocity.x, Is.EqualTo(expectedVelocity.x).Within(0.0001f));
            Assert.That(item.AirborneBody.linearVelocity.y, Is.EqualTo(expectedVelocity.y).Within(0.0001f));
            Assert.That(item.AirborneBody.angularVelocity, Is.EqualTo(expectedAngularVelocity).Within(0.0001f));

            Collider2D collider = item.GetComponent<Collider2D>();
            Assert.That(collider, Is.Not.Null);
            Assert.That(collider.enabled, Is.True);
        }
    }
}
