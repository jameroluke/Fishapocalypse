using TMPro;
using System.Collections;
using System.Reflection;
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
        public IEnumerator GameSceneUsesAssignedTmpLabelsAndPhoneSizedHeader()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("GameScene", LoadSceneMode.Single);
            while (!load.isDone) yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();

            int labelCount = 0;
            int bindingCount = 0;
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                Assert.That(root.GetComponentsInChildren<UnityEngine.UI.Text>(true), Is.Empty,
                    $"Legacy UI text remains below {root.name}.");
                foreach (TextMeshProUGUI label in root.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    labelCount++;
                    Assert.That(label.font, Is.Not.Null, $"Missing TMP font on {label.name}.");
                }

                foreach (MonoBehaviour component in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component == null || component.GetType().Assembly != typeof(FishingPhase1Hud).Assembly)
                        continue;
                    foreach (FieldInfo field in component.GetType().GetFields(
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (!typeof(TextMeshProUGUI).IsAssignableFrom(field.FieldType) ||
                            (!field.IsPublic && !field.IsDefined(typeof(SerializeField), true)))
                            continue;
                        bindingCount++;
                        var label = field.GetValue(component) as TextMeshProUGUI;
                        Assert.That(label != null, Is.True,
                            $"Missing TMP binding: {component.name}/{component.GetType().Name}.{field.Name}.");
                    }
                }
            }
            Assert.That(labelCount, Is.GreaterThan(0));
            Assert.That(bindingCount, Is.GreaterThan(0));

            FishingPhase1Hud hud = Object.FindFirstObjectByType<FishingPhase1Hud>();
            Assert.That(hud, Is.Not.Null);
            Transform top = hud.transform.Find("Safe Area/Top Bar");
            Assert.That(top, Is.Not.Null);
            Assert.That(((RectTransform)top).rect.height, Is.GreaterThanOrEqualTo(224f));
            Transform shop = top.Find("Open Harbor Shop");
            Assert.That(shop, Is.Not.Null);
            Assert.That(((RectTransform)shop).rect.height, Is.GreaterThanOrEqualTo(88f));
        }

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

            Transform safeArea = hud.transform.Find("Safe Area");
            Assert.That(safeArea, Is.Not.Null);
            Assert.That(safeArea.GetComponent<FishingSafeArea>(), Is.Not.Null);
            Transform panel = safeArea.Find("Shootout Height Panel");
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.GetComponent<UnityEngine.UI.Image>(), Is.Not.Null);
            Assert.That(panel.GetComponent<CanvasGroup>().alpha, Is.Zero);

            Transform caption = panel.Find("Altitude Caption");
            Transform value = panel.Find("Height Value");
            Assert.That(caption, Is.Not.Null);
            Assert.That(value, Is.Not.Null);
            Assert.That(caption.GetComponent<TextMeshProUGUI>().text, Is.EqualTo("TARGET ALTITUDE"));
            Assert.That(value.GetComponent<TextMeshProUGUI>().text, Is.EqualTo("HEIGHT -- m"));
        }
    }
}
