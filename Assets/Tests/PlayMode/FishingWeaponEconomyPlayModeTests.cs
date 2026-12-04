#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEditor;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingWeaponEconomyPlayModeTests
    {
        // Frozen v2 envelope, including the original checksum. Do not generate it from FishingSaveData:
        // a real pre-map save has no completedMapIds field at all.
        private const string Version2Envelope =
            "{\"payload\":\"{\\\"version\\\":2,\\\"walletBalance\\\":12345,\\\"lastSettledRunId\\\":\\\"v2-run\\\"," +
            "\\\"lineDepthTier\\\":4,\\\"hookCapacityTier\\\":2,\\\"pistolDamageTier\\\":2,\\\"pistolReloadTier\\\":3," +
            "\\\"equippedWeaponId\\\":\\\"laser\\\",\\\"shotgunDamageTier\\\":1,\\\"shotgunSpreadTier\\\":2," +
            "\\\"shotgunCapacityTier\\\":3,\\\"shotgunReloadTier\\\":2,\\\"laserDamageTier\\\":3," +
            "\\\"laserRadiusTier\\\":1,\\\"laserFireIntervalTier\\\":2,\\\"unlockedWeaponIds\\\":[\\\"pistol\\\",\\\"shotgun\\\",\\\"laser\\\"]}\"," +
            "\"checksum\":\"F0717D55\"}";

        private FishingEconomyCatalog catalog;
        private FishingTestSaveStore store;
        private FishingSaveRepository repository;

        [SetUp]
        public void SetUp()
        {
            catalog = AssetDatabase.LoadAssetAtPath<FishingEconomyCatalog>("Assets/Config/FishingEconomyCatalog.asset");
            Assert.That(catalog.TryValidate(out string error), Is.True, error);
            store = new FishingTestSaveStore();
            repository = new FishingSaveRepository(store, catalog);
            Assert.That(repository.TrySave(new FishingSaveData
            {
                walletBalance = 100000,
                unlockedWeaponIds = new List<string> { "pistol" }
            }, out error), Is.True, error);
        }

        [Test]
        public void WeaponUnlockAndSequentialUpgradeAreBothRequired()
        {
            var wallet = new FishingWalletService(catalog, repository);
            Assert.That(wallet.TryPurchase("shotgun_damage_1").Failure, Is.EqualTo(FishingEconomyFailure.MissingPrerequisite));
            Assert.That(wallet.TryPurchase("weapon_shotgun").Succeeded, Is.True);
            Assert.That(wallet.TryPurchase("shotgun_damage_2").Failure, Is.EqualTo(FishingEconomyFailure.MissingPrerequisite));
            Assert.That(wallet.TryPurchase("shotgun_damage_1").Succeeded, Is.True);
            Assert.That(wallet.TryPurchase("shotgun_damage_2").Succeeded, Is.True);
            Assert.That(wallet.TryPurchase("shotgun_capacity_1").Succeeded, Is.True);
            Assert.That(wallet.GetOwnedTier(FishingProductKind.ShotgunDamage), Is.EqualTo(2));
            Assert.That(wallet.GetOwnedTier(FishingProductKind.ShotgunCapacity), Is.EqualTo(1));
            Assert.That(wallet.TryPurchase("laser_radius_1").Failure, Is.EqualTo(FishingEconomyFailure.MissingPrerequisite));
            Assert.That(wallet.TryPurchase("weapon_laser").Succeeded, Is.True);
            Assert.That(wallet.TryPurchase("laser_radius_1").Succeeded, Is.True);
        }

        [Test]
        public void SelectionAndAllUpgradesSurviveReload()
        {
            var wallet = new FishingWalletService(catalog, repository);
            Assert.That(wallet.TryEquipWeapon("laser"), Is.False);
            Assert.That(wallet.TryPurchase("weapon_shotgun").Succeeded, Is.True);
            Assert.That(wallet.TryPurchase("weapon_laser").Succeeded, Is.True);
            string[] prefixes = { "shotgun_damage", "shotgun_spread", "shotgun_capacity", "shotgun_reload",
                "laser_damage", "laser_radius", "laser_fire_interval" };
            foreach (string prefix in prefixes)
                for (int tier = 1; tier <= 3; tier++)
                    Assert.That(wallet.TryPurchase(prefix + "_" + tier).Succeeded, Is.True, prefix);
            Assert.That(wallet.TryEquipWeapon("laser"), Is.True);
            int balance = wallet.WalletBalance;
            var reloaded = new FishingWalletService(catalog, repository);
            Assert.That(reloaded.EquippedWeaponId, Is.EqualTo("laser"));
            Assert.That(reloaded.WalletBalance, Is.EqualTo(balance));
            for (int kind = (int)FishingProductKind.ShotgunDamage; kind <= (int)FishingProductKind.LaserFireInterval; kind++)
                Assert.That(reloaded.GetOwnedTier((FishingProductKind)kind), Is.EqualTo(3));
        }

        [Test]
        public void FailedSaveDoesNotEquipOrSpend()
        {
            var wallet = new FishingWalletService(catalog, repository);
            Assert.That(wallet.TryPurchase("weapon_shotgun").Succeeded, Is.True);
            int balance = wallet.WalletBalance;
            store.FailCommit = true;
            Assert.That(wallet.TryEquipWeapon("shotgun"), Is.False);
            Assert.That(wallet.EquippedWeaponId, Is.EqualTo("pistol"));
            Assert.That(wallet.TryPurchase("shotgun_capacity_1").Failure, Is.EqualTo(FishingEconomyFailure.SaveFailure));
            Assert.That(wallet.WalletBalance, Is.EqualTo(balance));
            Assert.That(wallet.GetOwnedTier(FishingProductKind.ShotgunCapacity), Is.Zero);
        }

        [TestCase(0, null, "pistol")]
        [TestCase(1, null, "pistol")]
        [TestCase(1, "sniper", "laser")]
        public void LegacyWeaponsMigrateWithoutLosingProgress(int version, string legacyEquipped, string expectedEquipped)
        {
            var oldSave = new FishingSaveData
            {
                version = version,
                walletBalance = 12345,
                lastSettledRunId = "old-run",
                pistolDamageTier = 2,
                equippedWeaponId = legacyEquipped,
                unlockedWeaponIds = version == 0 ? new List<string> { "revolver", "sniper" }
                    : new List<string> { "pistol", "revolver", "sniper" }
            };
            MethodInfo encode = typeof(FishingSaveRepository).GetMethod("Encode", BindingFlags.Static | BindingFlags.NonPublic);
            store.Primary = (string)encode.Invoke(null, new object[] { oldSave });
            FishingSaveData loaded = repository.Load();
            Assert.That(loaded.version, Is.EqualTo(FishingEconomyCatalog.CurrentSaveVersion));
            Assert.That(loaded.walletBalance, Is.EqualTo(12345));
            Assert.That(loaded.lastSettledRunId, Is.EqualTo("old-run"));
            Assert.That(loaded.pistolDamageTier, Is.EqualTo(2));
            Assert.That(loaded.unlockedWeaponIds, Is.EquivalentTo(new[] { "pistol", "shotgun", "laser" }));
            Assert.That(loaded.equippedWeaponId, Is.EqualTo(expectedEquipped));
            Assert.That(loaded.completedMapIds, Is.Empty);
            Assert.That(repository.TrySave(loaded, out string error), Is.True, error);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void V2EnvelopeMigratesFromPrimaryOrBackupWithoutLosingEconomy(bool fromBackup)
        {
            store.Primary = fromBackup ? "{\"payload\":\"{}\",\"checksum\":\"invalid\"}" : Version2Envelope;
            store.Backup = fromBackup ? Version2Envelope : null;
            FishingSaveData migrated = repository.Load();
            Assert.That(migrated.version, Is.EqualTo(3));
            Assert.That(migrated.completedMapIds, Is.Empty);
            Assert.That(repository.TrySave(migrated, out string error), Is.True, error);
            Assert.That(store.Backup, Is.EqualTo(Version2Envelope), "Keep the validated v2 snapshot as the backup.");

            FishingSaveData reloaded = repository.Load();
            Assert.That(reloaded.walletBalance, Is.EqualTo(12345));
            Assert.That(reloaded.lastSettledRunId, Is.EqualTo("v2-run"));
            Assert.That(reloaded.unlockedWeaponIds, Is.EqualTo(new[] { "pistol", "shotgun", "laser" }));
            Assert.That(reloaded.equippedWeaponId, Is.EqualTo("laser"));
            Assert.That(new[] { reloaded.lineDepthTier, reloaded.hookCapacityTier, reloaded.pistolDamageTier,
                reloaded.pistolReloadTier, reloaded.shotgunDamageTier, reloaded.shotgunSpreadTier,
                reloaded.shotgunCapacityTier, reloaded.shotgunReloadTier, reloaded.laserDamageTier,
                reloaded.laserRadiusTier, reloaded.laserFireIntervalTier },
                Is.EqualTo(new[] { 4, 2, 2, 3, 1, 2, 3, 2, 3, 1, 2 }));
            Assert.That(reloaded.completedMapIds, Is.Empty);
        }

        [Test]
        public void SaveRejectsLockedSelectionAndInvalidUpgradeTiers()
        {
            FishingSaveData data = repository.Load();
            data.equippedWeaponId = "laser";
            Assert.That(repository.TrySave(data, out _), Is.False);
            data.equippedWeaponId = "pistol";
            data.laserRadiusTier = 1;
            Assert.That(repository.TrySave(data, out _), Is.False);
            data.laserRadiusTier = -1;
            Assert.That(repository.TrySave(data, out _), Is.False);
            data.laserRadiusTier = 0;
            data.shotgunCapacityTier = 999;
            Assert.That(repository.TrySave(data, out _), Is.False);
        }

        [Test]
        public void MapsUnlockInOrderWithoutPayingOrWritingAgainOnReplay()
        {
            var newStore = new FishingTestSaveStore();
            var newRepository = new FishingSaveRepository(newStore, catalog);
            var wallet = new FishingWalletService(catalog, newRepository);
            IReadOnlyList<FishingMapDefinition> maps = LoadMaps();
            int writesBefore = newStore.CommitAttempts;
            int ownershipEvents = 0, currencyEvents = 0;
            wallet.OwnershipChanged += () => ownershipEvents++;
            wallet.TransactionCommitted += _ => currencyEvents++;
            wallet.WalletBalanceChanged += _ => currencyEvents++;

            Assert.That(wallet.IsMapUnlocked(null), Is.False);
            Assert.That(wallet.TryCompleteMap(null, out string error), Is.False);
            Assert.That(wallet.TryCompleteMap(maps[1], out error), Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(wallet.IsMapUnlocked(maps[2]), Is.False);
            Assert.That(newStore.CommitAttempts, Is.EqualTo(writesBefore));
            for (int i = 0; i < maps.Count; i++)
            {
                FishingMapDefinition map = maps[i];
                Assert.That(wallet.IsMapUnlocked(map), Is.True);
                Assert.That(wallet.IsMapCompleted(map.Id), Is.False);
                if (i + 1 < maps.Count) Assert.That(wallet.IsMapUnlocked(maps[i + 1]), Is.False);
                Assert.That(wallet.TryCompleteMap(map, out error), Is.True, error);
                Assert.That(wallet.IsMapCompleted(map.Id), Is.True);
                Assert.That(wallet.TryCompleteMap(map, out error), Is.True, error);
            }
            Assert.That(newStore.CommitAttempts, Is.EqualTo(writesBefore + maps.Count));
            Assert.That(ownershipEvents, Is.EqualTo(maps.Count));
            Assert.That(currencyEvents, Is.Zero);

            var reloaded = new FishingWalletService(catalog, newRepository);
            Assert.That(reloaded.WalletBalance, Is.Zero);
            foreach (FishingMapDefinition map in maps)
            {
                Assert.That(reloaded.IsMapCompleted(map.Id), Is.True);
                Assert.That(reloaded.IsMapUnlocked(map), Is.True);
            }
        }

        [Test]
        public void FailedCompletionPreservesBothSnapshotsAndPublishesOnlyAfterRetryCommits()
        {
            string previousBackup = store.Primary;
            store.Backup = previousBackup;
            store.Primary = Version2Envelope;
            var wallet = new FishingWalletService(catalog, repository);
            IReadOnlyList<FishingMapDefinition> maps = LoadMaps();
            FishingMapDefinition first = maps[0], second = maps[1];
            int ownershipEvents = 0;
            bool sawCommittedState = false;
            wallet.OwnershipChanged += () =>
            {
                ownershipEvents++;
                sawCommittedState = wallet.IsMapCompleted(first.Id) && repository.Load().completedMapIds.Contains(first.Id);
            };

            store.FailCommit = true;
            Assert.That(wallet.TryCompleteMap(first, out string error), Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(ownershipEvents, Is.Zero);
            Assert.That(wallet.IsMapCompleted(first.Id), Is.False);
            Assert.That(wallet.IsMapUnlocked(second), Is.False);
            Assert.That(store.Primary, Is.EqualTo(Version2Envelope));
            Assert.That(store.Backup, Is.EqualTo(previousBackup));
            Assert.That(new FishingWalletService(catalog, repository).IsMapUnlocked(second), Is.False);

            store.FailCommit = false;
            Assert.That(wallet.TryCompleteMap(first, out error), Is.True, error);
            Assert.That(ownershipEvents, Is.EqualTo(1));
            Assert.That(sawCommittedState, Is.True);
            Assert.That(store.Backup, Is.EqualTo(Version2Envelope));
            Assert.That(wallet.IsMapUnlocked(second), Is.True);
            Assert.That(wallet.WalletBalance, Is.EqualTo(12345));
        }

        [Test]
        public void RetryingCompletionBeforeSettlementPaysOnceAcrossReloads()
        {
            var wallet = new FishingWalletService(catalog, repository);
            FishingMapDefinition map = LoadMaps()[0];
            var ledger = new FishingRunLedger("map-run");
            ledger.RewardFish("catch", "fish", 125);
            FishingRunSummary summary = ledger.FinalizeRun();
            Assert.That(wallet.TryCompleteMap(map, out string error), Is.True, error);
            store.FailCommit = true;
            Assert.That(wallet.TrySettle(summary, 2).Failure, Is.EqualTo(FishingEconomyFailure.SaveFailure));

            var retry = new FishingWalletService(catalog, repository);
            int writesBefore = store.CommitAttempts;
            Assert.That(retry.TryCompleteMap(map, out error), Is.True, error);
            Assert.That(store.CommitAttempts, Is.EqualTo(writesBefore));
            Assert.That(retry.WalletBalance, Is.EqualTo(100000));
            store.FailCommit = false;
            Assert.That(retry.TrySettle(summary, 2).Succeeded, Is.True);

            var reloaded = new FishingWalletService(catalog, repository);
            Assert.That(reloaded.IsMapCompleted(map.Id), Is.True);
            Assert.That(reloaded.TrySettle(summary, 2).Failure, Is.EqualTo(FishingEconomyFailure.DuplicateTransaction));
            Assert.That(reloaded.LastSettledRunId, Is.EqualTo(summary.RunId));
            Assert.That(reloaded.WalletBalance, Is.EqualTo(100250));
        }

        private static IReadOnlyList<FishingMapDefinition> LoadMaps()
        {
            var config = AssetDatabase.LoadAssetAtPath<FishingRunConfig>("Assets/Config/FishingRunConfig.asset");
            Assert.That(config, Is.Not.Null);
            IReadOnlyList<FishingMapDefinition> maps = config.Maps;
            Assert.That(maps, Is.Not.Null);
            Assert.That(maps.Count, Is.EqualTo(3), "Use the three authored maps and their real prerequisites.");
            return maps;
        }

        [Test]
        public void SaveRejectsMissingBlankAndDuplicateCompletedIds()
        {
            FishingSaveData data = repository.Load();
            data.completedMapIds = null;
            Assert.That(repository.TrySave(data, out _), Is.False);
            data.completedMapIds = new List<string> { " " };
            Assert.That(repository.TrySave(data, out _), Is.False);
            data.completedMapIds = new List<string> { "level_01", "level_01" };
            Assert.That(repository.TrySave(data, out _), Is.False);
            Assert.That(repository.Load().completedMapIds, Is.Empty);
        }
    }
}
#endif
