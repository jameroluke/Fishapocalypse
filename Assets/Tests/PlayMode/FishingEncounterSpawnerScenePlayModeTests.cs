using TMPro;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingEncounterSpawnerScenePlayModeTests
    {
        [UnityTest]
        public IEnumerator GameSceneCastButtonStartsDescentAndUpdatesHud()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("GameScene", LoadSceneMode.Single);
            while (!load.isDone) yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();

            FishingRunController controller = Object.FindFirstObjectByType<FishingRunController>();
            FishingHookMotor motor = Object.FindFirstObjectByType<FishingHookMotor>();
            try
            {
                Assert.That(controller, Is.Not.Null);
                Assert.That(motor, Is.Not.Null);
                FishingFirstTimeTutorial tutorial = Object.FindFirstObjectByType<FishingFirstTimeTutorial>();
                if (tutorial != null) tutorial.enabled = false;
                FishingHud hud = Object.FindFirstObjectByType<FishingHud>();
                Assert.That(hud, Is.Not.Null, "The scene must retain its HUD script after a rename.");
                Transform safeArea = hud.transform.Find("Safe Area");
                Assert.That(safeArea, Is.Not.Null);
                Button button = safeArea.Find("Cast Prompt/Cast Button").GetComponent<Button>();
                CanvasGroup prompt = safeArea.Find("Cast Prompt").GetComponent<CanvasGroup>();
                CanvasGroup intro = safeArea.Find("Intro Banner").GetComponent<CanvasGroup>();
                TextMeshProUGUI status = safeArea.Find("Top Bar/Status").GetComponent<TextMeshProUGUI>();
                Assert.That(controller.Phase, Is.EqualTo(FishingPhase.PreDive));
                Assert.That(button.IsInteractable(), Is.True);
                Assert.That(prompt.alpha, Is.EqualTo(1f));
                Assert.That(intro.alpha, Is.EqualTo(1f));
                Assert.That(status.text, Does.Contain("READY"));

                EventSystem eventSystem = EventSystem.current;
                Assert.That(eventSystem, Is.Not.Null);
                RectTransform rect = (RectTransform)button.transform;
                Canvas canvas = button.GetComponentInParent<Canvas>();
                Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
                    ? null : canvas.worldCamera;
                var pointer = new PointerEventData(eventSystem)
                {
                    button = PointerEventData.InputButton.Left,
                    position = RectTransformUtility.WorldToScreenPoint(
                        eventCamera, rect.TransformPoint(rect.rect.center))
                };
                var hits = new List<RaycastResult>();
                eventSystem.RaycastAll(pointer, hits);
                Assert.That(hits, Is.Not.Empty, "The Cast button must receive UI raycasts.");
                Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.EqualTo(button),
                    $"The Cast button is covered by {hits[0].gameObject.name}.");

                float initialY = motor.Body.position.y;
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);

                Assert.That(controller.Phase, Is.EqualTo(FishingPhase.Descending),
                    "Clicking the scene button must invoke its runtime cast binding.");
                Assert.That(button.interactable, Is.False);
                Assert.That(prompt.alpha, Is.Zero);
                Assert.That(prompt.interactable, Is.False);
                Assert.That(prompt.blocksRaycasts, Is.False);
                Assert.That(intro.alpha, Is.Zero);
                Assert.That(status.text, Does.Contain("DESCENDING"));

                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(motor.Body.position.y, Is.LessThan(initialY));
            }
            finally
            {
                // Stop the test run even on assertion failure, without reaching results or saving rewards.
                if (motor != null) motor.StopMovement();
                if (controller != null) controller.enabled = false;
            }
        }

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
                    if (component == null || component.GetType().Assembly != typeof(FishingHud).Assembly)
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

            FishingHud hud = Object.FindFirstObjectByType<FishingHud>();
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
            SpriteRenderer sprite = visual.GetComponent<SpriteRenderer>();
            Assert.That(sprite, Is.Not.Null);
            Assert.That(sprite.sprite, Is.Not.Null);
            Assert.That(sprite.sprite.name, Is.EqualTo("ThreeProngedGrapple"));
            Assert.That(sprite.enabled, Is.True);
            Assert.That(sprite.bounds.size.y, Is.InRange(0.8f, 1.2f));
            Assert.That(visual.GetComponentsInChildren<LineRenderer>(true), Is.Empty);
            Transform attachment = visual.Find("Line Attachment");
            Assert.That(attachment, Is.Not.Null);
            yield return new WaitForEndOfFrame();
            LineRenderer line = Object.FindFirstObjectByType<FishingLineView>().GetComponent<LineRenderer>();
            Assert.That(Vector3.Distance(line.GetPosition(1), attachment.position), Is.LessThan(0.001f));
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
            FishingFirstTimeTutorial tutorial = Object.FindFirstObjectByType<FishingFirstTimeTutorial>();
            if (tutorial != null) tutorial.enabled = false;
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

            FishingHud hud = Object.FindFirstObjectByType<FishingHud>();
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
