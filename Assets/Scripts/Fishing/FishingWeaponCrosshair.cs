using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    // A vector UI reticle: its ring previews the actual world-space area of the shot.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FishingWeaponCrosshair : MaskableGraphic
    {
        [SerializeField] private FishingAirborneShootoutController shootoutController;
        [SerializeField, Min(1f)] private float lineWidth = 2f;
        [SerializeField] private Color shotgunColor = new Color(1f, 0.77f, 0.3f);
        [SerializeField] private Color laserColor = new Color(0.25f, 0.95f, 1f);
        private float radius = 12f;
        private string weapon = "pistol";
        private float shotFlashRemaining;

        protected override void OnEnable()
        {
            base.OnEnable();
            if (shootoutController != null) shootoutController.ShotFired += OnShotFired;
        }

        protected override void OnDisable()
        {
            if (shootoutController != null) shootoutController.ShotFired -= OnShotFired;
            base.OnDisable();
        }

        private void OnShotFired() => shotFlashRemaining = 0.1f;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        private void LateUpdate()
        {
            if (shootoutController == null) return;
            shotFlashRemaining = Mathf.Max(0f, shotFlashRemaining - Time.unscaledDeltaTime);
            weapon = shootoutController.EquippedWeaponId;
            Camera camera = shootoutController.WorldCamera;
            radius = 12f;
            if (camera != null && weapon != "pistol")
            {
                Vector3 center = camera.WorldToScreenPoint(Vector3.zero);
                Vector3 edge = camera.WorldToScreenPoint(Vector3.right * shootoutController.EffectiveShotRadius);
                radius = Mathf.Abs(edge.x - center.x) / (canvas != null ? canvas.scaleFactor : 1f);
            }
            color = weapon == "shotgun" ? shotgunColor : weapon == "laser" ? laserColor : Color.white;
            if (weapon == "laser" && shootoutController.IsLaserFiring) color = Color.white;
            if (shotFlashRemaining > 0f) color = Color.white;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (weapon == "pistol")
            {
                AddLine(mesh, new Vector2(-12f, 0f), new Vector2(-4f, 0f));
                AddLine(mesh, new Vector2(4f, 0f), new Vector2(12f, 0f));
                AddLine(mesh, new Vector2(0f, -12f), new Vector2(0f, -4f));
                AddLine(mesh, new Vector2(0f, 4f), new Vector2(0f, 12f));
                return;
            }
            const int segments = 64;
            for (int i = 0; i < segments; i++)
            {
                // Shotgun uses a broken spread circle, laser a continuous area ring.
                if (weapon == "shotgun" && i % 16 < 3) continue;
                float a = i * Mathf.PI * 2f / segments;
                float b = (i + 1) * Mathf.PI * 2f / segments;
                AddLine(mesh, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                    new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius);
            }
            AddLine(mesh, new Vector2(-3f, 0f), new Vector2(3f, 0f));
            AddLine(mesh, new Vector2(0f, -3f), new Vector2(0f, 3f));
        }

        private void AddLine(VertexHelper mesh, Vector2 start, Vector2 end)
        {
            Vector2 normal = new Vector2(-(end - start).y, (end - start).x).normalized * lineWidth * 0.5f;
            int index = mesh.currentVertCount;
            mesh.AddVert(start - normal, color, Vector2.zero);
            mesh.AddVert(start + normal, color, Vector2.zero);
            mesh.AddVert(end + normal, color, Vector2.zero);
            mesh.AddVert(end - normal, color, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
