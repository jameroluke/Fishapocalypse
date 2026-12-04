using UnityEngine;

namespace Fishapocalypse.Fishing
{
    [ExecuteAlways, DefaultExecutionOrder(1000)]
    [RequireComponent(typeof(MeshRenderer), typeof(MeshFilter))]
    public sealed class FishingLoopingBackground : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private FishingRunController runController;
        [SerializeField] private Transform surfaceAnchor;
        [SerializeField, Min(1f)] private float tileWidth = 12.4f;
        [Tooltip("Waterline height within the surface image, measured from its bottom.")]
        [SerializeField, Range(0f, 1f)] private float waterline = 0.795f;
        [SerializeField, Min(0.01f)] private float transitionHeight = 1.5f;
        [SerializeField, Min(0.1f)] private float cameraDistance = 20f;

        private static readonly int UnderwaterTintId = Shader.PropertyToID("_UnderwaterTint");
        private MeshRenderer backgroundRenderer;
        private MaterialPropertyBlock properties;

        private void LateUpdate()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null || !targetCamera.orthographic) return;
            if (backgroundRenderer == null) backgroundRenderer = GetComponent<MeshRenderer>();
            if (properties == null) properties = new MaterialPropertyBlock();

            float height = targetCamera.orthographicSize * 2f + 0.1f;
            transform.SetPositionAndRotation(
                targetCamera.transform.position + targetCamera.transform.forward * cameraDistance,
                targetCamera.transform.rotation);
            transform.localScale = new Vector3(height * targetCamera.aspect + 0.1f, height, 1f);
            Vector3 origin = surfaceAnchor != null ? surfaceAnchor.position : Vector3.zero;
            properties.SetVector("_Layout", new Vector4(origin.x, origin.y, Mathf.Max(1f, tileWidth), waterline));
            properties.SetFloat("_TransitionHeight", Mathf.Max(0.01f, transitionHeight));
            FishingMapDefinition map = runController != null ? runController.ActiveMap : null;
            properties.SetColor(UnderwaterTintId, map != null ? map.UnderwaterTint : Color.clear);
            backgroundRenderer.SetPropertyBlock(properties);
        }
    }
}
