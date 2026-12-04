using System;
using System.Collections.Generic;
using Fishapocalypse.Platform;
using UnityEngine;

namespace Fishapocalypse.Fishing
{
    public sealed class FishingRunController : MonoBehaviour
    {
        [SerializeField] private FishingRunConfig config;
        [SerializeField] private FishingHookMotor hookMotor;
        [SerializeField] private Transform surfaceAnchor;
        [SerializeField] private Transform catchAnchor;
        [SerializeField] private FishingEconomyController economyController;

        [Header("Portrait Framing")]
        [SerializeField] private Camera worldCamera;
        [Tooltip("World-space margin kept between the playable horizontal boundary and each camera edge.")]
        [SerializeField, Min(0f)] private float horizontalViewportPadding = 0.5f;

        private bool isPrepared;
        private bool telemetryRunActive;
        private string telemetryStage;
        private float surfaceY;
        private int nextSourceOrdinal;
        private int resultsPresenterCount;
        private FishingRunLedger runLedger;
        private FishingRunSummary finalizedSummary;
        private FishingRuntimeStats runtimeStats;
        private float currentHorizontalLimit;
        private float lastCameraAspect = -1f;
        private readonly List<FishingCollectible> caughtItems = new List<FishingCollectible>();

        public event Action<FishingPhase> PhaseChanged;
        public event Action CatchChanged;
        public event Action<FishingReelReason> ReelRequested;
        public event Action SurfaceLaunchRequested;
        public event Action<int> RunCashChanged;
        public event Action<FishingRunBalanceChangedEvent> RunBalanceChanged;
        public event Action<FishingRunSummary> RunFinalized;
        public event Action RuntimeStatsChanged;
        public event Action MapSelectionRequested;

        public FishingMapDefinition ActiveMap { get; private set; }
        public bool ReachedMapBottom { get; private set; }
        public Camera WorldCamera => worldCamera;
        public float HookClearanceRadius => hookMotor != null ? hookMotor.CollisionRadius : 0f;

        public FishingRunConfig Config => config;
        public FishingEconomyController EconomyController => economyController;
        public float CurrentHorizontalLimit => currentHorizontalLimit > 0f
            ? currentHorizontalLimit
            : config != null ? config.HorizontalLimit : 0.5f;
        public FishingPhase Phase { get; private set; } = FishingPhase.PreDive;
        public int CatchCount { get; private set; }
        public int SoftHazardCount { get; private set; }
        public int RunCash => runLedger != null ? runLedger.CurrentBalance : 0;
        [Obsolete("Use FishingEconomyController.WalletBalance for persistent Fish Bucks.")]
        public int TotalCash => economyController != null ? economyController.WalletBalance : 0;
        public string CurrentRunId => runLedger != null ? runLedger.RunId : string.Empty;
        public FishingRunSummary FinalizedSummary => finalizedSummary;
        public bool PenaltyProtectionActive => runLedger != null && runLedger.PenaltyProtectionActive;
        public bool HasResultsPresenter => resultsPresenterCount > 0;
        public float EquippedLineDepth => runtimeStats.MaxLineDepth > 0f
            ? runtimeStats.MaxLineDepth
            : config != null ? config.MaxLineDepth : 0f;
        public float EffectiveMaxLineDepth => ActiveMap == null ? EquippedLineDepth :
            Mathf.Min(EquippedLineDepth, ActiveMap.MaxDepthMeters);
        public int EffectiveHookCapacity => runtimeStats.HookCapacity > 0
            ? runtimeStats.HookCapacity
            : config != null ? config.HookCapacity : 0;
        public int EffectivePistolDamage => runtimeStats.PistolDamage > 0 ? runtimeStats.PistolDamage : 1;
        public float EffectivePistolReloadTime => runtimeStats.PistolReloadTime > 0f
            ? runtimeStats.PistolReloadTime
            : 1f;
        public bool LineDamaged { get; private set; }
        public FishingReelReason ReelReason { get; private set; }
        public IReadOnlyList<FishingCollectible> CaughtItems => caughtItems;
        public float TotalCaughtWeight
        {
            get
            {
                float totalWeight = 0f;
                for (int i = 0; i < caughtItems.Count; i++)
                {
                    if (caughtItems[i] != null) totalWeight += caughtItems[i].Weight;
                }

                return totalWeight;
            }
        }
        public Vector2 HookPosition => hookMotor == null ? Vector2.zero : hookMotor.Body.position;
        public float CurrentDepth => hookMotor == null ? 0f : Mathf.Clamp(surfaceY - hookMotor.Body.position.y, 0f, EffectiveMaxLineDepth);
        public float SurfaceY => surfaceY;
        public bool CanCast => isPrepared && Phase == FishingPhase.PreDive && !FishingPokiService.InputBlocked;

