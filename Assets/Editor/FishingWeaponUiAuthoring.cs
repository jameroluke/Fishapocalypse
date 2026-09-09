using TMPro;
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

            Transform uiRoot = canvas.transform.Find("Safe Area") ?? canvas.transform;
            Transform existing = uiRoot.Find("Weapon Selection");
            if (existing == null)
            {
                RectTransform panel = Rect("Weapon Selection", uiRoot, new Vector2(690f, 120f));
                panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
                panel.anchoredPosition = new Vector2(0f, 250f);
                CanvasGroup group = panel.gameObject.AddComponent<CanvasGroup>();
                FishingWeaponHud hud = panel.gameObject.AddComponent<FishingWeaponHud>();
                TextMeshProUGUI hint = Label("Hint", panel, "CHOOSE YOUR GUN BEFORE CASTING", 20, new Vector2(680f, 34f));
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

            RectTransform selection = (RectTransform)uiRoot.Find("Weapon Selection");
            selection.anchorMin = selection.anchorMax = new Vector2(0.5f, 0f);
            selection.anchoredPosition = new Vector2(0f, 250f);
            selection.sizeDelta = new Vector2(690f, 120f);
            TextMeshProUGUI selectionHint = selection.Find("Hint").GetComponent<TextMeshProUGUI>();
            selectionHint.fontSize = 20;
            selectionHint.rectTransform.anchoredPosition = new Vector2(0f, 42f);
            selectionHint.rectTransform.sizeDelta = new Vector2(680f, 34f);
            string[] selectionIds = { "pistol", "shotgun", "laser" };
            for (int i = 0; i < selectionIds.Length; i++)
            {
                RectTransform buttonRect = (RectTransform)selection.Find(selectionIds[i]);
                buttonRect.sizeDelta = new Vector2(218f, 52f);
                buttonRect.anchoredPosition = new Vector2((i - 1) * 230f, -16f);
                TextMeshProUGUI label = buttonRect.Find("Label").GetComponent<TextMeshProUGUI>();
                label.fontSize = 20;
                label.rectTransform.sizeDelta = buttonRect.sizeDelta;
            }

            Transform existingShootout = uiRoot.Find("Weapon Shootout HUD");
            if (existingShootout == null)
            {
                RectTransform panel = Rect("Weapon Shootout HUD", uiRoot, Vector2.zero);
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
                TextMeshProUGUI ammo = Label("Ammunition", panel, "7 / 7", 26, new Vector2(300f, 40f));
                BottomRight(ammo.rectTransform, new Vector2(-30f, 30f));
                TextMeshProUGUI reload = Label("Reload", panel, "", 20, new Vector2(300f, 32f));
                BottomRight(reload.rectTransform, new Vector2(-30f, 72f));
                Set(shootout, "crosshair", reticle);
                Set(shootout, "shootoutHud", group);
                Set(shootout, "ammunitionLabel", ammo);
                Set(shootout, "reloadLabel", reload);
            }
            else
            {
                TextMeshProUGUI ammo = existingShootout.Find("Ammunition").GetComponent<TextMeshProUGUI>();
                ammo.fontSize = 26;
                TextMeshProUGUI reload = existingShootout.Find("Reload").GetComponent<TextMeshProUGUI>();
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

        private static TextMeshProUGUI Label(string name, Transform parent, string value, int fontSize, Vector2 size)
        {
            TextMeshProUGUI text = Rect(name, parent, size).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.text = value;
            text.color = Color.white;
            text.enableAutoSizing = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;
            text.raycastTarget = false;
            return text;
        }

        private static void BottomRight(RectTransform rect, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = position;
            rect.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Right;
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
