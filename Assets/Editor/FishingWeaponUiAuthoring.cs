using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing.Editor
{
    public static class FishingWeaponUiAuthoring
    {
[MenuItem("Fishapocalypse/Author Weapon UI")]
        public static void ApplyToOpenScene()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Author weapon UI outside Play Mode.");
            FishingRunController run = UnityEngine.Object.FindFirstObjectByType<FishingRunController>();
            FishingAirborneShootoutController shootout = UnityEngine.Object.FindFirstObjectByType<FishingAirborneShootoutController>();
            FishingEconomyController economy = UnityEngine.Object.FindFirstObjectByType<FishingEconomyController>();
            Canvas canvas = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .FirstOrDefault(item => item.name == "Canvas");
            if (run == null || shootout == null || economy == null || canvas == null)
                throw new InvalidOperationException("Open the fishing GameScene before authoring weapon UI.");

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(720f, 1280f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0f;
            }

            Transform existing = canvas.transform.Find("Weapon Selection");
            if (existing == null)
            {
                RectTransform panel = Rect("Weapon Selection", canvas.transform, new Vector2(690f, 120f));
                panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
                panel.anchoredPosition = new Vector2(0f, 250f);
                CanvasGroup group = panel.gameObject.AddComponent<CanvasGroup>();
                FishingWeaponHud hud = panel.gameObject.AddComponent<FishingWeaponHud>();
                Text hint = Label("Hint", panel, "CHOOSE YOUR GUN BEFORE CASTING", 20, new Vector2(680f, 34f));
                hint.rectTransform.anchoredPosition = new Vector2(0f, 42f);
                Set(hud, "runController", run);
                Set(hud, "shootoutController", shootout);
                Set(hud, "economyController", economy);
                Set(hud, "selectionPanel", group);
                string[] ids = { "pistol", "shotgun", "laser" };
                for (int i = 0; i < ids.Length; i++)
                {
                    RectTransform rect = Rect(ids[i], panel, new Vector2(218f, 52f));
                    rect.anchoredPosition = new Vector2((i - 1) * 230f, -16f);
                    Image background = rect.gameObject.AddComponent<Image>();
                    background.color = new Color(0.05f, 0.16f, 0.23f, 0.95f);
                    Button button = rect.gameObject.AddComponent<Button>();
                    button.targetGraphic = background;
                    Label("Label", rect, ids[i].ToUpperInvariant(), 20, rect.sizeDelta);
                    Set(hud, ids[i] + "Button", button);
                }
            }

            RectTransform selection = (RectTransform)canvas.transform.Find("Weapon Selection");
            selection.anchorMin = selection.anchorMax = new Vector2(0.5f, 0f);
            selection.anchoredPosition = new Vector2(0f, 250f);
            selection.sizeDelta = new Vector2(690f, 120f);
            Text selectionHint = selection.Find("Hint").GetComponent<Text>();
            selectionHint.fontSize = 20;
            selectionHint.rectTransform.anchoredPosition = new Vector2(0f, 42f);
            selectionHint.rectTransform.sizeDelta = new Vector2(680f, 34f);
            string[] selectionIds = { "pistol", "shotgun", "laser" };
            for (int i = 0; i < selectionIds.Length; i++)
            {
                RectTransform buttonRect = (RectTransform)selection.Find(selectionIds[i]);
                buttonRect.sizeDelta = new Vector2(218f, 52f);
                buttonRect.anchoredPosition = new Vector2((i - 1) * 230f, -16f);
                Text label = buttonRect.Find("Label").GetComponent<Text>();
                label.fontSize = 20;
                label.rectTransform.sizeDelta = buttonRect.sizeDelta;
            }

            Transform existingShootout = canvas.transform.Find("Weapon Shootout HUD");
            if (existingShootout == null)
            {
                RectTransform panel = Rect("Weapon Shootout HUD", canvas.transform, Vector2.zero);
                panel.anchorMin = Vector2.zero;
                panel.anchorMax = Vector2.one;
                panel.offsetMin = panel.offsetMax = Vector2.zero;
                CanvasGroup group = panel.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                group.interactable = group.blocksRaycasts = false;
                RectTransform reticle = Rect("Crosshair", panel, new Vector2(512f, 512f));
                FishingWeaponCrosshair graphic = reticle.gameObject.AddComponent<FishingWeaponCrosshair>();
                graphic.raycastTarget = false;
                Set(graphic, "shootoutController", shootout);
                Text ammo = Label("Ammunition", panel, "7 / 7", 26, new Vector2(300f, 40f));
                BottomRight(ammo.rectTransform, new Vector2(-30f, 30f));
                Text reload = Label("Reload", panel, "", 20, new Vector2(300f, 32f));
                BottomRight(reload.rectTransform, new Vector2(-30f, 72f));
                Set(shootout, "crosshair", reticle);
                Set(shootout, "shootoutHud", group);
                Set(shootout, "ammunitionLabel", ammo);
                Set(shootout, "reloadLabel", reload);
            }
            else
            {
                Text ammo = existingShootout.Find("Ammunition").GetComponent<Text>();
                ammo.fontSize = 26;
                Text reload = existingShootout.Find("Reload").GetComponent<Text>();
                reload.fontSize = 20;
            }

            FishingEconomyHud economyHud = UnityEngine.Object.FindFirstObjectByType<FishingEconomyHud>();
            SerializedObject serializedHud = new SerializedObject(economyHud);
            Set(canvas.GetComponentInChildren<FishingWeaponHud>(true), "shopPanel",
                serializedHud.FindProperty("shopPanel").objectReferenceValue);
            FishingHarborShopUiAuthoring.ApplyToOpenScene();
            EditorSceneManager.MarkSceneDirty(run.gameObject.scene);
            EditorSceneManager.SaveScene(run.gameObject.scene);
            Debug.Log("Portrait weapon selection, crosshairs and Harbor Shop authored in GameScene.");
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 size)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            return rect;
        }

        private static Text Label(string name, Transform parent, string value, int fontSize, Vector2 size)
        {
            Text text = Rect(name, parent, size).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.text = value;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static void BottomRight(RectTransform rect, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = position;
            rect.GetComponent<Text>().alignment = TextAnchor.MiddleRight;
        }

        private static void Set(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