        private void Awake()
        {
            if (economyController == null) economyController = GetComponent<FishingEconomyController>();
            if (HasDependencies()) PrepareRun();
        }

        private void OnEnable()
        {
            if (economyController != null) economyController.OwnershipChanged += OnEconomyOwnershipChanged;
        }

        private void OnDisable()
        {
            if (economyController != null) economyController.OwnershipChanged -= OnEconomyOwnershipChanged;
        }

        private void OnDestroy()
        {
            FinishTelemetryRun(false);
        }


private void Start()
        {
            if (isPrepared)
            {
                RefreshHorizontalLimitForViewport(true);
                return;
            }

            if (!HasDependencies())
            {
                Debug.LogError("FishingRunController requires a config, hook motor, and surface anchor.", this);
                enabled = false;
                return;
            }

            PrepareRun();
            RefreshHorizontalLimitForViewport(true);
        }

private void Update()
        {
            RefreshHorizontalLimitForViewport();
            if (FishingPokiService.InputBlocked) return;

            if (Phase == FishingPhase.Descending)
            {
                if (hookMotor.Body.position.y > surfaceY - EffectiveMaxLineDepth) return;

                hookMotor.ClampToDepth(surfaceY, EffectiveMaxLineDepth);
                ReachedMapBottom = ActiveMap != null && EffectiveMaxLineDepth >= ActiveMap.MaxDepthMeters;
                BeginReeling(FishingReelReason.MaxDepth);
                return;
            }

            if (Phase == FishingPhase.Reeling && hookMotor.HasReachedReelTarget)
            {
                hookMotor.CompleteReel();
                FinishTelemetryStage(true);
                Phase = FishingPhase.SurfaceLaunch;
                PhaseChanged?.Invoke(Phase);
                SurfaceLaunchRequested?.Invoke();
            }
        }

        public void Configure(
            FishingRunConfig runConfig,
            FishingHookMotor motor,
            Transform anchor,
            Transform itemAnchor = null)
        {
            config = runConfig;
            hookMotor = motor;
            surfaceAnchor = anchor;
            catchAnchor = itemAnchor != null ? itemAnchor : motor != null ? motor.transform : null;
            if (economyController == null) economyController = GetComponent<FishingEconomyController>();

            if (HasDependencies()) PrepareRun();
        }

        public void PrepareRun()
        {
            if (!HasDependencies())
                throw new InvalidOperationException("Cannot prepare a fishing run without all Phase 1 dependencies.");

            if (!config.TryValidateMaps(out string error))
            {
                isPrepared = false;
                throw new InvalidOperationException(error);
            }
            if (!config.ContainsMap(ActiveMap)) ActiveMap = config.Maps.Count > 0 ? config.Maps[0] : null;
            FinishTelemetryRun(false);
            if (runLedger != null && runLedger.IsMutable) runLedger.Abandon();
            surfaceY = surfaceAnchor.position.y;
            for (int i = 0; i < caughtItems.Count; i++)
            {
                if (caughtItems[i] != null) caughtItems[i].ResetCollection();
            }

            caughtItems.Clear();
            CatchCount = 0;
            SoftHazardCount = 0;
            LineDamaged = false;
            ReachedMapBottom = false;
            ReelReason = FishingReelReason.None;
            finalizedSummary = null;
            nextSourceOrdinal = 0;
            CaptureRuntimeStats();
            runLedger = new FishingRunLedger(Guid.NewGuid().ToString("N"));
            Phase = FishingPhase.PreDive;
            RefreshHorizontalLimitForViewport(true);
            hookMotor.HoldAtSurface(surfaceAnchor.position);
            isPrepared = true;
            CatchChanged?.Invoke();
            RuntimeStatsChanged?.Invoke();
            PublishRunBalance(null);
            PhaseChanged?.Invoke(Phase);
        }

