using System.Collections;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingPhase3PlayModeTests
    {
        private GameObject testRoot;
        private FishingRunConfig config;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            testRoot = new GameObject("Phase 3 Test Root");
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
        public IEnumerator HardObstacleReelPreservesCatchFlipsVisualLocksSteeringAndUsesExactSpeed()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"lineSpeed\":4.0,\"reelSpeedMultiplier\":2.5,\"horizontalSpeed\":4.0}",
                config);
            FishingRunController controller = CreateConfiguredController(
                out FishingHookMotor motor,
                out Transform hookVisual,
                out Transform catchAnchor);
            Assert.That(controller.TryCast(), Is.True);
            motor.Body.position = new Vector2(1.25f, -17f);

            FishingCollectible fish = CreateCollectible("Fish", FishingCollectibleKind.Fish);
            FishingCollectible trash = CreateCollectible("Plastic", FishingCollectibleKind.SoftHazard);
            Assert.That(controller.TryCollect(fish), Is.True);
            Assert.That(controller.TryCollect(trash), Is.True);
            Vector3 fishLocalPosition = fish.transform.localPosition;
            Quaternion fishLocalRotation = fish.transform.localRotation;
            Vector3 trashLocalPosition = trash.transform.localPosition;
            Quaternion trashLocalRotation = trash.transform.localRotation;

            GameObject obstacleObject = new GameObject("Rock");
            obstacleObject.transform.SetParent(testRoot.transform);
            FishingHardObstacle obstacle = obstacleObject.AddComponent<FishingHardObstacle>();
            int reelRequests = 0;
            controller.ReelRequested += _ => reelRequests++;

            Assert.That(controller.SetSteering(1f), Is.True);
            Assert.That(controller.HitHardObstacle(obstacle), Is.True);
            Assert.That(controller.HitHardObstacle(obstacle), Is.False);
            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Reeling));
            Assert.That(controller.ReelReason, Is.EqualTo(FishingReelReason.HardObstacle));
            Assert.That(controller.LineDamaged, Is.True);
            Assert.That(reelRequests, Is.EqualTo(1));
            Assert.That(motor.IsDescending, Is.False);
            Assert.That(motor.IsReeling, Is.True);
            Assert.That(motor.ReelSpeed, Is.EqualTo(config.LineSpeed * 2.5f).Within(0.0001f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(hookVisual.localEulerAngles.z, 180f)), Is.LessThan(0.01f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(motor.Body.rotation, 0f)), Is.LessThan(0.01f));
            Assert.That(controller.SetSteering(-1f), Is.False);
            Assert.That(motor.Steering, Is.Zero);

            Assert.That(controller.CatchCount, Is.EqualTo(1));
            Assert.That(controller.SoftHazardCount, Is.EqualTo(1));
            Assert.That(controller.CaughtItems.Count, Is.EqualTo(2));
            Assert.That(fish.IsCaught, Is.True);
            Assert.That(trash.IsCaught, Is.True);
            Assert.That(fish.IsReelPresentationActive, Is.True);
            Assert.That(trash.IsReelPresentationActive, Is.True);
            Assert.That(fish.transform.parent, Is.EqualTo(catchAnchor));
            Assert.That(trash.transform.parent, Is.EqualTo(catchAnchor));
            Assert.That(fish.transform.localPosition, Is.EqualTo(fishLocalPosition));
            Assert.That(fish.transform.localRotation, Is.EqualTo(fishLocalRotation));
            Assert.That(trash.transform.localPosition, Is.EqualTo(trashLocalPosition));
            Assert.That(trash.transform.localRotation, Is.EqualTo(trashLocalRotation));
            Assert.That(controller.TryCollect(CreateCollectible("Late Fish", FishingCollectibleKind.Fish)), Is.False);

            Vector2 reelStart = motor.Body.position;
            yield return new WaitForFixedUpdate();

            Assert.That(fish.transform.localPosition, Is.Not.EqualTo(fishLocalPosition));
            Assert.That(trash.transform.localPosition, Is.Not.EqualTo(trashLocalPosition));

            yield return new WaitForSeconds(0.35f);

            float expectedDistance = config.LineSpeed * config.ReelSpeedMultiplier * Time.fixedDeltaTime;
            Assert.That(motor.Body.position.x, Is.EqualTo(reelStart.x).Within(0.001f));
            Assert.That(motor.Body.position.y, Is.GreaterThan(reelStart.y + expectedDistance));
            Assert.That(fish.transform.parent, Is.EqualTo(catchAnchor));
            Assert.That(trash.transform.parent, Is.EqualTo(catchAnchor));
            Assert.That(fish.transform.localPosition.y, Is.LessThan(0f));
            Assert.That(trash.transform.localPosition.y, Is.LessThan(0f));
        }

        [UnityTest]
        public IEnumerator MaxDepthStartsTheSameReelWithoutLineDamage()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"maxLineDepth\":5.0,\"lineSpeed\":2.0,\"reelSpeedMultiplier\":2.5}",
                config);
            FishingRunController controller = CreateConfiguredController(
                out FishingHookMotor motor,
                out Transform hookVisual,
                out _);
            int reelRequests = 0;
            float depthWhenReelRequested = -1f;
            controller.ReelRequested += _ =>
            {
                reelRequests++;
                depthWhenReelRequested = controller.CurrentDepth;
            };

            Assert.That(controller.TryCast(), Is.True);
            motor.Body.position = new Vector2(-0.75f, -3f);
            yield return null;

            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Reeling));
            Assert.That(controller.ReelReason, Is.EqualTo(FishingReelReason.MaxDepth));
            Assert.That(controller.LineDamaged, Is.False);
            Assert.That(reelRequests, Is.EqualTo(1));
            Assert.That(depthWhenReelRequested, Is.EqualTo(5f).Within(0.001f));
            Assert.That(motor.IsReeling, Is.True);
            Assert.That(motor.ReelSpeed, Is.EqualTo(5f).Within(0.001f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(hookVisual.localEulerAngles.z, 180f)), Is.LessThan(0.01f));
        }

        [UnityTest]
        public IEnumerator ReelClampsToConfiguredSurfaceAndTransitionsExactlyOnce()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"lineSpeed\":4.0,\"reelSpeedMultiplier\":2.5}",
                config);
            FishingRunController controller = CreateConfiguredController(
                out FishingHookMotor motor,
                out Transform hookVisual,
                out _);
            controller.TryCast();
            motor.Body.position = new Vector2(0.4f, 2.95f);

            int surfaceLaunchTransitions = 0;
            controller.PhaseChanged += phase =>
            {
                if (phase == FishingPhase.SurfaceLaunch)
                {
                    surfaceLaunchTransitions++;
                }
            };
            GameObject obstacleObject = new GameObject("Reef");
            obstacleObject.transform.SetParent(testRoot.transform);
            FishingHardObstacle obstacle = obstacleObject.AddComponent<FishingHardObstacle>();
            Assert.That(controller.HitHardObstacle(obstacle), Is.True);

            yield return new WaitForFixedUpdate();
            yield return null;

            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.SurfaceLaunch));
            Assert.That(motor.Body.position.y, Is.EqualTo(3f).Within(0.0001f));
            Assert.That(controller.CurrentDepth, Is.Zero.Within(0.0001f));
            Assert.That(motor.IsDescending, Is.False);
            Assert.That(motor.IsReeling, Is.False);
            Assert.That(surfaceLaunchTransitions, Is.EqualTo(1));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(hookVisual.localEulerAngles.z, 180f)), Is.LessThan(0.01f));

            yield return new WaitForFixedUpdate();
            yield return null;

            Assert.That(motor.Body.position.y, Is.EqualTo(3f).Within(0.0001f));
            Assert.That(surfaceLaunchTransitions, Is.EqualTo(1));
            Assert.That(controller.SetSteering(1f), Is.False);
        }

