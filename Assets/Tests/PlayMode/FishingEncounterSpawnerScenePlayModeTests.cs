using System.Collections;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingEncounterSpawnerScenePlayModeTests
    {
        [UnityTest]
        public IEnumerator SampleSceneUsesThreeProngGrappleVisual()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
            while (!load.isDone)
            {
                yield return null;
            }

            GameObject grapple = GameObject.Find("Grapple");
            Assert.That(grapple, Is.Not.Null);
            Transform visual = grapple.transform.Find("Hook Visual");
            Assert.That(visual, Is.Not.Null);
            Assert.That(visual.Find("Left Grapple Jaw"), Is.Not.Null);
            Assert.That(visual.Find("Right Grapple Jaw"), Is.Not.Null);
            Assert.That(visual.GetComponentsInChildren<LineRenderer>(true), Has.Length.EqualTo(3));
            Assert.That(grapple.GetComponent<CircleCollider2D>(), Is.Not.Null);
            Assert.That(grapple.GetComponent<FishingHookMotor>(), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator SampleScenePrewarmsAndStreamsToMaximumDepthWithoutGrowingPools()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
            while (!load.isDone)
            {
                yield return null;
            }

            yield return null;

            GameObject prototype = GameObject.Find("Fishing Prototype");
            GameObject encounterRoot = GameObject.Find("Phase 2 Encounters");
            Assert.That(prototype, Is.Not.Null);
            Assert.That(encounterRoot, Is.Not.Null);

            FishingRunController controller = prototype.GetComponent<FishingRunController>();
            FishingHookMotor motor = prototype.GetComponentInChildren<FishingHookMotor>();
            FishingEncounterSpawner spawner = encounterRoot.GetComponent<FishingEncounterSpawner>();
            Assert.That(controller, Is.Not.Null);
            Assert.That(motor, Is.Not.Null);
            Assert.That(spawner, Is.Not.Null);

            const int DefaultPrewarmCount = 32 + 64 + 16;
            Assert.That(spawner.CreatedEncounterCount, Is.EqualTo(DefaultPrewarmCount));
            Assert.That(spawner.ActiveEncounterCount, Is.Zero);
            Assert.That(controller.TryCast(), Is.True);

            float surfaceY = controller.HookPosition.y + controller.CurrentDepth;
            motor.Body.position = new Vector2(
                motor.Body.position.x,
                surfaceY - controller.Config.MaxLineDepth + 1f);
            yield return null;

            Assert.That(spawner.IsGenerationComplete, Is.True);
            Assert.That(spawner.GeneratedThroughDepth,
                Is.InRange(controller.Config.MaxLineDepth - 2.25f, controller.Config.MaxLineDepth));
            Assert.That(spawner.ActiveEncounterCount, Is.GreaterThan(0));
            Assert.That(spawner.CreatedEncounterCount, Is.EqualTo(DefaultPrewarmCount),
                "Streaming the complete configured depth should not allocate beyond prewarm.");
            Assert.That(
                encounterRoot.GetComponentsInChildren<Collider2D>(false).Length,
                Is.EqualTo(spawner.ActiveEncounterCount));
        }
    }
}