        public bool TrySetPenaltyProtectionForCurrentRun(bool active)
        {
            return Phase == FishingPhase.PreDive && runLedger != null &&
                runLedger.TrySetPenaltyProtection(active);
        }

        public void RegisterResultsPresenter()
        {
            resultsPresenterCount++;
        }

        public void UnregisterResultsPresenter()
        {
            resultsPresenterCount = Mathf.Max(0, resultsPresenterCount - 1);
        }

        public bool IsMapCompleted(FishingMapDefinition map) => config != null && config.ContainsMap(map) &&
            economyController != null && economyController.IsMapCompleted(map.Id);

        public bool IsMapUnlocked(FishingMapDefinition map) => config != null && config.ContainsMap(map) &&
            (economyController != null ? economyController.IsMapUnlocked(map) : string.IsNullOrEmpty(map.RequiredCompletedMapId));

        public bool TrySelectMap(FishingMapDefinition map)
        {
            if (!CanCast || !IsMapUnlocked(map)) return false;
            ActiveMap = map;
            RuntimeStatsChanged?.Invoke();
            return true;
        }

        // Both the setup button and Fishing/Cast request the chooser. Only Play (or the
        // platform resuming that Play request) starts the selected dive.
        public void RequestCast()
        {
            if (!CanCast) return;
            if (config.Maps.Count == 0) TryCast();
            else MapSelectionRequested?.Invoke();
        }

        public bool TryCast()
        {
            if (!CanCast || (config.Maps.Count > 0 && !IsMapUnlocked(ActiveMap))) return false;
            if (FishingPokiService.TryDeferCast(this)) return false;

            CaptureRuntimeStats();
            RuntimeStatsChanged?.Invoke();
            Phase = FishingPhase.Descending;
            hookMotor.BeginDescent(config.LineSpeed, config.HorizontalSpeed, surfaceY - EffectiveMaxLineDepth);
            telemetryRunActive = true;
            FishingPokiService.Measure("run", "fishing", "start");
            StartTelemetryStage("descent");
            PhaseChanged?.Invoke(Phase);
            return true;
        }

        public bool SetSteering(float input)
        {
            if (FishingPokiService.InputBlocked || Phase != FishingPhase.Descending)
            {
                hookMotor?.SetSteering(0f);
                return false;
            }

            hookMotor.SetSteering(input);
            return true;
        }

        public bool TryCollect(FishingCollectible collectible)
        {
            if (Phase != FishingPhase.Descending || collectible == null || collectible.IsCaught) return false;
            if (collectible.Kind == FishingCollectibleKind.Fish && CatchCount >= EffectiveHookCapacity) return false;

            Transform attachment = catchAnchor != null ? catchAnchor : hookMotor.transform;
            if (!collectible.TryAttach(attachment, caughtItems.Count, config)) return false;

            nextSourceOrdinal++;
            collectible.AssignRunSourceId($"{CurrentRunId}:{nextSourceOrdinal}");
            caughtItems.Add(collectible);
            if (collectible.Kind == FishingCollectibleKind.Fish) CatchCount++;
            else SoftHazardCount++;

            CatchChanged?.Invoke();
            if (CatchCount >= EffectiveHookCapacity)
            {
                BeginReeling(FishingReelReason.HookCapacityReached);
            }
            return true;
        }

        public bool HitHardObstacle(FishingHardObstacle obstacle)
        {
            if (Phase != FishingPhase.Descending || obstacle == null) return false;

            LineDamaged = true;
            return BeginReeling(FishingReelReason.HardObstacle);
        }

