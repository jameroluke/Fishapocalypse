using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public sealed class FishingTitleLogo : MonoBehaviour
    {
        [SerializeField] private FishingRunController runController;
        [SerializeField] private Image logo;
        [Header("Entrance")]
        [SerializeField, Min(0.1f)] private float entranceDuration = 0.8f;
        [SerializeField, Range(0.5f, 1f)] private float entranceScale = 0.86f;
        [Header("Idle Motion")]
        [SerializeField, Min(0f)] private float floatHeight = 6f;
        [SerializeField, Min(0.1f)] private float floatPeriod = 5.4f;
        [SerializeField, Range(0f, 3f)] private float tiltDegrees = 0.65f;
        [SerializeField, Range(0f, 0.1f)] private float breathingScale = 0.012f;
        [Header("Light Sweep")]
        [SerializeField, Min(0.1f)] private float shineInterval = 5f;
        [SerializeField, Min(0.1f)] private float shineDuration = 1.3f;
        [SerializeField, Range(0f, 1f)] private float shineStrength = 0.35f;
        [SerializeField, Range(0f, 0.3f)] private float glowStrength = 0.09f;

        private static readonly int ShinePosition = Shader.PropertyToID("_ShinePosition");
        private static readonly int ShineStrength = Shader.PropertyToID("_ShineStrength");
        private static readonly int GlowStrength = Shader.PropertyToID("_GlowStrength");
        private RectTransform rect;
        private CanvasGroup visibility;
        private Material originalMaterial;
        private Material animatedMaterial;
        private Vector2 restPosition;
        private Vector3 restScale;
        private Quaternion restRotation;
        private float age;
        private bool showing;

        private void OnEnable()
        {
            rect = (RectTransform)transform;
            visibility = GetComponent<CanvasGroup>();
            visibility.interactable = false;
            visibility.blocksRaycasts = false;
            restPosition = rect.anchoredPosition;
            restScale = rect.localScale;
            restRotation = rect.localRotation;
            if (logo != null)
            {
                logo.raycastTarget = false;
                originalMaterial = logo.material;
                animatedMaterial = new Material(originalMaterial) { name = "Title Logo (Runtime)" };
                logo.material = animatedMaterial;
            }
            if (runController != null) runController.PhaseChanged += OnPhaseChanged;
            OnPhaseChanged(runController != null ? runController.Phase : FishingPhase.PreDive);
        }

        private void OnPhaseChanged(FishingPhase phase)
        {
            bool next = phase == FishingPhase.PreDive;
            if (next && !showing) age = 0f;
            showing = next;
            visibility.alpha = 0f;
            if (showing) Animate();
        }

        private void Update()
        {
            if (!showing) return;
            age += Time.unscaledDeltaTime;
            Animate();
        }

        private void Animate()
        {
            float progress = Mathf.Clamp01(age / Mathf.Max(0.1f, entranceDuration));
            float t = progress - 1f;
            float pop = 1f + 2.70158f * t * t * t + 1.70158f * t * t;
            float wave = age * Mathf.PI * 2f / Mathf.Max(0.1f, floatPeriod);
            visibility.alpha = Mathf.SmoothStep(0f, 1f, progress);
            rect.anchoredPosition = restPosition + Vector2.up * (Mathf.Sin(wave) * floatHeight);
            rect.localRotation = restRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(wave * 0.7f) * tiltDegrees);
            rect.localScale = restScale * (Mathf.LerpUnclamped(entranceScale, 1f, pop) *
                (1f + Mathf.Sin(wave) * breathingScale));
            if (animatedMaterial == null) return;
            float cycle = Mathf.Repeat(Mathf.Max(0f, age - entranceDuration), Mathf.Max(shineInterval, shineDuration));
            float sweep = cycle / Mathf.Max(0.1f, shineDuration);
            animatedMaterial.SetFloat(ShinePosition, age >= entranceDuration && sweep <= 1f
                ? Mathf.Lerp(-0.3f, 1.6f, sweep) : -1f);
            animatedMaterial.SetFloat(ShineStrength, shineStrength);
            animatedMaterial.SetFloat(GlowStrength, glowStrength * (0.65f + 0.35f * Mathf.Sin(wave)));
        }

        private void OnDisable()
        {
            if (runController != null) runController.PhaseChanged -= OnPhaseChanged;
            if (rect != null)
            {
                rect.anchoredPosition = restPosition;
                rect.localScale = restScale;
                rect.localRotation = restRotation;
            }
            if (logo != null) logo.material = originalMaterial;
            if (animatedMaterial != null) Destroy(animatedMaterial);
            animatedMaterial = null;
            showing = false;
        }
    }
}
