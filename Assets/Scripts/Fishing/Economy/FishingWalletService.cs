using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fishapocalypse.Fishing
{
    [Serializable]
    public sealed class FishingSaveData
    {
        public int version = FishingEconomyCatalog.CurrentSaveVersion;
        public int walletBalance;
        public string lastSettledRunId = string.Empty;
        public int lineDepthTier;
        public int hookCapacityTier;
        public int pistolDamageTier;
        public int pistolReloadTier;
        public string equippedWeaponId = "pistol";
        public int shotgunDamageTier;
        public int shotgunSpreadTier;
        public int shotgunCapacityTier;
        public int shotgunReloadTier;
        public int laserDamageTier;
        public int laserRadiusTier;
        public int laserFireIntervalTier;
        public List<string> unlockedWeaponIds = new List<string>();
        public List<string> completedMapIds = new List<string>();

        public FishingSaveData Clone()
        {
            return new FishingSaveData
            {
                version = version,
                walletBalance = walletBalance,
                lastSettledRunId = lastSettledRunId ?? string.Empty,
                lineDepthTier = lineDepthTier,
                hookCapacityTier = hookCapacityTier,
                pistolDamageTier = pistolDamageTier,
                pistolReloadTier = pistolReloadTier,
                equippedWeaponId = equippedWeaponId,
                shotgunDamageTier = shotgunDamageTier,
                shotgunSpreadTier = shotgunSpreadTier,
                shotgunCapacityTier = shotgunCapacityTier,
                shotgunReloadTier = shotgunReloadTier,
                laserDamageTier = laserDamageTier,
                laserRadiusTier = laserRadiusTier,
                laserFireIntervalTier = laserFireIntervalTier,
                unlockedWeaponIds = unlockedWeaponIds == null
                    ? new List<string>()
                    : new List<string>(unlockedWeaponIds),
                completedMapIds = completedMapIds == null
                    ? new List<string>()
                    : new List<string>(completedMapIds)
            };
        }
    }

    [Serializable]
    internal sealed class FishingSaveEnvelope
    {
        public string payload;
        public string checksum;
    }

    public interface IFishingSaveStore
    {
        bool TryReadPrimary(out string snapshot);
        bool TryReadBackup(out string snapshot);
        void SetLastKnownGood(string snapshot);
        bool TryCommit(string snapshot, out string error);
    }

    public sealed class PlayerPrefsFishingSaveStore : IFishingSaveStore
    {
        private readonly string primaryKey;
        private readonly string backupKey;
        private string lastKnownGood = string.Empty;

        public PlayerPrefsFishingSaveStore(string keyPrefix)
        {
            string safePrefix = string.IsNullOrWhiteSpace(keyPrefix)
                ? "Fishapocalypse.Fishing.Economy"
                : keyPrefix;
            primaryKey = safePrefix + ".Primary";
            backupKey = safePrefix + ".Backup";
        }

        public bool TryReadPrimary(out string snapshot)
        {
            snapshot = PlayerPrefs.GetString(primaryKey, string.Empty);
            return !string.IsNullOrEmpty(snapshot);
        }

        public bool TryReadBackup(out string snapshot)
        {
            snapshot = PlayerPrefs.GetString(backupKey, string.Empty);
            return !string.IsNullOrEmpty(snapshot);
        }

        public void SetLastKnownGood(string snapshot)
        {
            lastKnownGood = snapshot ?? string.Empty;
        }

        public bool TryCommit(string snapshot, out string error)
        {
            if (string.IsNullOrEmpty(snapshot))
            {
                error = "Cannot commit an empty fishing save snapshot.";
                return false;
            }

            string previousPrimary = PlayerPrefs.GetString(primaryKey, string.Empty);
            string previousBackup = PlayerPrefs.GetString(backupKey, string.Empty);
            try
            {
                if (!string.IsNullOrEmpty(lastKnownGood))
                {
                    PlayerPrefs.SetString(backupKey, lastKnownGood);
                    PlayerPrefs.Save();
                }
                PlayerPrefs.SetString(primaryKey, snapshot);
                PlayerPrefs.Save();
                lastKnownGood = snapshot;
                error = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                try
                {
                    RestoreKey(primaryKey, previousPrimary);
                    RestoreKey(backupKey, previousBackup);
                    PlayerPrefs.Save();
                }
                catch (Exception restoreException)
                {
                    // An unavailable or full store can reject the rollback too. Still report a failed commit.
                    error += $" Restoring the previous fishing save also failed: {restoreException.Message}";
                }
                return false;
            }
        }

        private static void RestoreKey(string key, string value)
        {
            if (string.IsNullOrEmpty(value)) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetString(key, value);
        }
    }

    public sealed class FishingSaveRepository
    {
        private readonly IFishingSaveStore store;
        private readonly FishingEconomyCatalog catalog;

        public FishingSaveRepository(IFishingSaveStore store, FishingEconomyCatalog catalog)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        public FishingSaveData Load()
        {
            if (store.TryReadPrimary(out string primary) && TryDecode(primary, out FishingSaveData primaryData))
            {
                store.SetLastKnownGood(primary);
                return primaryData;
            }

            if (store.TryReadBackup(out string backup) && TryDecode(backup, out FishingSaveData backupData))
            {
                store.SetLastKnownGood(backup);
                Debug.LogWarning("Fishing economy primary save was missing or invalid; loaded the last-known-good backup.");
                return backupData;
            }

            FishingSaveData defaults = CreateDefaults();
            Debug.LogWarning("No valid fishing economy save was found; restored zero-balance defaults.");
            string encoded = Encode(defaults);
            store.SetLastKnownGood(encoded);
            if (!store.TryCommit(encoded, out string error))
                Debug.LogError($"Failed to persist recovered fishing economy defaults: {error}");
            return defaults;
        }

        public bool TrySave(FishingSaveData data, out string error)
        {
            if (!TryValidate(data, out error)) return false;
            return store.TryCommit(Encode(data), out error);
        }

        public bool TryValidate(FishingSaveData data, out string error)
        {
            if (data == null)
            {
                error = "Fishing save data is null.";
                return false;
            }
            if (data.version != FishingEconomyCatalog.CurrentSaveVersion || data.walletBalance < 0)
            {
                error = "Fishing save version or wallet balance is invalid.";
                return false;
            }
            if (!catalog.HasTier(FishingProductKind.LineDepth, data.lineDepthTier) ||
                !catalog.HasTier(FishingProductKind.HookCapacity, data.hookCapacityTier) ||
                !catalog.HasTier(FishingProductKind.PistolDamage, data.pistolDamageTier) ||
                !catalog.HasTier(FishingProductKind.PistolReloadTime, data.pistolReloadTier) ||
                !catalog.HasTier(FishingProductKind.ShotgunDamage, data.shotgunDamageTier) ||
                !catalog.HasTier(FishingProductKind.ShotgunSpread, data.shotgunSpreadTier) ||
                !catalog.HasTier(FishingProductKind.ShotgunCapacity, data.shotgunCapacityTier) ||
                !catalog.HasTier(FishingProductKind.ShotgunReloadTime, data.shotgunReloadTier) ||
                !catalog.HasTier(FishingProductKind.LaserDamage, data.laserDamageTier) ||
                !catalog.HasTier(FishingProductKind.LaserRadius, data.laserRadiusTier) ||
                !catalog.HasTier(FishingProductKind.LaserFireInterval, data.laserFireIntervalTier))
            {
                error = "Fishing save contains an unknown upgrade tier.";
                return false;
            }
            if (data.unlockedWeaponIds == null ||
                !data.unlockedWeaponIds.Contains(catalog.DefaultWeaponId))
            {
                error = "Fishing save is missing the default weapon unlock.";
                return false;
            }

            HashSet<string> weaponIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < data.unlockedWeaponIds.Count; i++)
            {
                string weaponId = data.unlockedWeaponIds[i];
                if (!catalog.IsKnownWeapon(weaponId) || !weaponIds.Add(weaponId))
                {
                    error = $"Fishing save contains an invalid weapon ID '{weaponId}'.";
                    return false;
                }
            }

            if (!weaponIds.Contains(data.equippedWeaponId ?? string.Empty))
            {
                error = "Fishing save equipped weapon is not unlocked.";
                return false;
            }
            if ((!weaponIds.Contains("shotgun") && (data.shotgunDamageTier > 0 || data.shotgunSpreadTier > 0 ||
                    data.shotgunCapacityTier > 0 || data.shotgunReloadTier > 0)) ||
                (!weaponIds.Contains("laser") && (data.laserDamageTier > 0 || data.laserRadiusTier > 0 ||
                    data.laserFireIntervalTier > 0)))
            {
                error = "Fishing save contains upgrades for a locked weapon.";
                return false;
            }
            if (data.completedMapIds == null)
            {
                error = "Fishing save is missing map progress.";
                return false;
            }
            HashSet<string> mapIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in data.completedMapIds)
            {
                if (string.IsNullOrWhiteSpace(id) || !mapIds.Add(id))
                {
                    error = $"Fishing save contains an empty or duplicate completed map ID '{id}'.";
                    return false;
                }
            }
            error = string.Empty;
            return true;
        }

        private FishingSaveData CreateDefaults()
        {
            FishingSaveData data = new FishingSaveData { equippedWeaponId = catalog.DefaultWeaponId };
            data.unlockedWeaponIds.Add(catalog.DefaultWeaponId);
            return data;
        }

        private bool TryDecode(string envelopeJson, out FishingSaveData data)
        {
            data = null;
            try
            {
                FishingSaveEnvelope envelope = JsonUtility.FromJson<FishingSaveEnvelope>(envelopeJson);
                if (envelope == null || string.IsNullOrEmpty(envelope.payload) ||
                    !string.Equals(envelope.checksum, ComputeChecksum(envelope.payload), StringComparison.Ordinal))
                    return false;

                FishingSaveData decoded = JsonUtility.FromJson<FishingSaveData>(envelope.payload);
                if (decoded == null || !TryMigrate(decoded, out FishingSaveData migrated)) return false;
                if (!TryValidate(migrated, out _)) return false;
                data = migrated;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private bool TryMigrate(FishingSaveData source, out FishingSaveData migrated)
        {
            migrated = null;
            if (source.version == FishingEconomyCatalog.CurrentSaveVersion)
            {
                migrated = source;
                return true;
            }
            if (source.version < 0 || source.version > FishingEconomyCatalog.CurrentSaveVersion)
            {
                Debug.LogWarning($"Fishing economy save version {source.version} has no compatible migration.");
                return false;
            }
            migrated = source.Clone();
            if (source.version < 2)
            {
                for (int i = 0; i < migrated.unlockedWeaponIds.Count; i++)
                    migrated.unlockedWeaponIds[i] = MigrateWeaponId(migrated.unlockedWeaponIds[i]);
                if (source.version == 0 && !migrated.unlockedWeaponIds.Contains(catalog.DefaultWeaponId))
                    migrated.unlockedWeaponIds.Insert(0, catalog.DefaultWeaponId);
                migrated.equippedWeaponId = string.IsNullOrEmpty(source.equippedWeaponId)
                    ? catalog.DefaultWeaponId : MigrateWeaponId(source.equippedWeaponId);
                migrated.version = 2;
            }
            if (migrated.version == 2)
            {
                // Earlier saves did not track maps. Gear and payouts are not completion evidence.
                migrated.completedMapIds.Clear();
                migrated.version = 3;
            }
            return migrated.version == FishingEconomyCatalog.CurrentSaveVersion;
        }

        private static string MigrateWeaponId(string weaponId)
        {
            if (weaponId == "revolver") return "shotgun";
            if (weaponId == "sniper") return "laser";
            return weaponId;
        }


        private static string Encode(FishingSaveData data)
        {
            string payload = JsonUtility.ToJson(data);
            FishingSaveEnvelope envelope = new FishingSaveEnvelope
            {
                payload = payload,
                checksum = ComputeChecksum(payload)
            };
            return JsonUtility.ToJson(envelope);
        }

        private static string ComputeChecksum(string value)
        {
            unchecked
            {
                uint hash = 2166136261;
                for (int i = 0; i < value.Length; i++)
                {
                    char character = value[i];
                    hash = (hash ^ (byte)character) * 16777619;
                    hash = (hash ^ (byte)(character >> 8)) * 16777619;
                }
                return hash.ToString("X8");
            }
        }
    }

    public sealed class FishingWalletService
    {
        private readonly FishingEconomyCatalog catalog;
        private readonly FishingSaveRepository repository;
        private readonly HashSet<string> settledRunIds = new HashSet<string>(StringComparer.Ordinal);
        private FishingSaveData state;

        public FishingWalletService(FishingEconomyCatalog catalog, FishingSaveRepository repository)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
            state = repository.Load();
            if (!string.IsNullOrEmpty(state.lastSettledRunId)) settledRunIds.Add(state.lastSettledRunId);
        }

        public event Action<FishingCurrencyTransaction> TransactionCommitted;
        public event Action<int> WalletBalanceChanged;
        public event Action OwnershipChanged;

        public string EquippedWeaponId => state.equippedWeaponId;
        public bool IsWeaponUnlocked(string weaponId) => !string.IsNullOrEmpty(weaponId) &&
            state.unlockedWeaponIds.Contains(weaponId);

        public bool TryEquipWeapon(string weaponId)
        {
            if (!IsWeaponUnlocked(weaponId)) return false;
            if (state.equippedWeaponId == weaponId) return true;
            FishingSaveData candidate = state.Clone();
            candidate.equippedWeaponId = weaponId;
            if (!repository.TrySave(candidate, out _)) return false;
            state = candidate;
            OwnershipChanged?.Invoke();
            return true;
        }

        public bool IsMapCompleted(string id) => !string.IsNullOrWhiteSpace(id) && state.completedMapIds.Contains(id);

        public bool IsMapUnlocked(FishingMapDefinition map)
        {
            return map != null && !string.IsNullOrWhiteSpace(map.Id) &&
                (string.IsNullOrEmpty(map.RequiredCompletedMapId) || IsMapCompleted(map.RequiredCompletedMapId) ||
                 IsMapCompleted(map.Id));
        }

        public bool TryCompleteMap(FishingMapDefinition map, out string error)
        {
            if (map == null || string.IsNullOrWhiteSpace(map.Id))
            {
                error = "A map with a stable ID is required.";
                return false;
            }
            if (IsMapCompleted(map.Id))
            {
                error = string.Empty;
                return true;
            }
            if (!IsMapUnlocked(map))
            {
                error = $"Complete the prerequisite map before {map.DisplayName}.";
                return false;
            }

            FishingSaveData candidate = state.Clone();
            candidate.completedMapIds.Add(map.Id);
            if (!repository.TrySave(candidate, out error)) return false;

            state = candidate;
            OwnershipChanged?.Invoke();
            return true;
        }

        public int WalletBalance => state.walletBalance;
        public string LastSettledRunId => state.lastSettledRunId;
        public int LineDepthTier => state.lineDepthTier;
        public int HookCapacityTier => state.hookCapacityTier;
        public int PistolDamageTier => state.pistolDamageTier;
        public int PistolReloadTier => state.pistolReloadTier;
        public IReadOnlyList<string> UnlockedWeaponIds => state.unlockedWeaponIds;

        public bool CanAfford(int price)
        {
            return price >= 0 && state.walletBalance >= price;
        }

        public bool IsProductOwned(FishingEconomyProduct product)
        {
            if (product == null) return false;
            switch (product.Kind)
            {
                case FishingProductKind.LineDepth: return state.lineDepthTier >= product.Tier;
                case FishingProductKind.HookCapacity: return state.hookCapacityTier >= product.Tier;
                case FishingProductKind.PistolDamage: return state.pistolDamageTier >= product.Tier;
                case FishingProductKind.PistolReloadTime: return state.pistolReloadTier >= product.Tier;
                case FishingProductKind.WeaponUnlock:
                    return state.unlockedWeaponIds.Contains(product.WeaponId);
                default: return GetOwnedTier(product.Kind) >= product.Tier;
            }
        }

        public bool HasPrerequisite(FishingEconomyProduct product)
        {
            if (product == null) return false;
            if (product.Kind != FishingProductKind.WeaponUnlock &&
                !string.IsNullOrEmpty(product.WeaponId) && !IsWeaponUnlocked(product.WeaponId)) return false;
            if (product.Kind != FishingProductKind.WeaponUnlock && product.Tier > 0 &&
                GetOwnedTier(product.Kind) != product.Tier - 1) return false;
            if (product.Tier == 0 && string.IsNullOrEmpty(product.PrerequisiteProductId)) return true;
            if (!string.IsNullOrEmpty(product.PrerequisiteProductId))
            {
                return catalog.TryGetProduct(product.PrerequisiteProductId, out FishingEconomyProduct prerequisite) &&
                    IsProductOwned(prerequisite);
            }
            if (product.Kind == FishingProductKind.WeaponUnlock) return false;
            return GetOwnedTier(product.Kind) == product.Tier - 1;
        }

        public FishingSettlementResult TrySettle(FishingRunSummary summary, int payoutMultiplier)
        {
            if (summary == null || string.IsNullOrWhiteSpace(summary.RunId) || summary.FinalBalance < 0)
                return RejectSettlement(FishingEconomyFailure.InvalidState, "A finalized run summary is required.");
            if (payoutMultiplier != 1 && payoutMultiplier != 2)
                return RejectSettlement(FishingEconomyFailure.InvalidMultiplier, "Payout multiplier must be 1 or 2.");
            if (settledRunIds.Contains(summary.RunId) ||
                string.Equals(state.lastSettledRunId, summary.RunId, StringComparison.Ordinal))
                return RejectSettlement(FishingEconomyFailure.DuplicateTransaction,
                    $"Run '{summary.RunId}' has already been settled.");

            int payout;
            int wallet;
            try
            {
                payout = checked(summary.FinalBalance * payoutMultiplier);
                wallet = checked(state.walletBalance + payout);
            }
            catch (OverflowException)
            {
                return RejectSettlement(FishingEconomyFailure.Overflow,
                    "Settlement would exceed the supported wallet range.");
            }

            FishingSaveData candidate = state.Clone();
            candidate.walletBalance = wallet;
            candidate.lastSettledRunId = summary.RunId;
            if (!repository.TrySave(candidate, out string error))
                return RejectSettlement(FishingEconomyFailure.SaveFailure, $"Settlement save failed: {error}");

            state = candidate;
            settledRunIds.Add(summary.RunId);
            PublishCommittedTransaction(new FishingCurrencyTransaction(
                FishingCurrencyTransactionReason.RunSettlement,
                summary.RunId,
                summary.RunId,
                payout,
                payout,
                state.walletBalance));
            WalletBalanceChanged?.Invoke(state.walletBalance);
            return FishingSettlementResult.Success(summary.FinalBalance, payoutMultiplier, payout, state.walletBalance);
        }

        public FishingPurchaseResult TryPurchase(string productId)
        {
            if (!catalog.TryGetProduct(productId, out FishingEconomyProduct product))
                return RejectPurchase(FishingEconomyFailure.UnknownProduct, "Unknown Harbor Shop product.", productId);
            if (IsProductOwned(product))
                return RejectPurchase(FishingEconomyFailure.AlreadyOwned, "This product is already owned.", productId);
            if (!HasPrerequisite(product))
                return RejectPurchase(FishingEconomyFailure.MissingPrerequisite,
                    "Purchase the previous item first.", productId);
            if (!CanAfford(product.Price))
                return RejectPurchase(FishingEconomyFailure.InsufficientFunds,
                    "Not enough Fish Bucks.", productId);

            FishingSaveData candidate = state.Clone();
            candidate.walletBalance -= product.Price;
            Grant(candidate, product);
            if (!repository.TrySave(candidate, out string error))
                return RejectPurchase(FishingEconomyFailure.SaveFailure,
                    $"Purchase save failed: {error}", productId);

            state = candidate;
            PublishCommittedTransaction(new FishingCurrencyTransaction(
                FishingCurrencyTransactionReason.ShopPurchase,
                product.ProductId,
                product.ProductId,
                -product.Price,
                -product.Price,
                state.walletBalance));
            WalletBalanceChanged?.Invoke(state.walletBalance);
            OwnershipChanged?.Invoke();
            return FishingPurchaseResult.Success(product.ProductId, product.Price, state.walletBalance);
        }

        public int GetOwnedTier(FishingProductKind kind)
        {
            switch (kind)
            {
                case FishingProductKind.LineDepth: return state.lineDepthTier;
                case FishingProductKind.HookCapacity: return state.hookCapacityTier;
                case FishingProductKind.PistolDamage: return state.pistolDamageTier;
                case FishingProductKind.PistolReloadTime: return state.pistolReloadTier;
                case FishingProductKind.ShotgunDamage: return state.shotgunDamageTier;
                case FishingProductKind.ShotgunSpread: return state.shotgunSpreadTier;
                case FishingProductKind.ShotgunCapacity: return state.shotgunCapacityTier;
                case FishingProductKind.ShotgunReloadTime: return state.shotgunReloadTier;
                case FishingProductKind.LaserDamage: return state.laserDamageTier;
                case FishingProductKind.LaserRadius: return state.laserRadiusTier;
                case FishingProductKind.LaserFireInterval: return state.laserFireIntervalTier;
                default: return -1;
            }
        }

        private static void Grant(FishingSaveData target, FishingEconomyProduct product)
        {
            switch (product.Kind)
            {
                case FishingProductKind.LineDepth: target.lineDepthTier = product.Tier; break;
                case FishingProductKind.HookCapacity: target.hookCapacityTier = product.Tier; break;
                case FishingProductKind.PistolDamage: target.pistolDamageTier = product.Tier; break;
                case FishingProductKind.PistolReloadTime: target.pistolReloadTier = product.Tier; break;
                case FishingProductKind.ShotgunDamage: target.shotgunDamageTier = product.Tier; break;
                case FishingProductKind.ShotgunSpread: target.shotgunSpreadTier = product.Tier; break;
                case FishingProductKind.ShotgunCapacity: target.shotgunCapacityTier = product.Tier; break;
                case FishingProductKind.ShotgunReloadTime: target.shotgunReloadTier = product.Tier; break;
                case FishingProductKind.LaserDamage: target.laserDamageTier = product.Tier; break;
                case FishingProductKind.LaserRadius: target.laserRadiusTier = product.Tier; break;
                case FishingProductKind.LaserFireInterval: target.laserFireIntervalTier = product.Tier; break;
                case FishingProductKind.WeaponUnlock: target.unlockedWeaponIds.Add(product.WeaponId); break;
            }
        }

        private FishingSettlementResult RejectSettlement(FishingEconomyFailure failure, string message)
        {
            return FishingSettlementResult.Rejected(failure, message, state.walletBalance);
        }

        private FishingPurchaseResult RejectPurchase(
            FishingEconomyFailure failure,
            string message,
            string productId)
        {
            return FishingPurchaseResult.Rejected(failure, message, productId, state.walletBalance);
        }
    

        private void PublishCommittedTransaction(FishingCurrencyTransaction transaction)
        {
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
                    Debug.LogException(exception);
                }
            }
        }
}
}
