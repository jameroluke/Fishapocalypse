using System.Collections;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingPhase1PlayModeTests
    {
        private GameObject testRoot;
        private FishingRunConfig config;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            testRoot = new GameObject("Phase 1 Test Root");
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
        public IEnumerator PreDiveInitializesKinematicHookAndPrototypeValues()
        {
            FishingRunController controller = CreateConfiguredController(out FishingHookMotor motor);

            yield return null;

            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.PreDive));
            Assert.That(controller.CurrentDepth, Is.Zero.Within(0.001f));
            Assert.That(controller.CatchCount, Is.Zero);
            Assert.That(controller.Config.MaxLineDepth, Is.EqualTo(300f));
            Assert.That(controller.Config.LineSpeed, Is.EqualTo(1.5f));
            Assert.That(controller.Config.HorizontalSpeed, Is.EqualTo(6f));
            Assert.That(controller.Config.HookCapacity, Is.EqualTo(10));
            Assert.That(motor.Body.bodyType, Is.EqualTo(RigidbodyType2D.Kinematic));
            Assert.That(motor.Body.gravityScale, Is.Zero);
            Assert.That(motor.Body.linearVelocity, Is.EqualTo(Vector2.zero));
            Assert.That(motor.IsDescending, Is.False);
        }

        [UnityTest]
        public IEnumerator CastTransitionsOnceAndMovesDownAtConfiguredSpeed()
        {
            FishingRunController controller = CreateConfiguredController(out FishingHookMotor motor);
            float initialY = motor.Body.position.y;
            int phaseChangeCount = 0;
            controller.PhaseChanged += _ => phaseChangeCount++;

            Assert.That(controller.TryCast(), Is.True);
            Assert.That(controller.TryCast(), Is.False);
            Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Descending));
            Assert.That(motor.IsDescending, Is.True);
            Assert.That(motor.DescentSpeed, Is.EqualTo(config.LineSpeed));
            Assert.That(phaseChangeCount, Is.EqualTo(1));

            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.That(motor.Body.position.y, Is.LessThan(initialY));
            Assert.That(motor.Body.position.x, Is.Zero.Within(0.001f));
        }

        private FishingRunController CreateConfiguredController(out FishingHookMotor motor)
        {
            GameObject surface = new GameObject("Surface Anchor");
            surface.transform.SetParent(testRoot.transform);
            surface.transform.position = new Vector3(0f, 3f, 0f);

            GameObject hook = new GameObject("Hook");
            hook.transform.SetParent(testRoot.transform);
            motor = hook.AddComponent<FishingHookMotor>();

            FishingRunController controller = testRoot.AddComponent<FishingRunController>();
            controller.Configure(config, motor, surface.transform);
            return controller;
        }
    }
}
