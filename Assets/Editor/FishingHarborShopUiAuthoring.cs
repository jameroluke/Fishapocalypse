using TMPro;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing.Editor
{
    public static class FishingHarborShopUiAuthoring
    {
[MenuItem("Fishapocalypse/Author Harbor Shop UI")]
        public static void ApplyToOpenScene()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Author Harbor Shop outside Play Mode.");
            FishingEconomyHud hud = UnityEngine.Object.FindFirstObjectByType<FishingEconomyHud>();
            FishingEconomyController economy = UnityEngine.Object.FindFirstObjectByType<FishingEconomyController>();
            if (hud == null || economy == null || economy.Catalog == null)
                throw new InvalidOperationException("Open the fishing GameScene first.");

            CanvasScaler canvasScaler = hud.GetComponent<CanvasScaler>();
            if (canvasScaler != null)
            {
                canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                canvasScaler.referenceResolution = new Vector2(720f, 1280f);
                canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                canvasScaler.matchWidthOrHeight = 0f;
            }

            SerializedObject serialized = new SerializedObject(hud);
            GameObject panelObject = (GameObject)serialized.FindProperty("shopPanel").objectReferenceValue;
            if (panelObject.name == "Harbor Shop Overlay")
                panelObject = panelObject.transform.Find("Harbor Shop Panel").gameObject;
            RectTransform panel = (RectTransform)panelObject.transform;
            Canvas canvas = hud.GetComponentInParent<Canvas>();
            RectTransform overlay = Child(canvas.transform, "Harbor Shop Overlay");
            Stretch(overlay, 0f, 0f, 0f, 0f);
            overlay.SetAsLastSibling();
            Image backdrop = GetOrAdd<Image>(overlay.gameObject);
            backdrop.sprite = null;
            backdrop.color = Color.black;
            backdrop.raycastTarget = true;
            panel.SetParent(overlay, false);
            panel.gameObject.SetActive(true);
            overlay.gameObject.SetActive(false);
            Set(hud, "shopPanel", overlay.gameObject);
            RectTransform content = (RectTransform)serialized.FindProperty("shopContent").objectReferenceValue;
            TextMeshProUGUI wallet = (TextMeshProUGUI)serialized.FindProperty("walletBalanceLabel").objectReferenceValue;
            TextMeshProUGUI status = (TextMeshProUGUI)serialized.FindProperty("shopStatusLabel").objectReferenceValue;
            Button close = (Button)serialized.FindProperty("closeShopButton").objectReferenceValue;
            FishingShopProductRow[] cards = ReconcileCategoryCards(content, economy.Catalog);
            TextMeshProUGUI title = panel.GetComponentsInChildren<TextMeshProUGUI>(true)
                .First(item => item.transform.parent == panel && item != wallet && item != status);

            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(680f, 1120f);
            panel.GetComponent<Image>().color = new Color(0.025f, 0.065f, 0.10f, 1f);
            Place(title.rectTransform, 24f, 22f, 304f, 40f);
            Style(title, "HARBOR SHOP", 30, Color.white);
            Place(wallet.rectTransform, 344f, 24f, 312f, 36f);
            Style(wallet, wallet.text, 23, new Color(0.45f, 0.91f, 0.77f));
            wallet.alignment = TextAlignmentOptions.Right;
            Place(status.rectTransform, 24f, 1062f, 460f, 38f);
            Style(status, string.Empty, 18, new Color(0.72f, 0.8f, 0.86f));
            Place((RectTransform)close.transform, 508f, 1063f, 148f, 38f);
            StyleButton(close);
            TextMeshProUGUI closeLabel = close.GetComponentInChildren<TextMeshProUGUI>(true);
            Stretch(closeLabel.rectTransform, 0f, 0f, 0f, 0f);
            Style(closeLabel, "Close", 20, Color.white);
            closeLabel.alignment = TextAlignmentOptions.Center;

            RectTransform tabStrip = Child(panel, "Weapon Tabs");
            Place(tabStrip, 24f, 82f, 632f, 52f);
            FishingHarborShopTabs tabs = GetOrAdd<FishingHarborShopTabs>(panelObject);
            string[] ids = { "hook", "pistol", "shotgun", "laser" };
            for (int i = 0; i < ids.Length; i++)
            {
                RectTransform tab = Child(tabStrip, ids[i] + " Tab");
                Place(tab, i * 160f, 0f, 152f, 52f);
                Button button = GetOrAdd<Button>(tab.gameObject);
                StyleButton(button);
                TextMeshProUGUI label = GetOrAdd<TextMeshProUGUI>(Child(tab, "Label").gameObject);
                Stretch(label.rectTransform, 0f, 0f, 0f, 0f);
                Style(label, char.ToUpperInvariant(ids[i][0]) + ids[i].Substring(1), 20, Color.white);
                label.alignment = TextAlignmentOptions.Center;
                Set(tabs, ids[i] + "Tab", button);
            }

            TextMeshProUGUI description = GetOrAdd<TextMeshProUGUI>(Child(panel, "Category Description").gameObject);
            Place(description.rectTransform, 24f, 146f, 632f, 34f);
            Style(description, "Upgrade your line depth and hook capacity.", 20,
                new Color(0.66f, 0.79f, 0.86f));

            RectTransform viewport = (RectTransform)content.parent;
            Stretch(viewport, 20f, 190f, 36f, 110f);
            Mask mask = viewport.GetComponent<Mask>();
            if (mask != null) Undo.DestroyObjectImmediate(mask);
            GetOrAdd<RectMask2D>(viewport.gameObject);
            GetOrAdd<Image>(viewport.gameObject).color = new Color(0.02f, 0.05f, 0.08f, 1f);
            ScrollRect scroll = GetOrAdd<ScrollRect>(viewport.gameObject);
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32f;
            foreach (LayoutGroup oldLayout in content.GetComponents<LayoutGroup>())
                if (!(oldLayout is GridLayoutGroup)) Undo.DestroyObjectImmediate(oldLayout);
            GridLayoutGroup grid = GetOrAdd<GridLayoutGroup>(content.gameObject);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = new Vector2(296f, 188f);
            grid.spacing = new Vector2(12f, 12f);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            ContentSizeFitter fitter = GetOrAdd<ContentSizeFitter>(content.gameObject);
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform track = Child(panel, "Shop Scrollbar");
            Stretch(track, 656f, 190f, 4f, 110f);
            GetOrAdd<Image>(track.gameObject).color = new Color(0.08f, 0.15f, 0.19f);
            RectTransform handle = Child(track, "Handle");
            Stretch(handle, 0f, 0f, 0f, 0f);
            Image handleImage = GetOrAdd<Image>(handle.gameObject);
            handleImage.color = new Color(0.28f, 0.62f, 0.65f);
            Scrollbar scrollbar = GetOrAdd<Scrollbar>(track.gameObject);
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            foreach (FishingShopProductRow row in cards)
            {
                SerializedObject rowData = new SerializedObject(row);
                TextMeshProUGUI label = (TextMeshProUGUI)rowData.FindProperty("label").objectReferenceValue;
                Button purchase = (Button)rowData.FindProperty("purchaseButton").objectReferenceValue;
                StyleButton(purchase);
                LayoutElement element = row.GetComponent<LayoutElement>();
                if (element != null) Undo.DestroyObjectImmediate(element);
                Place(label.rectTransform, 16f, 12f, 264f, 52f);
                string displayName = economy.Catalog.TryGetProduct(row.ProductId, out FishingEconomyProduct product)
                    ? product.DisplayName : row.ProductId;
                Style(label, displayName, 22, Color.white);
                label.fontStyle = FontStyles.Bold;
                TextMeshProUGUI price = GetOrAdd<TextMeshProUGUI>(Child(row.transform, "Price").gameObject);
                Place(price.rectTransform, 16f, 104f, 264f, 32f);
                Style(price, string.Empty, 24, new Color(0.45f, 0.91f, 0.77f));
                TextMeshProUGUI availability = GetOrAdd<TextMeshProUGUI>(Child(row.transform, "Status").gameObject);
                Place(availability.rectTransform, 16f, 150f, 264f, 24f);
                Style(availability, string.Empty, 16, new Color(0.72f, 0.8f, 0.86f));
                Set(row, "priceLabel", price);
                Set(row, "statusLabel", availability);
                AuthorTierStars(row, product, economy.Catalog);
            }

            Set(tabs, "economyController", economy);
            Set(tabs, "shopContent", content);
            Set(tabs, "scrollRect", scroll);
            Set(tabs, "descriptionLabel", description);
            FishingCasualUiAuthoring.Apply();
            EditorSceneManager.MarkSceneDirty(panelObject.scene);
            EditorSceneManager.SaveScene(panelObject.scene);
            Debug.Log($"Portrait Harbor Shop authored with four tabs and {cards.Length} progressive category cards.");
        }

        private static void AuthorTierStars(FishingShopProductRow row, FishingEconomyProduct product,
            FishingEconomyCatalog catalog)
        {
            const string icons = "Assets/Layer Lab/GUI Pro-CasualGame/ResourcesData/Sprites/Components/IconMisc/";
            Sprite owned = AssetDatabase.LoadAssetAtPath<Sprite>(icons + "Icon_ImageIcon_StarGrade_s_On.png");
            Sprite unowned = AssetDatabase.LoadAssetAtPath<Sprite>(icons + "Icon_ImageIcon_StarGrade_s_Off.png");
            if (owned == null || unowned == null) throw new InvalidOperationException("Shop star sprites missing.");
            int count = product == null || product.Kind == FishingProductKind.WeaponUnlock ? 0
                : catalog.Products.Where(p => p != null && p.Kind == product.Kind).Max(p => p.Tier);
            RectTransform strip = Child(row.transform, "Tier Stars");
            Place(strip, 16f, 70f, 264f, 28f);
            foreach (Transform child in strip.Cast<Transform>().ToArray()) Undo.DestroyObjectImmediate(child.gameObject);
            SerializedObject data = new SerializedObject(row);
            SerializedProperty stars = data.FindProperty("tierStars");
            stars.arraySize = count;
            float step = Mathf.Min(34f, 264f / Mathf.Max(1, count));
            for (int i = 0; i < count; i++)
            {
                RectTransform rect = Child(strip, "Star " + (i + 1));
                Place(rect, i * step, 0f, Mathf.Min(28f, step), 28f);
                Image star = GetOrAdd<Image>(rect.gameObject);
                star.sprite = unowned;
                star.preserveAspect = true;
                star.raycastTarget = false;
                stars.GetArrayElementAtIndex(i).objectReferenceValue = star;
            }
            data.FindProperty("ownedStarSprite").objectReferenceValue = owned;
            data.FindProperty("unownedStarSprite").objectReferenceValue = unowned;
            data.ApplyModifiedPropertiesWithoutUndo();
            strip.gameObject.SetActive(count > 0);
        }

        private static FishingShopProductRow[] ReconcileCategoryCards(
            RectTransform content,
            FishingEconomyCatalog catalog)
        {
            FishingShopProductRow[] existing = content.GetComponentsInChildren<FishingShopProductRow>(true);
            if (existing.Length == 0) throw new InvalidOperationException("Shop card template missing.");

            List<FishingEconomyProduct> desiredProducts = new List<FishingEconomyProduct>();
            foreach (FishingEconomyProduct product in catalog.Products)
            {
                if (product == null) continue;
                if (product.Kind == FishingProductKind.WeaponUnlock)
                {
                    if (!string.Equals(product.WeaponId, catalog.DefaultWeaponId, StringComparison.Ordinal) &&
                        !desiredProducts.Any(item => item.Kind == FishingProductKind.WeaponUnlock &&
                            string.Equals(item.WeaponId, product.WeaponId, StringComparison.Ordinal)))
                        desiredProducts.Add(product);
                }
                else if (product.Tier == 0 && !desiredProducts.Any(item => item.Kind == product.Kind))
                {
                    desiredProducts.Add(product);
                }
            }

            HashSet<FishingShopProductRow> keep = new HashSet<FishingShopProductRow>();
            FishingShopProductRow template = existing[0];
            foreach (FishingEconomyProduct product in desiredProducts)
            {
                FishingShopProductRow row = existing.FirstOrDefault(item =>
                    !keep.Contains(item) && string.Equals(item.ProductId, product.ProductId, StringComparison.Ordinal));
                if (row == null)
                {
                    row = UnityEngine.Object.Instantiate(template, content);
                    Undo.RegisterCreatedObjectUndo(row.gameObject, "Create Harbor Shop category card");
                }

                SerializedObject rowData = new SerializedObject(row);
                rowData.FindProperty("productId").stringValue = product.ProductId;
                rowData.ApplyModifiedPropertiesWithoutUndo();
                row.name = product.Kind == FishingProductKind.WeaponUnlock
                    ? "Unlock_" + product.WeaponId
                    : "Upgrade_" + product.Kind;
                row.gameObject.SetActive(true);
                row.transform.SetAsLastSibling();
                keep.Add(row);
                EditorUtility.SetDirty(row);
            }

            foreach (FishingShopProductRow row in existing)
                if (!keep.Contains(row)) Undo.DestroyObjectImmediate(row.gameObject);

            return content.GetComponentsInChildren<FishingShopProductRow>(true);
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component => target.GetComponent<T>() ?? target.AddComponent<T>();

        private static RectTransform Child(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return (RectTransform)existing;
            RectTransform result = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            result.SetParent(parent, false);
            result.gameObject.layer = parent.gameObject.layer;
            return result;
        }

        private static void Place(RectTransform rect, float left, float top, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private static void Style(TextMeshProUGUI label, string text, int fontSize, Color color)
        {
            label.font = TMP_Settings.defaultFontAsset;
            label.fontSize = fontSize;
            label.enableAutoSizing = false;
            label.alignment = TextAlignmentOptions.Left;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Truncate;
            label.text = text;
            label.color = color;
            label.raycastTarget = false;
        }

        private static void StyleButton(Button button)
        {
            Image background = GetOrAdd<Image>(button.gameObject);
            background.color = Color.white;
            button.targetGraphic = background;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.08f, 0.19f, 0.25f);
            colors.highlightedColor = new Color(0.12f, 0.31f, 0.37f);
            colors.pressedColor = new Color(0.08f, 0.43f, 0.44f);
            colors.selectedColor = new Color(0.1f, 0.32f, 0.36f);
            colors.disabledColor = new Color(0.065f, 0.12f, 0.16f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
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
