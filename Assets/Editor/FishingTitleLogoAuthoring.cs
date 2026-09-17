using System;
using Fishapocalypse.Fishing;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class FishingTitleLogoAuthoring
{
    [MenuItem("Fishapocalypse/Apply Game Logo")]
    public static void Apply()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before authoring the logo.");
        const string path = "Assets/Art/FishApocalypse Logo.png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new InvalidOperationException("The FishApocalypse logo is missing.");
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 2048;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        Shader shader = Shader.Find("Fishapocalypse/UI/Title Logo");
        if (sprite == null || shader == null || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Logo sprite or shader failed to import.");
        const string materialPath = "Assets/Art/Materials/FishingTitleLogo.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "Fishing Title Logo" };
            AssetDatabase.CreateAsset(material, materialPath);
        }

        var run = UnityEngine.Object.FindFirstObjectByType<FishingRunController>();
        var banner = GameObject.Find("Canvas/Safe Area/Intro Banner");
        if (run == null || banner == null) throw new InvalidOperationException("Open the game scene before applying its logo.");
        Undo.RegisterFullObjectHierarchyUndo(banner, "Apply FishApocalypse Logo");
        Transform root = banner.transform.Find("Game Logo");
        if (root == null)
        {
            var host = new GameObject("Game Logo", typeof(RectTransform), typeof(CanvasGroup));
            Undo.RegisterCreatedObjectUndo(host, "Create Game Logo");
            root = host.transform;
            root.SetParent(banner.transform, false);
        }
        var rect = (RectTransform)root;
        root.gameObject.layer = banner.layer;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(630f, 420f);
        rect.anchoredPosition = new Vector2(0f, 85f);
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        var group = root.GetComponent<CanvasGroup>();
        group.alpha = 1f;
        group.interactable = group.blocksRaycasts = false;

        Transform art = root.Find("Artwork");
        if (art == null)
        {
            art = new GameObject("Artwork", typeof(RectTransform), typeof(Image)).transform;
            art.SetParent(root, false);
        }
        var artRect = (RectTransform)art;
        art.gameObject.layer = banner.layer;
        artRect.anchorMin = Vector2.zero;
        artRect.anchorMax = Vector2.one;
        artRect.offsetMin = artRect.offsetMax = Vector2.zero;
        var image = art.GetComponent<Image>();
        image.sprite = sprite;
        image.material = material;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.color = Color.white;
        var animation = root.GetComponent<FishingTitleLogo>() ?? root.gameObject.AddComponent<FishingTitleLogo>();
        var serialized = new SerializedObject(animation);
        serialized.FindProperty("runController").objectReferenceValue = run;
        serialized.FindProperty("logo").objectReferenceValue = image;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        root.SetAsFirstSibling();
        Transform oldTitle = banner.transform.Find("Title");
        if (oldTitle != null) oldTitle.gameObject.SetActive(false);
        var subtitle = banner.transform.Find("Subtitle").GetComponent<TextMeshProUGUI>();
        subtitle.text = "Cast your line. Haul your catch. Survive the shootout.";
        subtitle.rectTransform.anchoredPosition = new Vector2(0f, -174f);
        subtitle.rectTransform.sizeDelta = new Vector2(650f, 64f);
        subtitle.fontSize = 24f;
        subtitle.color = new Color(0.78f, 0.95f, 1f, 1f);
        EditorUtility.SetDirty(material);
        EditorSceneManager.MarkSceneDirty(banner.scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(banner.scene);
        Debug.Log("Game logo added to Intro Banner with editable entrance, float, glow, and light sweep.");
    }
}
