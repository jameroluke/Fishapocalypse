using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    public sealed class FishingPhase1Hud : MonoBehaviour
    {
        [SerializeField] private FishingRunController runController;
        [SerializeField] private Button castButton;
        [SerializeField] private CanvasGroup castPrompt;
        [SerializeField] private Text statusLabel;
        [SerializeField] private Text depthLabel;
        [SerializeField] private Text setupLabel;
        [SerializeField] private Text catchLabel;
        [SerializeField] private CanvasGroup steeringHint;
        [SerializeField] private CanvasGroup preDiveBanner;

        private void Awake()
        {
            if (castButton != null)
            {
                castButton.onClick.AddListener(OnCastButtonClicked);
            }
        }

        private void OnEnable()
        {
            if (runController != null)
            {
                runController.PhaseChanged += OnPhaseChanged;
                runController.CatchChanged += RefreshCatchLabel;
            }

            RefreshStaticLabels();
            RefreshPhase();
        }

        private void Update()
        {
            if (runController == null || runController.Config == null || depthLabel == null)
            {
                return;
            }

            depthLabel.text = $"DEPTH  {runController.CurrentDepth:0.0} m / {runController.Config.MaxLineDepth:0} m";
        }

        private void OnDisable()
        {
            if (runController != null)
            {
                runController.PhaseChanged -= OnPhaseChanged;
                runController.CatchChanged -= RefreshCatchLabel;
            }
        }

        private void OnDestroy()
        {
            if (castButton != null)
            {
                castButton.onClick.RemoveListener(OnCastButtonClicked);
            }
        }

        public void Configure(
            FishingRunController controller,
            Button button,
            CanvasGroup prompt,
            Text status,
            Text depth,
            Text setup,
            Text catches = null,
            CanvasGroup controlsHint = null,
            CanvasGroup introBanner = null)
        {
            if (runController != null)
            {
                runController.PhaseChanged -= OnPhaseChanged;
                runController.CatchChanged -= RefreshCatchLabel;
            }

            if (castButton != null)
            {
                castButton.onClick.RemoveListener(OnCastButtonClicked);
            }

            runController = controller;
            castButton = button;
            castPrompt = prompt;
            statusLabel = status;
            depthLabel = depth;
            setupLabel = setup;
            catchLabel = catches;
            steeringHint = controlsHint;
            preDiveBanner = introBanner;

            if (castButton != null)
            {
                castButton.onClick.AddListener(OnCastButtonClicked);
            }

            if (isActiveAndEnabled && runController != null)
            {
                runController.PhaseChanged += OnPhaseChanged;
                runController.CatchChanged += RefreshCatchLabel;
            }

            RefreshStaticLabels();
            RefreshCatchLabel();
            RefreshPhase();
        }

        private void OnCastButtonClicked()
        {
            runController?.TryCast();
        }

        private void OnPhaseChanged(FishingPhase phase)
        {
            RefreshPhase();
        }

private void RefreshPhase()
        {
            if (runController == null)
            {
                return;
            }

            bool isPreDive = runController.Phase == FishingPhase.PreDive;
            bool isDescending = runController.Phase == FishingPhase.Descending;
            bool isReeling = runController.Phase == FishingPhase.Reeling;
            bool isSurfaceLaunch = runController.Phase == FishingPhase.SurfaceLaunch;
            if (statusLabel != null)
            {
                if (isPreDive)
                {
                    statusLabel.text = "PRE-DIVE  /  READY";
                }
                else if (isDescending)
                {
                    statusLabel.text = "DESCENDING  /  STEER";
                }
                else if (isReeling)
                {
                    statusLabel.text = runController.ReelReason == FishingReelReason.HardObstacle
                        ? "REELING  /  LINE DAMAGED"
                        : "REELING  /  MAX DEPTH";
                }
                else if (isSurfaceLaunch)
                {
                    statusLabel.text = "SURFACE  /  LAUNCHING";
                }
                else
                {
                    statusLabel.text = "AIRBORNE  /  SHOOTOUT";
                }
            }

            if (castButton != null)
            {
                castButton.interactable = isPreDive;
            }

            if (castPrompt != null)
            {
                castPrompt.alpha = isPreDive ? 1f : 0f;
                castPrompt.interactable = isPreDive;
                castPrompt.blocksRaycasts = isPreDive;
            }

            if (steeringHint != null)
            {
                steeringHint.alpha = isDescending ? 1f : 0f;
            }

            if (preDiveBanner != null)
            {
                preDiveBanner.alpha = isPreDive ? 1f : 0f;
            }
        }

private void RefreshCatchLabel()
        {
            if (runController == null || runController.Config == null || catchLabel == null)
            {
                return;
            }

            catchLabel.text =
                $"GRAPPLE CATCH  {runController.CatchCount}/{runController.Config.HookCapacity}     " +
                $"HAZARDS  {runController.SoftHazardCount}     " +
                $"LOAD  {runController.TotalCaughtWeight:0.0}/{runController.Config.MaxLineWeight:0} kg";
        }

        private void RefreshStaticLabels()
        {
            if (runController == null || runController.Config == null || setupLabel == null)
            {
                return;
            }

            FishingRunConfig runConfig = runController.Config;
            setupLabel.text =
                $"MAX LINE  {runConfig.MaxLineDepth:0} m     " +
                $"LINE SPEED  {runConfig.LineSpeed:0.0} m/s     " +
                $"REEL  {runConfig.ReelSpeedMultiplier:0.0}x     " +
                $"HORIZONTAL  {runConfig.HorizontalSpeed:0.0} m/s     " +
                $"GRAPPLE CAPACITY  {runConfig.HookCapacity}";
        }
    }
}
