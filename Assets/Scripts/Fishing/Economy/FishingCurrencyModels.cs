using System;
using System.Collections.Generic;
using System.Globalization;

namespace Fishapocalypse.Fishing
{
    public enum FishingCurrencyTransactionReason
    {
        FishElimination,
        SoftHazardPenalty,
        RunSettlement,
        ShopPurchase
    }

    public enum FishingEconomyFailure
    {
        None,
        InvalidState,
        InvalidAmount,
        DuplicateTransaction,
        Overflow,
        InvalidMultiplier,
        UnknownProduct,
        AlreadyOwned,
        MissingPrerequisite,
        InsufficientFunds,
        SaveFailure,
        InvalidConfiguration
    }

    public enum FishingProductKind
    {
        LineDepth,
        HookCapacity,
        PistolDamage,
        PistolReloadTime,
        WeaponUnlock,
        ShotgunDamage,
        ShotgunSpread,
        ShotgunCapacity,
        ShotgunReloadTime,
        LaserDamage,
        LaserRadius,
        LaserFireInterval
    }

    public sealed class FishingCurrencyTransaction
    {
        public FishingCurrencyTransaction(
            FishingCurrencyTransactionReason reason,
            string referenceId,
            string sourceId,
            int requestedAmount,
            int appliedAmount,
            int resultingBalance,
            bool protectedPenalty = false)
        {
            Reason = reason;
            ReferenceId = referenceId ?? string.Empty;
            SourceId = sourceId ?? string.Empty;
            RequestedAmount = requestedAmount;
            AppliedAmount = appliedAmount;
            ResultingBalance = resultingBalance;
            WasProtected = protectedPenalty;
        }

        public FishingCurrencyTransactionReason Reason { get; }
        public string ReferenceId { get; }
        public string SourceId { get; }
        public int RequestedAmount { get; }
        public int AppliedAmount { get; }
        public int ResultingBalance { get; }
        public bool WasProtected { get; }
    }

    public readonly struct FishingRunTransactionResult
    {
        private FishingRunTransactionResult(
            bool succeeded,
            FishingEconomyFailure failure,
            string message,
            FishingCurrencyTransaction transaction)
        {
            Succeeded = succeeded;
            Failure = failure;
            Message = message ?? string.Empty;
            Transaction = transaction;
        }

        public bool Succeeded { get; }
        public FishingEconomyFailure Failure { get; }
        public string Message { get; }
        public FishingCurrencyTransaction Transaction { get; }

        public static FishingRunTransactionResult Success(FishingCurrencyTransaction transaction)
        {
            return new FishingRunTransactionResult(true, FishingEconomyFailure.None, string.Empty, transaction);
        }

        public static FishingRunTransactionResult Rejected(FishingEconomyFailure failure, string message)
        {
            return new FishingRunTransactionResult(false, failure, message, null);
        }
    }

    public sealed class FishingRunBalanceChangedEvent
    {
        public FishingRunBalanceChangedEvent(int balance, FishingCurrencyTransaction transaction)
        {
            Balance = balance;
            Transaction = transaction;
        }

        public int Balance { get; }
        public FishingCurrencyTransaction Transaction { get; }
    }

    public sealed class FishingRunSummary
    {
        internal FishingRunSummary(
            string runId,
            int earnedRewards,
            int hazardPenalties,
            int finalBalance,
            bool penaltyProtectionActive,
            IReadOnlyList<FishingCurrencyTransaction> transactions,
            string mapId,
            bool reachedMapBottom)
        {
            MapId = mapId;
            ReachedMapBottom = reachedMapBottom;
            RunId = runId;
            EarnedRewards = earnedRewards;
            HazardPenalties = hazardPenalties;
            FinalBalance = finalBalance;
            PenaltyProtectionActive = penaltyProtectionActive;
            FishingCurrencyTransaction[] copy = new FishingCurrencyTransaction[transactions.Count];
            for (int i = 0; i < transactions.Count; i++) copy[i] = transactions[i];
            Transactions = copy;
        }

        public string MapId { get; }
        public bool ReachedMapBottom { get; }
        public string RunId { get; }
        public int EarnedRewards { get; }
        public int HazardPenalties { get; }
        public int FinalBalance { get; }
        public bool PenaltyProtectionActive { get; }
        public IReadOnlyList<FishingCurrencyTransaction> Transactions { get; }
    }

    public readonly struct FishingSettlementResult
    {
        private FishingSettlementResult(
            bool succeeded,
            FishingEconomyFailure failure,
            string message,
            int basePayout,
            int multiplier,
            int settledPayout,
            int walletBalance)
        {
            Succeeded = succeeded;
            Failure = failure;
            Message = message ?? string.Empty;
            BasePayout = basePayout;
            Multiplier = multiplier;
            SettledPayout = settledPayout;
            WalletBalance = walletBalance;
        }

        public bool Succeeded { get; }
        public FishingEconomyFailure Failure { get; }
        public string Message { get; }
        public int BasePayout { get; }
        public int Multiplier { get; }
        public int SettledPayout { get; }
        public int WalletBalance { get; }

        public static FishingSettlementResult Success(int basePayout, int multiplier, int payout, int wallet)
        {
            return new FishingSettlementResult(true, FishingEconomyFailure.None, string.Empty,
                basePayout, multiplier, payout, wallet);
        }

        public static FishingSettlementResult Rejected(FishingEconomyFailure failure, string message, int wallet)
        {
            return new FishingSettlementResult(false, failure, message, 0, 1, 0, wallet);
        }
    }

    public readonly struct FishingPurchaseResult
    {
        private FishingPurchaseResult(
            bool succeeded,
            FishingEconomyFailure failure,
            string message,
            string productId,
            int price,
            int walletBalance)
        {
            Succeeded = succeeded;
            Failure = failure;
            Message = message ?? string.Empty;
            ProductId = productId ?? string.Empty;
            Price = price;
            WalletBalance = walletBalance;
        }

        public bool Succeeded { get; }
        public FishingEconomyFailure Failure { get; }
        public string Message { get; }
        public string ProductId { get; }
        public int Price { get; }
        public int WalletBalance { get; }

        public static FishingPurchaseResult Success(string productId, int price, int wallet)
        {
            return new FishingPurchaseResult(true, FishingEconomyFailure.None, string.Empty,
                productId, price, wallet);
        }

        public static FishingPurchaseResult Rejected(
            FishingEconomyFailure failure,
            string message,
            string productId,
            int wallet)
        {
            return new FishingPurchaseResult(false, failure, message, productId, 0, wallet);
        }
    }

    public readonly struct FishingRuntimeStats
    {
        public FishingRuntimeStats(float maxLineDepth, int hookCapacity, int pistolDamage, float reloadTime)
        {
            MaxLineDepth = maxLineDepth;
            HookCapacity = hookCapacity;
            PistolDamage = pistolDamage;
            PistolReloadTime = reloadTime;
        }

        public float MaxLineDepth { get; }
        public int HookCapacity { get; }
        public int PistolDamage { get; }
        public float PistolReloadTime { get; }
    }

    public static class FishingCurrencyFormatter
    {
        public static string Format(int amount)
        {
            return amount.ToString("N0", CultureInfo.InvariantCulture) + " FB";
        }

        public static string FormatSigned(int amount)
        {
            if (amount == 0) return "0 FB";
            long magnitude = Math.Abs((long)amount);
            return (amount > 0 ? "+" : "-") +
                magnitude.ToString("N0", CultureInfo.InvariantCulture) + " FB";
        }
    }
}
