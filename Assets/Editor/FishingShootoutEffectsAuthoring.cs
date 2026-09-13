using Fishapocalypse.Fishing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FishingShootoutEffectsAuthoring
{
    private const string Folder = "Assets/Prefabs/Fishing";
    private const string PrefabPath = Folder + "/ShootoutEffects.prefab";

    [MenuItem("Tools/Fishapocalypse/Create Shootout Effects")]
    public static void Create()
    {
        if (Application.isPlaying) throw new System.InvalidOperationException("Author effects outside Play mode.");
        var controller = Object.FindFirstObjectByType<FishingAirborneShootoutController>();
        if (controller == null) throw new System.InvalidOperationException("Open the gameplay scene first.");
        var binding = new SerializedObject(controller);
        if (binding.FindProperty("shootoutEffects").objectReferenceValue != null) return;

        Shader shader = Shader.Find("Fishapocalypse/Friendly Particles");
        if (shader == null) throw new System.InvalidOperationException("Particle shader has not imported.");
        Material stars = Material("Friendly Stars", shader, false);
        Material bubbles = Material("Friendly Bubbles", shader, true);
        Mesh mesh = StarMesh();
        var root = new GameObject("Shootout Effects");
        try
        {
            var effects = root.AddComponent<FishingShootoutEffects>();
            var serialized = new SerializedObject(effects);
            Bind(serialized, "shotSparkles", Emitter(root, "Shot Sparkles", stars, mesh, 0.28f, 0.18f, 0.27f, 128));
            Bind(serialized, "hitBubbles", Emitter(root, "Hit Bubbles", bubbles, null, 0.48f, 0.17f, 0.3f, 128));
            Bind(serialized, "celebrationStars", Emitter(root, "Celebration Stars", stars, mesh, 0.95f, 0.23f, 0.4f, 512));
            Bind(serialized, "celebrationBubbles", Emitter(root, "Celebration Bubbles", bubbles, null, 1.1f, 0.23f, 0.42f, 256));
            serialized.ApplyModifiedPropertiesWithoutUndo();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, controller.transform);
            Undo.RegisterCreatedObjectUndo(instance, "Add shootout effects");
            binding.FindProperty("shootoutEffects").objectReferenceValue = instance.GetComponent<FishingShootoutEffects>();
            binding.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static void Bind(SerializedObject target, string field, ParticleSystem system)
        => target.FindProperty(field).objectReferenceValue = system;

    private static Material Material(string name, Shader shader, bool bubble)
    {
        string path = "Assets/Art/Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = name };
            material.SetFloat("_Bubble", bubble ? 1f : 0f);
            AssetDatabase.CreateAsset(material, path);
        }
        return material;
    }

    private static Mesh StarMesh()
    {
        string path = Folder + "/FriendlyStar.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        var vertices = new Vector3[11];
        var triangles = new int[30];
        for (int i = 0; i < 10; i++)
        {
            float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
            float radius = i % 2 == 0 ? 0.5f : 0.24f;
            vertices[i + 1] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = i + 1;
            triangles[i * 3 + 2] = (i + 1) % 10 + 1;
        }
        mesh = new Mesh { name = "Friendly Star", vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static ParticleSystem Emitter(GameObject root, string name, Material material, Mesh mesh,
        float lifetime, float minSize, float maxSize, int capacity)
    {
        var child = new GameObject(name);
        child.transform.SetParent(root.transform, false);
        var system = child.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1.5f;
        main.startLifetime = lifetime;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = capacity;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;
        var size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0, 0.55f), new Keyframe(0.15f, 1), new Keyframe(1, 0.2f)));
        var color = system.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.45f), new GradientAlphaKey(0, 1) });
        color.color = gradient;
        var rotation = system.rotationOverLifetime;
        rotation.enabled = mesh != null;
        rotation.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = mesh != null ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard;
        if (mesh != null) renderer.mesh = mesh;
        renderer.alignment = ParticleSystemRenderSpace.View;
        renderer.sortingOrder = 100;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return system;
    }
}
