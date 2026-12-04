using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Fishapocalypse.Fishing.Editor
{
    public static class FishingMapSelectionAuthoring
    {
        private const string PrefabPath = "Assets/Prefabs/Fishing/Map Selection.prefab";

        // The prefab owns the artwork, card hierarchy, responsive layouts and button events.
        // Rebinding it must never overwrite an artist's layout or rebuild the Harbor Shop.
        [MenuItem("Fishapocalypse/Author Map Selection UI")]
        public static void Apply()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null ||
                scene.path != "Assets/Scenes/GameScene.unity")
                throw new InvalidOperationException("Open GameScene outside Play Mode and Prefab Mode.");

            var ui = scene.GetRootGameObjects().Single(go => go.name == "UI").transform;
            var canvas = Required<Canvas>(ui, "Canvas");
            var safe = Required<RectTransform>(canvas.transform, "Safe Area");
            var opener = Required<Button>(safe, "Cast Prompt/Cast Button");
            var shop = Required<RectTransform>(canvas.transform, "Harbor Shop Overlay");
            var results = Required<RectTransform>(safe, "Fish Bucks UI/Results Panel");
            var input = Required<InputSystemUIInputModule>(ui, "EventSystem");
            var hud = canvas.GetComponent<FishingHud>();
            var run = new SerializedObject(hud).FindProperty("runController").objectReferenceValue as FishingRunController;
            if (run == null || run.gameObject.scene != scene) throw new InvalidOperationException("Missing HUD run controller.");

            var selection = canvas.GetComponentInChildren<FishingMapSelection>(true);
            var setupGroup = safe.GetComponent<CanvasGroup>();
            bool changed = setupGroup == null || selection == null;
            if (setupGroup == null) setupGroup = Undo.AddComponent<CanvasGroup>(safe.gameObject);
            if (selection == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (prefab == null || canvas.transform.Find("Map Selection") != null)
                    throw new InvalidOperationException("Missing map prefab or conflicting scene instance.");
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
                Undo.RegisterCreatedObjectUndo(instance, "Place map selector");
                selection = instance.GetComponent<FishingMapSelection>();
                var screen = instance.transform.Find("Screen").gameObject;
                Undo.RecordObject(screen, "Start in setup");
                screen.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(screen);
                var cta = Required<TextMeshProUGUI>(opener.transform, "Label");
                var hint = Required<TextMeshProUGUI>(safe, "Cast Prompt/Instruction");
                var subtitle = Required<TextMeshProUGUI>(safe, "Intro Banner/Subtitle");
                Undo.RecordObjects(new Object[] { cta, hint, subtitle }, "Update pre-dive prompt");
                cta.text = "SELECT MAP";
                hint.text = "Choose your dive.";
                subtitle.text = "Equip your gear, then select a map.";
            }

            var data = new SerializedObject(selection);
            BindMissing(data, "runController", run);
            BindMissing(data, "setupGroup", setupGroup);
            BindMissing(data, "setupButton", opener);
            BindMissing(data, "shopOverlay", shop.gameObject);
            BindMissing(data, "resultsOverlay", results.gameObject);
            BindMissing(data, "tutorial", canvas.GetComponent<FishingFirstTimeTutorial>());
            BindMissing(data, "uiInput", input);
            changed |= data.ApplyModifiedProperties();
            if (changed && !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save GameScene.");
        }

        private static T Required<T>(Transform parent, string path) where T : Component =>
            parent.Find(path)?.GetComponent<T>() ?? throw new InvalidOperationException($"Missing {typeof(T).Name}: {path}");

        private static void BindMissing(SerializedObject data, string name, Object value)
        {
            var property = data.FindProperty(name);
            if (property.objectReferenceValue == null && value != null) property.objectReferenceValue = value;
        }
    }
}
