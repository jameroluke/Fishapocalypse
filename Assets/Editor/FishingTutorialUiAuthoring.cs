using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing.Editor
{
    public static class FishingTutorialUiAuthoring
    {
        [MenuItem("Fishapocalypse/Apply First Time Tutorials")]
        public static void Apply()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before authoring tutorials.");
            var run = UnityEngine.Object.FindFirstObjectByType<FishingRunController>();
            var hud = UnityEngine.Object.FindFirstObjectByType<FishingHud>();
            if (run == null || hud == null) throw new InvalidOperationException("Open GameScene first.");
            Canvas canvas = hud.GetComponent<Canvas>();
            Undo.RegisterFullObjectHierarchyUndo(canvas.gameObject, "Author guided fishing tutorials");

            var hint = canvas.transform.Find("Safe Area/Cast Prompt/Instruction").GetComponent<TextMeshProUGUI>();
            hint.text = string.Empty;
            hint.gameObject.SetActive(false);
            Transform oldOverlay = canvas.transform.Find("First Time Tutorial");
            if (oldOverlay != null) Undo.DestroyObjectImmediate(oldOverlay.gameObject);

            RectTransform overlay = Rect("First Time Tutorial", canvas.transform);
            Stretch(overlay);
            Canvas overlayCanvas = overlay.gameObject.AddComponent<Canvas>();
            overlayCanvas.overrideSorting = true;
            overlayCanvas.sortingOrder = 100;
            overlay.gameObject.AddComponent<GraphicRaycaster>();
            CanvasGroup group = overlay.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = group.blocksRaycasts = false;
            Image shade = Rect("Black Backdrop", overlay).gameObject.AddComponent<Image>();
            Stretch(shade.rectTransform);
            shade.color = new Color(0f, 0f, 0f, 0.62f);
            shade.raycastTarget = true;

            FishingTutorialHighlight fish = Highlight("Fish Circle", overlay, false);
            FishingTutorialHighlight soft = Highlight("Soft Hazard Circle", overlay, true);
            var softStyle = new SerializedObject(soft);
            softStyle.FindProperty("warningColor").colorValue = new Color(1f, 0.75f, 0.25f);
            softStyle.ApplyModifiedPropertiesWithoutUndo();
            FishingTutorialHighlight hard = Highlight("Hard Obstacle Circle", overlay, true);

            RectTransform safe = Rect("Safe Area", overlay);
            Stretch(safe);
            safe.gameObject.AddComponent<FishingSafeArea>();
            RectTransform panel = Rect("Instructions", safe);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition = new Vector2(0f, 48f);
            panel.sizeDelta = new Vector2(640f, 300f);
            var title = Label("Title", panel, hint.font, 40f, 255f, new Vector2(620f, 62f));
            title.text = "CATCH FISH";
            var instruction = Label("Instruction", panel, hint.font, 29f, 158f, new Vector2(610f, 118f));
            instruction.text = "Drag left or right to catch fish.";
            instruction.color = new Color(0.91f, 0.97f, 1f);
            RectTransform buttonRect = Rect("Continue", panel);
            buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0f);
            buttonRect.anchoredPosition = new Vector2(0f, 47f);
            buttonRect.sizeDelta = new Vector2(310f, 80f);
            var buttonImage = buttonRect.gameObject.AddComponent<Image>();
            var castImage = canvas.transform.Find("Safe Area/Cast Prompt/Cast Button").GetComponent<Image>();
            buttonImage.sprite = castImage.sprite;
            buttonImage.type = Image.Type.Sliced;
            var button = buttonRect.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            button.colors = castImage.GetComponent<Button>().colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var buttonLabel = Label("Label", buttonRect, hint.font, 30f, 0f, Vector2.zero);
            Stretch(buttonLabel.rectTransform);
            buttonLabel.text = "GOT IT";

            var tutorial = hud.GetComponent<FishingFirstTimeTutorial>();
            if (tutorial == null) tutorial = Undo.AddComponent<FishingFirstTimeTutorial>(hud.gameObject);
            var steering = run.GetComponent<FishingSteeringInput>();
            var serialized = new SerializedObject(tutorial);
            serialized.FindProperty("runController").objectReferenceValue = run;
            serialized.FindProperty("shootoutController").objectReferenceValue = run.GetComponent<FishingAirborneShootoutController>();
            serialized.FindProperty("worldCamera").objectReferenceValue = steering.WorldCamera;
            serialized.FindProperty("inputActions").objectReferenceValue = steering.InputActions;
            serialized.FindProperty("fishHighlight").objectReferenceValue = fish;
            serialized.FindProperty("obstacleHighlight").objectReferenceValue = soft;
            serialized.FindProperty("hardObstacleHighlight").objectReferenceValue = hard;
            serialized.FindProperty("backdrop").objectReferenceValue = group;
            serialized.FindProperty("titleLabel").objectReferenceValue = title;
            serialized.FindProperty("instructionLabel").objectReferenceValue = instruction;
            serialized.FindProperty("continueButton").objectReferenceValue = button;
            serialized.FindProperty("castButton").objectReferenceValue = canvas.transform.Find("Safe Area/Cast Prompt/Cast Button");
            serialized.FindProperty("progressKey").stringValue = "Fishapocalypse.Tutorial.v3";
            serialized.FindProperty("usableViewport").rectValue = new Rect(0.1f, 0.3f, 0.8f, 0.48f);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            EditorSceneManager.SaveScene(canvas.gameObject.scene);
            Debug.Log("Paused fishing and shootout tutorials authored with a translucent backdrop, target circles and short instructions.");
        }

        private static TextMeshProUGUI Label(string name, Transform parent, TMP_FontAsset font, float size, float y, Vector2 dimensions)
        {
            RectTransform rect = Rect(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = dimensions;
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            return text;
        }

        private static FishingTutorialHighlight Highlight(string name, Transform parent, bool warning)
        {
            RectTransform rect = Rect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.one * 120f;
            var highlight = rect.gameObject.AddComponent<FishingTutorialHighlight>();
            highlight.raycastTarget = false;
            highlight.SetWarning(warning);
            highlight.enabled = false;
            return highlight;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            Undo.RegisterCreatedObjectUndo(rect.gameObject, "Create tutorial UI");
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