        public bool EnterAirborneShootout()
        {
            if (Phase != FishingPhase.SurfaceLaunch) return false;

            Phase = FishingPhase.AirborneShootout;
            StartTelemetryStage("shootout");
            PhaseChanged?.Invoke(Phase);
            return true;
        }

        public FishingRunTransactionResult RewardEliminatedFish(FishingCollectible fish)
        {
            if (Phase != FishingPhase.AirborneShootout || fish == null ||
                fish.Kind != FishingCollectibleKind.Fish || !fish.IsEliminated ||
                !caughtItems.Contains(fish) || runLedger == null ||
                !fish.RunSourceId.StartsWith(CurrentRunId + ":", StringComparison.Ordinal))
            {
                return FishingRunTransactionResult.Rejected(
                    FishingEconomyFailure.InvalidState,
                    "Only an eliminated fish caught in the active airborne shootout can issue a reward.");
            }

            FishingRunTransactionResult result = runLedger.RewardFish(
                fish.RunSourceId,
                fish.ContentId,
                fish.FishReward);
            PublishTransaction(result);
            return result;
        }

        public FishingRunTransactionResult ApplySoftHazardPenalty(FishingCollectible hazard)
        {
            if (Phase != FishingPhase.AirborneShootout || hazard == null ||
                hazard.Kind != FishingCollectibleKind.SoftHazard || !hazard.IsAirborne ||
                !caughtItems.Contains(hazard) || runLedger == null ||
                !hazard.RunSourceId.StartsWith(CurrentRunId + ":", StringComparison.Ordinal))
            {
                return FishingRunTransactionResult.Rejected(
                    FishingEconomyFailure.InvalidState,
                    "Only a caught hazard in the active airborne shootout can issue a penalty.");
            }

            FishingRunTransactionResult result = runLedger.ApplySoftHazardPenalty(
                hazard.RunSourceId,
                hazard.ContentId,
                hazard.SoftHazardCashPenalty);
            PublishTransaction(result);
            return result;
        }

        public FishingRunSummary FinalizeCurrentRun()
        {
            if (runLedger == null)
                throw new InvalidOperationException("There is no active fishing run to finalize.");
            if (Phase != FishingPhase.AirborneShootout && finalizedSummary == null)
                throw new InvalidOperationException("Only an airborne shootout can be finalized.");

            if (finalizedSummary == null)
            {
                finalizedSummary = runLedger.FinalizeRun(ActiveMap?.Id, ReachedMapBottom);
                FinishTelemetryRun(true);
                FishingPokiService.Measure("run-outcome", "catch", FishingPokiTelemetry.CountBucket(CatchCount));
                FishingPokiService.Measure("run-outcome", "hazards", FishingPokiTelemetry.CountBucket(SoftHazardCount));
                FishingPokiService.Measure("run-outcome", "payout", FishingPokiTelemetry.CurrencyBucket(finalizedSummary.FinalBalance));
                Phase = FishingPhase.Results;
                if (!TrySaveMapCompletion(out string error))
                    Debug.LogWarning($"Map progress was not saved: {error}", this);
                PhaseChanged?.Invoke(Phase);
                RunFinalized?.Invoke(finalizedSummary);
            }
            return finalizedSummary;
        }

        // Finalization is the only completion boundary. A failed write can be retried
        // on Results without replaying the shootout or settling the payout twice.
        public bool TrySaveMapCompletion(out string error)
        {
            error = string.Empty;
            if (finalizedSummary == null || !finalizedSummary.ReachedMapBottom) return true;
            if (Phase != FishingPhase.Results || ActiveMap == null || ActiveMap.Id != finalizedSummary.MapId || economyController == null)
            {
                error = "No finalized map or player save is available.";
                return false;
            }
            return economyController.TryCompleteMap(ActiveMap, out error);
        }

