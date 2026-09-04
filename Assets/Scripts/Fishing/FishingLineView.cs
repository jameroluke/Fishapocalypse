using UnityEngine;

namespace Fishapocalypse.Fishing
{
    [RequireComponent(typeof(LineRenderer))]
    public sealed class FishingLineView : MonoBehaviour
    {
        [SerializeField] private Transform lineOrigin;
        [SerializeField] private Transform hook;

        private LineRenderer lineRenderer;

        private void Awake()
        {
            lineRenderer = GetComponent<LineRenderer>();
            if (lineRenderer == null)
            {
                enabled = false;
                return;
            }

            lineRenderer.positionCount = 2;
            RefreshLine();
        }

        private void LateUpdate()
        {
            RefreshLine();
        }

        public void Configure(Transform origin, Transform hookTransform)
        {
            lineOrigin = origin;
            hook = hookTransform;
            RefreshLine();
        }

        private void RefreshLine()
        {
            if (lineOrigin == null || hook == null)
            {
                return;
            }

            if (lineRenderer == null)
            {
                lineRenderer = GetComponent<LineRenderer>();
                if (lineRenderer == null)
                {
                    return;
                }

                lineRenderer.positionCount = 2;
            }

            lineRenderer.SetPosition(0, lineOrigin.position);
            lineRenderer.SetPosition(1, hook.position);
        }
    }
}
