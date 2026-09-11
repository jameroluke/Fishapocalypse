using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Fishapocalypse.Fishing.Editor
{
    /// <summary>Rebuilds the encounter art from the untouched sheets in Source~.</summary>
    public static class FishingEncounterArtAuthoring
    {
        private const int CellSize = 320;
        private const int Columns = 6;
        private const string Prefabs = "Assets/Prefabs/Fishing/Encounters/";
        private const string Animations = "Assets/Art/Animations/Encounters";

        private sealed class Frame
        {
            public int Label;
            public int Count;
            public int Left = int.MaxValue;
            public int Bottom = int.MaxValue;
            public int Right;
            public int Top;
            public int CenterX => (Left + Right) / 2;
            public int CenterY => (Bottom + Top) / 2;
        }

        [MenuItem("Fishapocalypse/Apply Encounter Sprite Art")]
        public static void Apply()
        {
            if (Application.isPlaying)
                throw new InvalidOperationException("Apply encounter art outside Play Mode.");

            string[] fish = { "Small Fry A", "Small Fry B", "Small Fry C", "Small Fry D",
                "Small Fry E", "Medium Swimmer A", "Medium Swimmer B", "Medium Swimmer C" };
            string[] obstacles = { "Old Tire", "Paper Scrap", "Plastic Bag", "Tin Can",
                "Naval Mine", "Reef Wall", "Rock Shelf" };
            Sprite[] fishSprites = NormalizeSheet("Assets/Art/Fish/Fish_Sprite_Atlas.png", fish.Length);
            Sprite[] obstacleSprites = NormalizeSheet("Assets/Art/Obstacles/Obstacle_Sprite_Atlas.png", obstacles.Length);
            Directory.CreateDirectory(Animations);
            AssetDatabase.Refresh();

            for (int row = 0; row < fish.Length; row++)
                AuthorPrefab("Fish/" + fish[row], fishSprites.Skip(row * Columns).Take(Columns).ToArray(), 10f, 0.65f, 3);
            for (int row = 0; row < obstacles.Length; row++)
            {
                bool hard = row >= 4;
                AuthorPrefab((hard ? "Hard Obstacles/" : "Soft Hazards/") + obstacles[row],
                    obstacleSprites.Skip(row * Columns).Take(Columns).ToArray(),
                    row >= 5 ? 4f : 6f, hard ? 1.1f : 0.55f, 2);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Applied 48 fish frames and 42 obstacle frames to 15 animated encounter prefabs.");
        }

        private static Sprite[] NormalizeSheet(string path, int rows)
        {
            // Unity ignores Source~; preserve original pixels for repeatable, lossless repacking.
            string sourceDirectory = Path.GetDirectoryName(path) + "/Source~";
            string sourcePath = sourceDirectory + "/" + Path.GetFileName(path);
            Directory.CreateDirectory(sourceDirectory);
            if (!File.Exists(sourcePath)) File.Copy(path, sourcePath);

            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var output = new Texture2D(Columns * CellSize, rows * CellSize, TextureFormat.RGBA32, false);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(sourcePath)))
                    throw new InvalidOperationException("Cannot read source sheet: " + sourcePath);
                Color32[] pixels = source.GetPixels32();
                int width = source.width;
                int height = source.height;
                int[] labels = Enumerable.Repeat(-1, pixels.Length).ToArray();
                int[] queue = new int[pixels.Length];
                var components = new List<Frame>();

                // Low-opacity halos join neighboring pictures. Find each solid body first.
                for (int seed = 0; seed < pixels.Length; seed++)
                {
                    if (pixels[seed].a < 32 || labels[seed] >= 0) continue;
                    var frame = new Frame { Label = components.Count };
                    int head = 0, tail = 0;
                    queue[tail++] = seed;
                    labels[seed] = frame.Label;
                    while (head < tail)
                    {
                        int pixel = queue[head++];
                        int x = pixel % width, y = pixel / width;
                        frame.Count++;
                        frame.Left = Math.Min(frame.Left, x);
                        frame.Right = Math.Max(frame.Right, x);
                        frame.Bottom = Math.Min(frame.Bottom, y);
                        frame.Top = Math.Max(frame.Top, y);
                        VisitNeighbors(pixel, width, height, next =>
                        {
                            if (pixels[next].a < 32 || labels[next] >= 0) return;
                            labels[next] = frame.Label;
                            queue[tail++] = next;
                        });
                    }
                    components.Add(frame);
                }

                Frame[] bodies = components.Where(frame => frame.Count > 500)
                    .OrderByDescending(frame => frame.CenterY).ToArray();
                if (bodies.Length != rows * Columns)
                    throw new InvalidOperationException($"Expected {rows * Columns} bodies in {sourcePath}, found {bodies.Length}.");
                bodies = Enumerable.Range(0, rows)
                    .SelectMany(row => bodies.Skip(row * Columns).Take(Columns).OrderBy(frame => frame.CenterX)).ToArray();
                var remap = bodies.Select((frame, index) => new { frame.Label, index })
                    .ToDictionary(item => item.Label, item => item.index);

                // Grow all bodies together into their original antialiased fringes. Each pixel
                // belongs to exactly one frame, even where neighboring translucent halos touch.
                int floodHead = 0, floodTail = 0;
                for (int i = 0; i < labels.Length; i++)
                {
                    labels[i] = remap.TryGetValue(labels[i], out int index) ? index : -1;
                    if (labels[i] >= 0) queue[floodTail++] = i;
                }
                while (floodHead < floodTail)
                {
                    int pixel = queue[floodHead++];
                    VisitNeighbors(pixel, width, height, next =>
                    {
                        if (pixels[next].a == 0 || labels[next] >= 0) return;
                        labels[next] = labels[pixel];
                        queue[floodTail++] = next;
                    });
                }

                Color32[] packed = new Color32[output.width * output.height];
                for (int pixel = 0; pixel < pixels.Length; pixel++)
                {
                    if (pixels[pixel].a == 0) continue;
                    int x = pixel % width, y = pixel / width;
                    int index = labels[pixel];
                    if (index < 0)
                    {
                        // Preserve detached bubbles and other details with the closest body.
                        int nearestDistance = int.MaxValue;
                        for (int candidate = 0; candidate < bodies.Length; candidate++)
                        {
                            int dx = x - bodies[candidate].CenterX, dy = y - bodies[candidate].CenterY;
                            int distance = dx * dx + dy * dy;
                            if (distance >= nearestDistance) continue;
                            nearestDistance = distance;
                            index = candidate;
                        }
                    }
                    int localX = x - bodies[index].CenterX + CellSize / 2;
                    int localY = y - bodies[index].CenterY + CellSize / 2;
                    if (localX < 2 || localX >= CellSize - 2 || localY < 2 || localY >= CellSize - 2)
                        throw new InvalidOperationException($"Frame {index} needs a larger padded cell.");
                    int targetX = index % Columns * CellSize + localX;
                    int targetY = (rows - 1 - index / Columns) * CellSize + localY;
                    packed[targetY * output.width + targetX] = pixels[pixel];
                }
                output.SetPixels32(packed);
                output.Apply();
                File.WriteAllBytes(path, output.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(output);
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096;
            importer.npotScale = TextureImporterNPOTScale.None;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);

            var factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var existing = provider.GetSpriteRects().ToDictionary(rect => rect.name);
            string prefix = Path.GetFileNameWithoutExtension(path);
            var rects = new SpriteRect[rows * Columns];
            for (int i = 0; i < rects.Length; i++)
            {
                string name = prefix + "_" + i;
                rects[i] = new SpriteRect
                {
                    name = name,
                    spriteID = existing.TryGetValue(name, out SpriteRect old) ? old.spriteID : GUID.Generate(),
                    rect = new Rect(i % Columns * CellSize, (rows - 1 - i / Columns) * CellSize, CellSize, CellSize),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f)
                };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderBy(sprite => int.Parse(sprite.name.Substring(prefix.Length + 1))).ToArray();
        }

        private static void VisitNeighbors(int pixel, int width, int height, Action<int> visit)
        {
            int x = pixel % width, y = pixel / width;
            if (x > 0) visit(pixel - 1);
            if (x + 1 < width) visit(pixel + 1);
            if (y > 0) visit(pixel - width);
            if (y + 1 < height) visit(pixel + width);
        }

        private static void AuthorPrefab(string relativePath, Sprite[] frames, float fps, float visualScale, int order)
        {
            string name = Path.GetFileName(relativePath);
            string clipPath = Animations + "/" + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            clip.frameRate = fps;
            // Unity holds the last sprite for one frame; adding frame zero again would
            // lengthen the loop and pause twice on its first pose.
            var keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i % frames.Length] };
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
            AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
            EditorUtility.SetDirty(clip);

            string controllerPath = Animations + "/" + name + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState state = machine.states.Length == 0 ? machine.AddState("Loop") : machine.states[0].state;
            state.motion = clip;
            machine.defaultState = state;
            EditorUtility.SetDirty(controller);

            string prefabPath = Prefabs + relativePath + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                foreach (LineRenderer line in root.GetComponentsInChildren<LineRenderer>(true))
                    Object.DestroyImmediate(line);
                Transform visual = root.transform.Find("Animated Visual");
                if (visual == null)
                {
                    visual = new GameObject("Animated Visual").transform;
                    visual.SetParent(root.transform, false);
                }
                visual.localPosition = Vector3.zero;
                visual.localRotation = Quaternion.identity;
                visual.localScale = Vector3.one * visualScale;
                var renderer = visual.GetComponent<SpriteRenderer>();
                if (renderer == null) renderer = visual.gameObject.AddComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.color = Color.white;
                renderer.sortingOrder = order;
                var animator = visual.GetComponent<Animator>();
                if (animator == null) animator = visual.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.keepAnimatorStateOnDisable = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
