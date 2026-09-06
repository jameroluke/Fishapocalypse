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
        public IEnumerator GameSceneUsesThreeProngGrappleVisual()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("GameScene", LoadSceneMode.Single);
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
        public IEnumerator GameScenePrewarmsAndStreamsToMaximumDepthWithoutGrowingPools()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("GameScene", LoadSceneMode.Single);
            while (!load.isDone)
            {
                yield return null;
            }

            yield return null;

            FishingRunController controller = Object.FindFirstObjectByType<FishingRunController>();
            FishingEncounterSpawner spawner = Object.FindFirstObjectByType<FishingEncounterSpawner>();
            Assert.That(controller, Is.Not.Null);
            Assert.That(spawner, Is.Not.Null);
            FishingHookMotor motor = controller.GetComponentInChildren<FishingHookMotor>();
            GameObject encounterRoot = spawner.gameObject;
            Assert.That(motor, Is.Not.Null);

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

        [UnityTest]
        public IEnumerator GameSceneCanvasContainsStyledShootoutHeightPanel()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("GameScene", LoadSceneMode.Single);
            while (!load.isDone)
            {
                yield return null;
            }

            yield return null;

            FishingPhase1Hud hud = Object.FindFirstObjectByType<FishingPhase1Hud>();
            Assert.That(hud, Is.Not.Null);
            Assert.That(hud.GetComponent<Canvas>(), Is.Not.Null);

            Transform panel = hud.transform.Find("Shootout Height Panel");
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.GetComponent<UnityEngine.UI.Image>(), Is.Not.Null);
            Assert.That(panel.GetComponent<CanvasGroup>().alpha, Is.Zero);

            Transform caption = panel.Find("Altitude Caption");
            Transform value = panel.Find("Height Value");
            Assert.That(caption, Is.Not.Null);
            Assert.That(value, Is.Not.Null);
            Assert.That(caption.GetComponent<UnityEngine.UI.Text>().text, Is.EqualTo("TARGET ALTITUDE"));
            Assert.That(value.GetComponent<UnityEngine.UI.Text>().text, Is.EqualTo("HEIGHT -- m"));
        }
    }
}
