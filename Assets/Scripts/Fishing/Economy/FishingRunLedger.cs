using System;
using System.Collections.Generic;

namespace Fishapocalypse.Fishing
{
    public sealed class FishingRunLedger
    {
        private readonly List<FishingCurrencyTransaction> transactions =
            new List<FishingCurrencyTransaction>();
        private readonly HashSet<string> rewardedFishSources = new HashSet<string>(StringComparer.Ordinal);
        private FishingRunSummary finalizedSummary;
        private int earnedRewards;
        private int hazardPenalties;
        private bool abandoned;

        public FishingRunLedger(string runId, bool penaltyProtectionActive = false)
        {
            if (string.IsNullOrWhiteSpace(runId))
                throw new ArgumentException("A run ledger requires a stable run ID.", nameof(runId));

            RunId = runId;
            PenaltyProtectionActive = penaltyProtectionActive;
        }

        public string RunId { get; }
        public int CurrentBalance { get; private set; }
        public bool PenaltyProtectionActive { get; private set; }
        public bool IsFinalized => finalizedSummary != null;
        public bool IsAbandoned => abandoned;
        public bool IsMutable => !IsFinalized && !abandoned;
        public IReadOnlyList<FishingCurrencyTransaction> Transactions => transactions;

        public bool TrySetPenaltyProtection(bool active)
        {
            if (!IsMutable || transactions.Count != 0) return false;
            PenaltyProtectionActive = active;
            return true;
        }

        public FishingRunTransactionResult RewardFish(string sourceId, string contentId, int reward)
        {
            if (!IsMutable)
                return Reject(FishingEconomyFailure.InvalidState, "The run ledger is no longer mutable.");
            if (string.IsNullOrWhiteSpace(sourceId))
                return Reject(FishingEconomyFailure.InvalidState, "A fish reward requires a stable run source ID.");
            if (reward < 0)
                return Reject(FishingEconomyFailure.InvalidAmount, "Fish rewards cannot be negative.");
            if (rewardedFishSources.Contains(sourceId))
                return Reject(FishingEconomyFailure.DuplicateTransaction,
                    $"Fish source '{sourceId}' has already issued its reward.");

            int nextBalance;
            int nextRewardTotal;
            try
            {
                nextBalance = checked(CurrentBalance + reward);
                nextRewardTotal = checked(earnedRewards + reward);
            }
            catch (OverflowException)
            {
                return Reject(FishingEconomyFailure.Overflow, "The fish reward exceeds the supported balance range.");
            }

            rewardedFishSources.Add(sourceId);
            CurrentBalance = nextBalance;
            earnedRewards = nextRewardTotal;
            FishingCurrencyTransaction transaction = new FishingCurrencyTransaction(
                FishingCurrencyTransactionReason.FishElimination,
                contentId,
                sourceId,
                reward,
                reward,
                CurrentBalance);
            transactions.Add(transaction);
            return FishingRunTransactionResult.Success(transaction);
        }

        public FishingRunTransactionResult ApplySoftHazardPenalty(
            string sourceId,
            string contentId,
            int penalty)
        {
            if (!IsMutable)
                return Reject(FishingEconomyFailure.InvalidState, "The run ledger is no longer mutable.");
            if (string.IsNullOrWhiteSpace(sourceId))
                return Reject(FishingEconomyFailure.InvalidState, "A hazard penalty requires a stable run source ID.");
            if (penalty < 0)
                return Reject(FishingEconomyFailure.InvalidAmount, "Hazard penalties must be configured as positive values.");

            int deduction = PenaltyProtectionActive ? 0 : Math.Min(CurrentBalance, penalty);
            int requestedAmount = -penalty;
            int appliedAmount = -deduction;
            int nextPenaltyTotal;
            try
            {
                nextPenaltyTotal = checked(hazardPenalties + deduction);
            }
            catch (OverflowException)
            {
                return Reject(FishingEconomyFailure.Overflow, "The hazard penalty total exceeds the supported range.");
            }

            CurrentBalance -= deduction;
            hazardPenalties = nextPenaltyTotal;
            FishingCurrencyTransaction transaction = new FishingCurrencyTransaction(
                FishingCurrencyTransactionReason.SoftHazardPenalty,
                contentId,
                sourceId,
                requestedAmount,
                appliedAmount,
                CurrentBalance,
                PenaltyProtectionActive);
            transactions.Add(transaction);
            return FishingRunTransactionResult.Success(transaction);
        }

        public FishingRunSummary FinalizeRun(string mapId = null, bool reachedMapBottom = false)
        {
            if (abandoned)
                throw new InvalidOperationException("An abandoned run cannot be finalized.");

            if (finalizedSummary == null)
            {
                finalizedSummary = new FishingRunSummary(
                    RunId,
                    earnedRewards,
                    hazardPenalties,
                    Math.Max(0, CurrentBalance),
                    PenaltyProtectionActive,
                    transactions,
                    mapId,
                    reachedMapBottom);
            }

            return finalizedSummary;
        }

        public void Abandon()
        {
            if (IsFinalized) return;
            abandoned = true;
        }

        private static FishingRunTransactionResult Reject(FishingEconomyFailure failure, string message)
        {
            return FishingRunTransactionResult.Rejected(failure, message);
        }
    }
}
