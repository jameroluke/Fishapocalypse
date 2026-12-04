using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing.Editor
{
    public static class FishingCasualUiAuthoring
    {
        private const string Root = "Assets/Layer Lab/GUI Pro-CasualGame/ResourcesData/";

        [MenuItem("Fishapocalypse/Apply Casual Game UI")]
        public static void Apply()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before authoring UI.");
            Canvas canvas = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).First(c => c.name == "Canvas");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Root + "Fonts/LilitaOne-Regular SDF.asset");
            if (font == null) throw new InvalidOperationException("GUI Pro-CasualGame font is missing.");
            var mapSelection = canvas.GetComponentInChildren<FishingMapSelection>(true);
            foreach (var text in canvas.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (mapSelection != null && text.transform.IsChildOf(mapSelection.transform)) continue;
                text.font = font;
                text.raycastTarget = false;
                text.fontSize = Mathf.Max(22, text.fontSize);
                text.fontStyle = FontStyles.Normal;
                text.textWrappingMode = TextWrappingModes.Normal;
                text.overflowMode = TextOverflowModes.Truncate;
            }
            Transform safe = canvas.transform.Find("Safe Area");
            if (safe == null)
            {
                safe = new GameObject("Safe Area", typeof(RectTransform), typeof(FishingSafeArea)).transform;
                safe.SetParent(canvas.transform, false);
                Stretch((RectTransform)safe);
                foreach (Transform child in canvas.transform.Cast<Transform>()
                    .Where(t => t != safe && t.name != "Harbor Shop Overlay" &&
                        (mapSelection == null || t != mapSelection.transform)).ToArray()) child.SetParent(safe, false);
            }
            foreach (Image img in canvas.GetComponentsInChildren<Image>(true))
            {
                if (mapSelection != null && img.transform.IsChildOf(mapSelection.transform)) continue;
                if (img.GetComponentInParent<FishingTitleLogo>() != null) continue;
                if (img.name == "Harbor Shop Overlay" || img.transform.parent?.name == "Tier Stars") continue;
                if (img.GetComponent<Button>() != null)
                {
                    Skin(img, "Button/Button01_195_Blue.png");
                    var button = img.GetComponent<Button>();
                    var colors = ColorBlock.defaultColorBlock;
                    colors.highlightedColor = new Color(.85f, 1f, 1f);
                    colors.pressedColor = new Color(.55f, .8f, 1f);
                    colors.disabledColor = new Color(.4f, .5f, .6f, .9f);
                    button.colors = colors;
                }
                else if (img.name != "Accent")
                {
                    Skin(img, "Frame/BorderFrame_Round01_Blue.png");
                    img.color = new Color(.25f, .35f, .5f, 1f);
                }
            }
            var top = (RectTransform)safe.Find("Top Bar");
            Skin(top.GetComponent<Image>(), "Frame/BannerFrame01_Single_Navy.png");
            top.anchorMin = new Vector2(0, 1); top.anchorMax = Vector2.one; top.pivot = new Vector2(.5f, 1);
            top.anchoredPosition = new Vector2(0, -12); top.sizeDelta = new Vector2(-24, 224);
            Place(top.Find("Status"), 20, 16, 438, 42, 32);
            Place(top.Find("Depth"), 20, 62, 438, 40, 30);
            Place(top.Find("Catch Status"), 20, 116, 430, 92, 27);
            var bucks = safe.Find("Fish Bucks UI");
            var balance = bucks.Find("Run Balance") ?? top.Find("Run Balance"); balance.SetParent(top, false);
            Place(balance, 512, 22, 152, 44, 34);
            balance.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.MidlineRight;
            var shopButton = bucks.Find("Open Harbor Shop") ?? top.Find("Open Harbor Shop"); shopButton.SetParent(top, false);
            Place(shopButton, 470, 110, 202, 88);
            shopButton.GetComponentInChildren<TextMeshProUGUI>().fontSize = 28;
            Transform coin = top.Find("Fish Bucks Icon");
            if (coin == null) { coin = new GameObject("Fish Bucks Icon", typeof(RectTransform), typeof(Image)).transform; coin.SetParent(top, false); }
            Place(coin, 468, 18, 48, 48);
            Skin(coin.GetComponent<Image>(), "UI_Etc/ResourceBar_Icon_Coin.png");
            coin.GetComponent<Image>().type = Image.Type.Simple; coin.GetComponent<Image>().preserveAspect = true; coin.GetComponent<Image>().raycastTarget = false;
            var height = (RectTransform)safe.Find("Shootout Height Panel"); height.anchoredPosition = new Vector2(-24, -250);
            height.sizeDelta = new Vector2(260, 98);
            Place(height.Find("Altitude Caption"), 16, 8, 228, 30, 22);
            Place(height.Find("Height Value"), 16, 42, 228, 44, 32);
            var cast = safe.Find("Cast Prompt/Cast Button");
            ((RectTransform)cast).sizeDelta = new Vector2(380, 90);
            Skin(cast.GetComponent<Image>(), "Button/Button01_195_Green.png");
            cast.GetComponentInChildren<TextMeshProUGUI>().fontSize = 38;
            cast.GetComponentInChildren<TextMeshProUGUI>().color = Color.white;
            // The map authoring menu owns the chooser CTA and its copy once installed.
            if (mapSelection == null)
            {
                var instruction = safe.Find("Cast Prompt/Instruction").GetComponent<TextMeshProUGUI>();
                instruction.text = "TAP TO CAST";
                instruction.rectTransform.anchoredPosition = new Vector2(0, 20);
            }
            foreach (var button in safe.Find("Weapon Selection").GetComponentsInChildren<Button>(true))
            {
                ((RectTransform)button.transform).sizeDelta = new Vector2(218, 88);
                var label = button.GetComponentInChildren<TextMeshProUGUI>(); Stretch(label.rectTransform); label.fontSize = 28;
            }
            var title = safe.Find("Intro Banner/Title").GetComponent<TextMeshProUGUI>(); title.fontSize = 52; title.color = new Color(1, .83f, .3f);
            bool hasLogo = safe.Find("Intro Banner/Game Logo") != null;
            title.gameObject.SetActive(!hasLogo);
            var subtitle = safe.Find("Intro Banner/Subtitle").GetComponent<TextMeshProUGUI>(); subtitle.fontSize = 24; subtitle.rectTransform.sizeDelta = new Vector2(650, 64); subtitle.rectTransform.anchoredPosition = new Vector2(0, hasLogo ? -174 : -36);
            var shop = canvas.GetComponentInChildren<FishingHarborShopTabs>(true).transform;
            var tabs = shop.GetComponent<FishingHarborShopTabs>();
            var tabData = new SerializedObject(tabs);
            tabData.FindProperty("selectedColor").colorValue = new Color(.6f, 1f, 1f);
            tabData.FindProperty("unselectedColor").colorValue = Color.white; tabData.ApplyModifiedPropertiesWithoutUndo();
            Place(shop.Find("Close"), 508, 1028, 148, 72);
            foreach (var button in shop.Find("Weapon Tabs").GetComponentsInChildren<Button>()) ((RectTransform)button.transform).sizeDelta = new Vector2(152, 64);
            foreach (var label in shop.GetComponentsInChildren<TextMeshProUGUI>(true)) if (label.name == "Status") label.fontSize = 20;
            ApplyWeaponIcons(canvas);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            EditorSceneManager.SaveScene(canvas.gameObject.scene);

            Debug.Log("Casual Game UI applied: TextMeshPro, supplied sprites, 224-unit mobile header and safe area.");
        }

        public static void ApplyWeaponIcons(Canvas canvas)
        {
            Transform selection = canvas.transform.Find("Safe Area/Weapon Selection");
            Transform tabs = canvas.transform.Find("Harbor Shop Overlay/Harbor Shop Panel/Weapon Tabs");
            Sprite hookSprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Grapple/ThreeProngedGrapple.png")
                .OfType<Sprite>().Single(s => s.name == "ThreeProngedGrapple");
            SetWeaponIcon(tabs.Find("hook Tab"), hookSprite, 44f, 20f);
            foreach (string title in new[] { "Pistol", "Shotgun", "Laser" })
            {
                string asset = title + " Icon";
                Sprite sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Icons/" + asset + ".png")
                    .OfType<Sprite>().Single(s => s.name == asset + "_0");
                string id = title.ToLowerInvariant();
                SetWeaponIcon(selection.Find(id), sprite, 70f, 23f);
                SetWeaponIcon(tabs.Find(id + " Tab"), sprite, 44f, 20f);
            }
        }

        private static void SetWeaponIcon(Transform button, Sprite sprite, float width, float fontSize)
        {
            Transform icon = button.Find("Weapon Icon");
            if (icon == null)
            {
                icon = new GameObject("Weapon Icon", typeof(RectTransform), typeof(Image)).transform;
                icon.SetParent(button, false);
                icon.gameObject.layer = button.gameObject.layer;
            }
            var image = icon.GetComponent<Image>();
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, .5f);
            rect.anchoredPosition = new Vector2(8f, 0f);
            rect.sizeDelta = new Vector2(width, width * .8f);
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.color = Color.white;
            image.preserveAspect = true;
            image.raycastTarget = false;

            var label = button.Find("Label").GetComponent<TextMeshProUGUI>();
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(width + 12f, 2f);
            label.rectTransform.offsetMax = new Vector2(-6f, -2f);
            label.fontSize = fontSize;
        }

        private static void Skin(Image image, string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Sprites/Components/" + path);
            if (sprite == null) throw new InvalidOperationException("Missing UI sprite: " + path);
            image.sprite = sprite; image.type = Image.Type.Sliced; image.color = Color.white;
        }

        private static void Place(Transform target, float x, float y, float w, float h, float fontSize = 0)
        {
            var rect = (RectTransform)target;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
            var text = target.GetComponent<TextMeshProUGUI>();
            if (text != null) { text.fontSize = fontSize; text.alignment = TextAlignmentOptions.MidlineLeft; }
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
