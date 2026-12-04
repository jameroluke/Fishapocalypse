using System;
using System.Collections.Generic;
using Fishapocalypse.Platform;
using UnityEngine;

namespace Fishapocalypse.Fishing
{
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public sealed class FishingEconomyController : MonoBehaviour
    {
        [SerializeField] private FishingEconomyCatalog catalog;
        [SerializeField] private string saveKeyPrefix = "Fishapocalypse.Fishing.Economy";

        private FishingWalletService wallet;

        public event Action<FishingCurrencyTransaction> TransactionCommitted;
        public event Action<int> WalletBalanceChanged;
        public event Action OwnershipChanged;

        public FishingEconomyCatalog Catalog => catalog;
        public bool IsReady => wallet != null;
        public int WalletBalance => wallet != null ? wallet.WalletBalance : 0;
        public string LastSettledRunId => wallet != null ? wallet.LastSettledRunId : string.Empty;
        public IReadOnlyList<FishingEconomyProduct> Products => catalog != null
            ? catalog.Products
            : Array.Empty<FishingEconomyProduct>();

#if UNITY_EDITOR
        // Real-scene PlayMode tests supply a disposable store before the serialized component awakens.
        // A test that reaches Results must never unlock a map in the developer's own save.
        public static IFishingSaveStore EditorSaveStoreOverride { get; set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEditorStore() => EditorSaveStoreOverride = null;
#endif
        private void Awake()
        {
            if (wallet != null) return;
#if UNITY_EDITOR
            if (EditorSaveStoreOverride != null)
            {
                Initialize(catalog, EditorSaveStoreOverride);
                return;
            }
#endif
            Initialize(catalog, new PlayerPrefsFishingSaveStore(saveKeyPrefix));
        }

        public bool Initialize(FishingEconomyCatalog economyCatalog, IFishingSaveStore saveStore)
        {
            if (wallet != null) return true;
            catalog = economyCatalog;
            string catalogError = "Catalog is missing.";
            if (catalog == null || !catalog.TryValidate(out catalogError))
            {
                Debug.LogError($"Fishing economy catalog is invalid: {catalogError}", this);
                return false;
            }

            try
            {
                FishingSaveRepository repository = new FishingSaveRepository(saveStore, catalog);
                wallet = new FishingWalletService(catalog, repository);
                wallet.TransactionCommitted += OnTransactionCommitted;

                wallet.WalletBalanceChanged += OnWalletBalanceChanged;
                wallet.OwnershipChanged += OnOwnershipChanged;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"Fishing economy failed to initialize: {exception.Message}", this);
                wallet = null;
                return false;
            }
        }

        public FishingRuntimeStats ResolveRuntimeStats(FishingRunConfig runConfig)
        {
            float maxDepth = runConfig != null ? runConfig.MaxLineDepth : 300f;
            int hookCapacity = runConfig != null ? runConfig.HookCapacity : 30;
            int pistolDamage = 1;
            float reloadTime = 1f;
            if (wallet != null)
            {
                if (catalog.TryGetTierEffect(FishingProductKind.LineDepth, wallet.LineDepthTier, out float depth))
                    maxDepth = depth;
                if (catalog.TryGetTierEffect(FishingProductKind.HookCapacity, wallet.HookCapacityTier, out float capacity))
                    hookCapacity = Mathf.Max(1, Mathf.RoundToInt(capacity));
                if (catalog.TryGetTierEffect(FishingProductKind.PistolDamage, wallet.PistolDamageTier, out float damage))
                    pistolDamage = Mathf.Max(1, Mathf.RoundToInt(damage));
                if (catalog.TryGetTierEffect(FishingProductKind.PistolReloadTime, wallet.PistolReloadTier, out float reload))
                    reloadTime = Mathf.Max(0.01f, reload);
            }
            return new FishingRuntimeStats(maxDepth, hookCapacity, pistolDamage, reloadTime);
        }

        public string EquippedWeaponId => wallet != null ? wallet.EquippedWeaponId : "pistol";
        public bool IsWeaponUnlocked(string weaponId) => wallet != null ? wallet.IsWeaponUnlocked(weaponId) : weaponId == "pistol";
        public bool TryEquipWeapon(string weaponId)
        {
            string previous = EquippedWeaponId;
            if (wallet == null || !wallet.TryEquipWeapon(weaponId)) return false;
            if (previous != weaponId) FishingPokiService.Measure("weapon", weaponId, "selected");
            return true;
        }
        public float ResolveWeaponEffect(FishingProductKind kind, float fallback)
        {
            return wallet != null && catalog.TryGetTierEffect(kind, wallet.GetOwnedTier(kind), out float value)
                ? value : fallback;
        }

        public bool IsMapCompleted(string id) => wallet != null && wallet.IsMapCompleted(id);
        public bool IsMapUnlocked(FishingMapDefinition map) => wallet != null && wallet.IsMapUnlocked(map);

        // Only the run knows whether its depth objective and finalization succeeded. Payout is settled separately.
        public bool TryCompleteMap(FishingMapDefinition map, out string error)
        {
            if (wallet != null) return wallet.TryCompleteMap(map, out error);
            error = "The Fish Bucks wallet is not ready.";
            return false;
        }

        public bool CanAfford(int price) => wallet != null && wallet.CanAfford(price);
        public bool IsProductOwned(FishingEconomyProduct product) => wallet != null && wallet.IsProductOwned(product);
        public bool HasPrerequisite(FishingEconomyProduct product) => wallet != null && wallet.HasPrerequisite(product);
        public int GetOwnedTier(FishingProductKind kind) => wallet != null ? wallet.GetOwnedTier(kind) : -1;

        public FishingSettlementResult TrySettle(FishingRunSummary summary, int payoutMultiplier = 1)
        {
            return wallet != null
                ? wallet.TrySettle(summary, payoutMultiplier)
                : FishingSettlementResult.Rejected(FishingEconomyFailure.InvalidState,
                    "The Fish Bucks wallet is not ready.", 0);
        }

        public FishingPurchaseResult TryPurchase(string productId)
        {
            return wallet != null
                ? wallet.TryPurchase(productId)
                : FishingPurchaseResult.Rejected(FishingEconomyFailure.InvalidState,
                    "The Fish Bucks wallet is not ready.", productId, 0);
        }

        private void OnDestroy()
        {
            if (wallet == null) return;
            wallet.TransactionCommitted -= OnTransactionCommitted;
            wallet.WalletBalanceChanged -= OnWalletBalanceChanged;
            wallet.OwnershipChanged -= OnOwnershipChanged;
        }

        private void OnWalletBalanceChanged(int balance) => WalletBalanceChanged?.Invoke(balance);
        private void OnOwnershipChanged() => OwnershipChanged?.Invoke();
    

        private void OnTransactionCommitted(FishingCurrencyTransaction transaction)
        {
            if (transaction.Reason == FishingCurrencyTransactionReason.ShopPurchase &&
                catalog.TryGetProduct(transaction.SourceId, out FishingEconomyProduct purchased))
            {
                FishingPokiService.Measure("shop-item", purchased.ProductId, "purchased");
                if (purchased.Kind == FishingProductKind.WeaponUnlock)
                    FishingPokiService.Measure("weapon", purchased.WeaponId, "unlocked");
            }
            else if (transaction.Reason == FishingCurrencyTransactionReason.RunSettlement)
            {
                FishingPokiService.Measure("economy", "settled-payout",
                    FishingPokiTelemetry.CurrencyBucket(transaction.AppliedAmount));
            }

            Debug.Log(
                $"Fish Bucks {transaction.Reason}: reference={transaction.ReferenceId}, " +
                $"source={transaction.SourceId}, requested={transaction.RequestedAmount}, " +
                $"applied={transaction.AppliedAmount}, balance={transaction.ResultingBalance}.",
                this);

            Action<FishingCurrencyTransaction> handlers = TransactionCommitted;
            if (handlers == null) return;
            foreach (Action<FishingCurrencyTransaction> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(transaction);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }
}
}