        private bool BeginReeling(FishingReelReason reason)
        {
            if (Phase != FishingPhase.Descending) return false;

            ReelReason = reason;
            FinishTelemetryStage(reason != FishingReelReason.HardObstacle);
            FishingPokiService.Measure("run-outcome", "reel-reason",
                reason == FishingReelReason.HardObstacle ? "obstacle"
                : reason == FishingReelReason.HookCapacityReached ? "capacity" : "max-depth");
            StartTelemetryStage("reeling");
            hookMotor.BeginReel(config.ReelSpeed, new Vector2(surfaceAnchor.position.x, surfaceY), config.ReelCenterDuration);
            for (int i = 0; i < caughtItems.Count; i++) caughtItems[i]?.BeginReelPresentation();
            Phase = FishingPhase.Reeling;
            PhaseChanged?.Invoke(Phase);
            ReelRequested?.Invoke(reason);
            return true;
        }

        private void StartTelemetryStage(string stage)
        {
            telemetryStage = stage;
            FishingPokiService.Measure("stage", stage, "start");
        }

        private void FinishTelemetryStage(bool completed)
        {
            if (telemetryStage == null) return;
            string stage = telemetryStage;
            telemetryStage = null;
            FishingPokiService.Measure("stage", stage, completed ? "complete" : "fail");
        }

        private void FinishTelemetryRun(bool completed)
        {
            if (!telemetryRunActive) return;
            telemetryRunActive = false;
            FinishTelemetryStage(completed);
            FishingPokiService.Measure("run", "fishing", completed ? "complete" : "fail");
        }

private void RefreshHorizontalLimitForViewport(bool force = false)
        {
            if (!HasDependencies())
            {
                return;
            }

            float cameraAspect = worldCamera != null ? worldCamera.aspect : -1f;
            if (!force && Mathf.Approximately(lastCameraAspect, cameraAspect))
            {
                return;
            }

            currentHorizontalLimit = ResolveHorizontalLimit();
            hookMotor.SetHorizontalLimit(currentHorizontalLimit);
            lastCameraAspect = cameraAspect;
        }

        private float ResolveHorizontalLimit()
        {
            float configuredLimit = config.HorizontalLimit;
            if (worldCamera == null || !worldCamera.orthographic)
            {
                return configuredLimit;
            }

            float cameraDistance = Mathf.Abs(hookMotor.transform.position.z - worldCamera.transform.position.z);
            float leftEdge = worldCamera.ViewportToWorldPoint(
                new Vector3(0f, 0.5f, cameraDistance)).x;
            float rightEdge = worldCamera.ViewportToWorldPoint(
                new Vector3(1f, 0.5f, cameraDistance)).x;
            float viewportHalfWidth = Mathf.Abs(rightEdge - leftEdge) * 0.5f;
            float visibleLimit = Mathf.Max(0.5f, viewportHalfWidth - horizontalViewportPadding);
            return Mathf.Min(configuredLimit, visibleLimit);
        }

        private bool HasDependencies()
        {
            return config != null && hookMotor != null && surfaceAnchor != null;
        }

        private void PublishTransaction(FishingRunTransactionResult result)
        {
            if (!result.Succeeded)
            {
                Debug.LogError($"Fish Bucks transaction rejected ({result.Failure}): {result.Message}", this);
                return;
            }

            FishingCurrencyTransaction transaction = result.Transaction;
            Debug.Log(
                $"Fish Bucks {transaction.Reason}: reference={transaction.ReferenceId}, " +
                $"source={transaction.SourceId}, requested={transaction.RequestedAmount}, " +
                $"applied={transaction.AppliedAmount}, balance={transaction.ResultingBalance}.",
                this);
            PublishRunBalance(transaction);
        }

        private void PublishRunBalance(FishingCurrencyTransaction transaction)
        {
            int balance = RunCash;
            RunCashChanged?.Invoke(balance);
            RunBalanceChanged?.Invoke(new FishingRunBalanceChangedEvent(balance, transaction));
        }

        private void OnEconomyOwnershipChanged()
        {
            if (Phase != FishingPhase.PreDive) return;
            CaptureRuntimeStats();
            RuntimeStatsChanged?.Invoke();
        }

        private void CaptureRuntimeStats()
        {
            runtimeStats = economyController != null && economyController.IsReady
                ? economyController.ResolveRuntimeStats(config)
                : new FishingRuntimeStats(config.MaxLineDepth, config.HookCapacity, 1, 1f);
        }
}
}
