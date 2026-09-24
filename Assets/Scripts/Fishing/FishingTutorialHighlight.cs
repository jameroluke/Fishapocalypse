using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    /// <summary>Text-free, resolution-independent ring around an actual gameplay target.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FishingTutorialHighlight : MaskableGraphic
    {
        [SerializeField] private bool warning;
        [SerializeField, Min(1f)] private float lineWidth = 4f;
        [SerializeField, Min(0f)] private float pulseSpeed = 1.2f;
        [SerializeField] private Color fishColor = new Color(0.3f, 1f, 0.68f, 1f);
        [SerializeField] private Color warningColor = new Color(1f, 0.3f, 0.3f, 1f);

        public void SetWarning(bool value) { warning = value; SetVerticesDirty(); }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        private void Update() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.5f;
            Color tint = warning ? warningColor : fishColor;
            float pulse = Mathf.Repeat(Time.unscaledTime * pulseSpeed, 1f);
            Ring(mesh, radius * (1f + pulse * 0.2f), lineWidth * 0.6f,
                new Color(tint.r, tint.g, tint.b, (1f - pulse) * 0.4f));
            Ring(mesh, radius, lineWidth + 3f, new Color(0f, 0.08f, 0.1f, 0.85f));
            Ring(mesh, radius, lineWidth, tint);
            if (warning)
            {
                // A crossed circle communicates avoidance without relying on color alone.
                float offset = radius * 0.7f;
                Line(mesh, new Vector2(-offset, -offset), new Vector2(offset, offset), lineWidth, tint);
                Line(mesh, new Vector2(-offset, offset), new Vector2(offset, -offset), lineWidth, tint);
            }
        }

        private static void Ring(VertexHelper mesh, float radius, float width, Color tint)
        {
            const int segments = 80;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                float next = (i + 1) * Mathf.PI * 2f / segments;
                Vector2 start = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 end = new Vector2(Mathf.Cos(next), Mathf.Sin(next));
                int vertex = mesh.currentVertCount;
                mesh.AddVert(start * (radius - width * 0.5f), tint, Vector2.zero);
                mesh.AddVert(start * (radius + width * 0.5f), tint, Vector2.zero);
                mesh.AddVert(end * (radius + width * 0.5f), tint, Vector2.zero);
                mesh.AddVert(end * (radius - width * 0.5f), tint, Vector2.zero);
                mesh.AddTriangle(vertex, vertex + 1, vertex + 2);
                mesh.AddTriangle(vertex, vertex + 2, vertex + 3);
            }
        }

        private static void Line(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color tint)
        {
            Vector2 normal = new Vector2(-(end - start).y, (end - start).x).normalized * width * 0.5f;
            int vertex = mesh.currentVertCount;
            mesh.AddVert(start - normal, tint, Vector2.zero);
            mesh.AddVert(start + normal, tint, Vector2.zero);
            mesh.AddVert(end + normal, tint, Vector2.zero);
            mesh.AddVert(end - normal, tint, Vector2.zero);
            mesh.AddTriangle(vertex, vertex + 1, vertex + 2);
            mesh.AddTriangle(vertex, vertex + 2, vertex + 3);
        }
    }
}
