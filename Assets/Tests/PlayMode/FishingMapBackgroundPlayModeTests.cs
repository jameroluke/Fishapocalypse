#if UNITY_EDITOR
using System.Collections.Generic;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingMapBackgroundPlayModeTests
    {
        // An odd height puts the middle scanline exactly at the camera's world Y.
        private const int Width = 90, Height = 161, Layer = 30;
        private const float Epsilon = 0.00025f; // Less than 1/40 of an art texel, even at the deepest join.

        [Test]
        public void SurfaceBlendsIntoContinuousMapWaterAndUngradedSky()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Requires a graphics device.");
            var art = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/FishingLoopingBackground.mat");
            var config = AssetDatabase.LoadAssetAtPath<FishingRunConfig>("Assets/Config/FishingRunConfig.asset");
            Assert.That(art.shader.name, Is.EqualTo("Fishapocalypse/Looping Background"));
            Assert.That(config.Maps.Count, Is.EqualTo(3));
            var previous = RenderTexture.active;
            GameObject view = null, quad = null;
            RenderTexture target = null;
            Texture2D readback = null;
            Material probe = null;
            try
            {
                view = new GameObject("Background probe camera");
                var camera = view.AddComponent<Camera>();
                camera.enabled = camera.allowHDR = camera.allowMSAA = false;
                camera.orthographic = true;
                camera.orthographicSize = 11f;
                camera.aspect = 9f / 16f;
                camera.cullingMask = 1 << Layer;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.magenta;
                target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                readback = new Texture2D(Width, Height, TextureFormat.RGBA32, false, true);
                var request = new RenderPipeline.StandardRequest { destination = target };
                Assert.That(RenderPipeline.SupportsRenderRequest(camera, request), Is.True, "Requires the project URP renderer.");
                var run = view.AddComponent<FishingRunController>();
                run.enabled = false; // Supply only ActiveMap; never initialize a run, economy or player save.
                var activeMap = typeof(FishingRunController).GetProperty(nameof(FishingRunController.ActiveMap));
                quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.layer = Layer;
                var renderer = quad.GetComponent<MeshRenderer>();
                var background = quad.AddComponent<FishingLoopingBackground>();
                using (var bindings = new SerializedObject(background))
                {
                    bindings.FindProperty("targetCamera").objectReferenceValue = camera;
                    bindings.FindProperty("runController").objectReferenceValue = run;
                    bindings.ApplyModifiedPropertiesWithoutUndo();
                }

                Color32[] Capture(float y)
                {
                    camera.transform.position = new Vector3(0f, y, -10f);
                    background.SendMessage("LateUpdate"); // Apply production framing and the active map's property block now.
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    RenderTexture.active = target;
                    readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                    var pixels = readback.GetPixels32();
                    int gap = System.Array.FindIndex(pixels, p => p.r > 248 && p.g < 6 && p.b > 248);
                    Assert.That(gap, Is.EqualTo(-1), $"Clear/error pixel ({gap % Width},{gap / Width}) at camera Y={y}.");
                    return pixels;
                }
                float WorldHeight(string slot)
                {
                    var texture = art.GetTexture(slot);
                    Assert.That(texture, Is.Not.Null, slot);
                    return art.GetVector("_Layout").z * texture.height / texture.width;
                }
                float surface = WorldHeight("_SurfaceTex"), bottom = -surface * art.GetVector("_Layout").w, top = bottom + surface;
                float waterPeriod = 0.92f * WorldHeight("_UnderwaterTex"), skyPeriod = 0.92f * WorldHeight("_SkyTex");
                float blend = Mathf.Min(art.GetFloat("_TransitionHeight"), surface * 0.2f);

                // Only the repeats change between these shots: their RGB contribution reveals the finite surface blend.
                renderer.sharedMaterial = probe = new Material(art);
                Color32[] MarkRepeats(float y, Texture marker)
                {
                    probe.SetTexture("_UnderwaterTex", marker);
                    probe.SetTexture("_SkyTex", marker);
                    return Capture(y);
                }
                foreach (int inward in new[] { 1, -1 })
                {
                    float mid = (inward > 0 ? bottom : top) + inward * blend * 0.5f;
                    var black = MarkRepeats(mid, Texture2D.blackTexture);
                    var white = MarkRepeats(mid, Texture2D.whiteTexture);
                    int shoulder = inward * Mathf.CeilToInt(blend * 0.5f * Height / (2f * camera.orthographicSize));
                    Assert.That(RowDelta(black, white, Height / 2 - shoulder), Is.GreaterThan(245), $"Outside surface at {mid}");
                    Assert.That(RowDelta(black, white), Is.InRange(50, 205), $"Expected a blend at {mid}");
                    Assert.That(RowDelta(black, white, Height / 2 + shoulder), Is.LessThanOrEqualTo(1), $"Inside surface at {mid}");
                }
                renderer.sharedMaterial = art;
                Color32[] AcrossSeam(float y)
                {
                    var below = Capture(y - Epsilon);
                    Assert.That(RowDelta(below, Capture(y + Epsilon)), Is.LessThanOrEqualTo(6), $"{run.ActiveMap?.Id ?? "Sky"} seam at Y={y}");
                    return below;
                }
                var sky = AcrossSeam(top + skyPeriod);
                var surfaceSky = Capture(0.5f);
                var waters = new List<Color32[]> { Capture(bottom - Epsilon) }; // Ungraded control.
                Assert.That(RowDelta(sky, Capture(top + skyPeriod * 0.5f)), Is.GreaterThan(3), "Sky must contain repeating art.");
                foreach (var map in config.Maps)
                {
                    activeMap.SetValue(run, map);
                    Assert.That(RowDelta(sky, Capture(top + skyPeriod - Epsilon)), Is.LessThanOrEqualTo(1), map.Id + " sky");
                    Assert.That(RowDelta(surfaceSky, Capture(0.5f)), Is.LessThanOrEqualTo(1), map.Id + " above waterline");
                    var water = AcrossSeam(bottom);
                    foreach (var other in waters) Assert.That(RowDelta(other, water), Is.GreaterThan(5), map.Id + " water grade");
                    waters.Add(water);
                    Assert.That(RowDelta(water, Capture(bottom - waterPeriod * 0.5f)), Is.GreaterThan(3), map.Id + " underwater detail");
                    for (int n = 1; bottom - n * waterPeriod >= -map.MaxDepthMeters; n++)
                        Assert.That(RowDelta(water, AcrossSeam(bottom - n * waterPeriod)), Is.LessThanOrEqualTo(4), $"{map.Id} repeat {n}");
                    Capture(-map.MaxDepthMeters); // Includes the viewport edges beyond the last join.
                }
            }
            finally
            {
                RenderTexture.active = previous;
                if (quad) Object.DestroyImmediate(quad);
                if (view) Object.DestroyImmediate(view);
                if (probe) Object.DestroyImmediate(probe);
                if (readback) Object.DestroyImmediate(readback);
                if (target) RenderTexture.ReleaseTemporary(target);
            }
        }

        private static int RowDelta(Color32[] a, Color32[] b, int row = Height / 2)
        {
            int worst = 0;
            for (int i = row * Width; i < (row + 1) * Width; i++)
                worst = Mathf.Max(worst, Mathf.Max(Mathf.Abs(a[i].r - b[i].r), Mathf.Max(Mathf.Abs(a[i].g - b[i].g), Mathf.Abs(a[i].b - b[i].b))));
            return worst;
        }
    }
}
#endif
