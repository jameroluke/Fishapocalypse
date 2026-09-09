using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    public sealed class FishingPhase1Hud : MonoBehaviour
    {
        [SerializeField] private FishingRunController runController;
        [SerializeField] private Button castButton;
        [SerializeField] private CanvasGroup castPrompt;
        [SerializeField] private TextMeshProUGUI statusLabel;
        [SerializeField] private TextMeshProUGUI depthLabel;
        [SerializeField] private TextMeshProUGUI setupLabel;
        [SerializeField] private TextMeshProUGUI catchLabel;
        [SerializeField] private CanvasGroup steeringHint;
        [SerializeField] private CanvasGroup preDiveBanner;
        [SerializeField] private FishingAirborneShootoutController shootoutController;
        [SerializeField] private CanvasGroup shootoutHeightPanel;
        [SerializeField] private TextMeshProUGUI shootoutHeightLabel;

        private void Awake()
        {
            ResolveShootoutController();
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
                runController.RuntimeStatsChanged += OnRuntimeStatsChanged;
            }

            RefreshStaticLabels();
            RefreshPhase();
        }

        private void Update()
        {
            if (runController == null || runController.Config == null)
            {
                return;
            }

            if (depthLabel != null)
            {
                depthLabel.text = $"DEPTH  {runController.CurrentDepth:0.0} m / {runController.EffectiveMaxLineDepth:0} m";
            }
            RefreshShootoutHeight();
        }

        private void OnDisable()
        {
            if (runController != null)
            {
                runController.PhaseChanged -= OnPhaseChanged;
                runController.CatchChanged -= RefreshCatchLabel;
                runController.RuntimeStatsChanged -= OnRuntimeStatsChanged;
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
            TextMeshProUGUI status,
            TextMeshProUGUI depth,
            TextMeshProUGUI setup,
            TextMeshProUGUI catches = null,
            CanvasGroup controlsHint = null,
            CanvasGroup introBanner = null,
            FishingAirborneShootoutController shootout = null,
            TextMeshProUGUI shootoutHeight = null,
            CanvasGroup heightPanel = null)
        {
            if (runController != null)
            {
                runController.PhaseChanged -= OnPhaseChanged;
                runController.CatchChanged -= RefreshCatchLabel;
                runController.RuntimeStatsChanged -= OnRuntimeStatsChanged;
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
            shootoutController = shootout;
            shootoutHeightLabel = shootoutHeight;
            shootoutHeightPanel = heightPanel;
            ResolveShootoutController();

            if (castButton != null)
            {
                castButton.onClick.AddListener(OnCastButtonClicked);
            }

            if (isActiveAndEnabled && runController != null)
            {
                runController.PhaseChanged += OnPhaseChanged;
                runController.CatchChanged += RefreshCatchLabel;
                runController.RuntimeStatsChanged += OnRuntimeStatsChanged;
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

        private void OnRuntimeStatsChanged()
        {
            RefreshStaticLabels();
            RefreshCatchLabel();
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
            bool isResults = runController.Phase == FishingPhase.Results;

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
                        : runController.ReelReason == FishingReelReason.HookCapacityReached
                            ? "REELING  /  HOOK FULL"
                            : "REELING  /  MAX DEPTH";
                }
                else if (isSurfaceLaunch)
                {
                    statusLabel.text = "SURFACE  /  LAUNCHING";
                }
                else if (isResults)
                {
                    statusLabel.text = "RESULTS  /  FISH BUCKS";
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

            RefreshShootoutHeight();
        }

private void RefreshCatchLabel()
        {
            if (runController == null || runController.Config == null || catchLabel == null)
            {
                return;
            }

            catchLabel.text =
                $"GRAPPLE CATCH  {runController.CatchCount}/{runController.EffectiveHookCapacity}     " +
                $"HAZARDS  {runController.SoftHazardCount}\n" +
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
                $"MAX LINE  {runController.EffectiveMaxLineDepth:0} m     " +
                $"LINE SPEED  {runConfig.LineSpeed:0.0} m/s     " +
                $"REEL  {runConfig.ReelSpeedMultiplier:0.0}x\n" +
                $"HORIZONTAL  {runConfig.HorizontalSpeed:0.0} m/s     " +
                $"GRAPPLE CAPACITY  {runController.EffectiveHookCapacity}";
        }

        private void ResolveShootoutController()
        {
            if (shootoutController == null && runController != null)
            {
                shootoutController = runController.GetComponent<FishingAirborneShootoutController>();
            }
        }

        private void RefreshShootoutHeight()
        {
            if (shootoutHeightLabel == null || runController == null) return;
            bool isShootout = runController.Phase == FishingPhase.AirborneShootout;
            if (shootoutHeightPanel != null)
            {
                shootoutHeightPanel.alpha = isShootout ? 1f : 0f;
                shootoutHeightPanel.interactable = false;
                shootoutHeightPanel.blocksRaycasts = false;
            }
            else
            {
                shootoutHeightLabel.enabled = isShootout;
            }
            if (!isShootout) return;

            ResolveShootoutController();
            shootoutHeightLabel.text = shootoutController != null && shootoutController.CurrentTarget != null
                ? $"HEIGHT {shootoutController.CurrentTargetHeightMeters:0.0} m"
                : "HEIGHT -- m";
        }
    }
}