[UnityTest]
        public IEnumerator CameraTracksUpwardWithBoundedShakeThatStopsAtSurface()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"lineSpeed\":0.1,\"reelSpeedMultiplier\":2.5}",
                config);
            FishingRunController controller = CreateConfiguredController(
                out FishingHookMotor motor,
                out _,
                out _);

            GameObject cameraObject = new GameObject("Reel Camera");
            cameraObject.transform.SetParent(testRoot.transform);
            cameraObject.transform.position = new Vector3(4f, 10f, -10f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            FishingCameraFollow cameraFollow = cameraObject.AddComponent<FishingCameraFollow>();
            JsonUtility.FromJsonOverwrite(
                "{\"verticalLookAhead\":1.5,\"smoothTime\":0.01,\"tensionShakeMagnitude\":0.06,\"tensionShakeFrequency\":22.0}",
                cameraFollow);
            cameraFollow.Configure(motor.transform, controller);

            controller.TryCast();
            motor.Body.position = new Vector2(0f, -10f);

            // Match normal gameplay: the camera has followed the descending hook before reel-in begins.
            for (int frame = 0; frame < 8; frame++)
            {
                yield return new WaitForEndOfFrame();
            }

            Assert.That(camera.WorldToViewportPoint(controller.HookPosition).y,
                Is.EqualTo(0.65f).Within(0.02f),
                "The grapple should sit above center with more water visible below it.");

            GameObject obstacleObject = new GameObject("Mine");
            obstacleObject.transform.SetParent(testRoot.transform);
            FishingHardObstacle obstacle = obstacleObject.AddComponent<FishingHardObstacle>();
            controller.HitHardObstacle(obstacle);

            yield return new WaitForEndOfFrame();

            Assert.That(cameraFollow.IsTensionShakeActive, Is.True);
            Assert.That(cameraFollow.CurrentShakeOffset.magnitude, Is.LessThanOrEqualTo(cameraFollow.TensionShakeMagnitude));
            Assert.That(cameraObject.transform.position.y, Is.LessThan(10f));
            Assert.That(cameraObject.transform.position.z, Is.EqualTo(-10f).Within(0.0001f));
            float deepCameraY = cameraObject.transform.position.y;

            motor.Body.position = new Vector2(0f, -5f);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();

            Assert.That(cameraObject.transform.position.y, Is.GreaterThan(deepCameraY));
            Assert.That(cameraObject.transform.position.y, Is.LessThanOrEqualTo(10f + cameraFollow.TensionShakeMagnitude));

            motor.Body.position = new Vector2(0f, 3f);
            yield return null;
            yield return new WaitForEndOfFrame();

            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.SurfaceLaunch));
            Assert.That(cameraFollow.IsTensionShakeActive, Is.False);
            Assert.That(cameraFollow.CurrentShakeOffset, Is.EqualTo(Vector2.zero));
            Assert.That(cameraObject.transform.position.x, Is.EqualTo(4f).Within(0.0001f));
            Assert.That(cameraObject.transform.position.z, Is.EqualTo(-10f).Within(0.0001f));
        }

        [UnityTest]
        public IEnumerator FastReelKeepsRenderedGrappleCenteredAtLateralEdgeAndNearSurface()
        {
            JsonUtility.FromJsonOverwrite("{\"lineSpeed\":3.0,\"reelSpeedMultiplier\":10.0}", config);
            FishingRunController controller = CreateConfiguredController(out FishingHookMotor motor, out _, out _);
            GameObject cameraObject = new GameObject("Fast Reel Camera");
            cameraObject.transform.SetParent(testRoot.transform);
            cameraObject.transform.position = new Vector3(0f, -2f, -10f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            FishingCameraFollow follow = cameraObject.AddComponent<FishingCameraFollow>();
            follow.Configure(motor.transform, controller);
            Assert.That(controller.TryCast(), Is.True);
            motor.Body.position = new Vector2(config.HorizontalLimit, -40f);
            yield return new WaitForFixedUpdate();
            GameObject obstacleObject = new GameObject("Reel Trigger");
            obstacleObject.transform.SetParent(testRoot.transform);
            Assert.That(controller.HitHardObstacle(obstacleObject.AddComponent<FishingHardObstacle>()), Is.True);

            for (int frame = 0; frame < 10; frame++)
            {
                yield return new WaitForFixedUpdate();
                yield return new WaitForEndOfFrame();
                Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Reeling));
                Vector3 viewport = camera.WorldToViewportPoint(motor.transform.position);
                Assert.That(viewport.x, Is.EqualTo(0.5f).Within(0.01f));
                Assert.That(viewport.y, Is.EqualTo(0.5f).Within(0.01f));
            }

            // Above the initial camera Y: the old surface clamp would prevent centering.
            motor.Body.position = new Vector2(-config.HorizontalLimit, controller.SurfaceY - 2f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForEndOfFrame();
            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Reeling));
            Vector3 nearSurface = camera.WorldToViewportPoint(motor.transform.position);
            Assert.That(nearSurface.x, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(nearSurface.y, Is.EqualTo(0.5f).Within(0.01f));
        }

        private FishingRunController CreateConfiguredController(
            out FishingHookMotor motor,
            out Transform hookVisual,
            out Transform catchAnchor)
        {
            GameObject surface = new GameObject("Surface Anchor");
            surface.transform.SetParent(testRoot.transform);
            surface.transform.position = new Vector3(0f, 3f, 0f);

            GameObject hook = new GameObject("Hook");
            hook.transform.SetParent(testRoot.transform);
            GameObject visual = new GameObject("Hook Visual");
            visual.transform.SetParent(hook.transform, false);
            hookVisual = visual.transform;
            motor = hook.AddComponent<FishingHookMotor>();

            GameObject attachment = new GameObject("Catch Anchor");
            attachment.transform.SetParent(hook.transform, false);
            catchAnchor = attachment.transform;

            FishingRunController controller = testRoot.AddComponent<FishingRunController>();
            controller.Configure(config, motor, surface.transform, catchAnchor);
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
