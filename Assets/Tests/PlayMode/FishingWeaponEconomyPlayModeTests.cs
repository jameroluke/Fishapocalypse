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
        private FishingEconomyCatalog catalog;
        private MemoryStore store;
        private FishingSaveRepository repository;

        [SetUp]
        public void SetUp()
        {
            catalog = AssetDatabase.LoadAssetAtPath<FishingEconomyCatalog>("Assets/Config/FishingEconomyCatalog.asset");
            Assert.That(catalog.TryValidate(out string error), Is.True, error);
            store = new MemoryStore();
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

        [TestCase(0)]
        [TestCase(1)]
        public void LegacyWeaponsMigrateWithoutLosingProgress(int version)
        {
            var oldSave = new FishingSaveData
            {
                version = version,
                walletBalance = 12345,
                lastSettledRunId = "old-run",
                pistolDamageTier = 2,
                equippedWeaponId = null,
                unlockedWeaponIds = new List<string> { "pistol", "revolver", "sniper" }
            };
            MethodInfo encode = typeof(FishingSaveRepository).GetMethod("Encode", BindingFlags.Static | BindingFlags.NonPublic);
            store.Primary = (string)encode.Invoke(null, new object[] { oldSave });
            FishingSaveData loaded = repository.Load();
            Assert.That(loaded.version, Is.EqualTo(FishingEconomyCatalog.CurrentSaveVersion));
            Assert.That(loaded.walletBalance, Is.EqualTo(12345));
            Assert.That(loaded.lastSettledRunId, Is.EqualTo("old-run"));
            Assert.That(loaded.pistolDamageTier, Is.EqualTo(2));
            Assert.That(loaded.unlockedWeaponIds, Is.EquivalentTo(new[] { "pistol", "shotgun", "laser" }));
            Assert.That(loaded.equippedWeaponId, Is.EqualTo("pistol"));
            Assert.That(repository.TrySave(loaded, out string error), Is.True, error);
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

        private sealed class MemoryStore : IFishingSaveStore
        {
            public string Primary;
            public bool FailCommit;
            public bool TryReadPrimary(out string snapshot) { snapshot = Primary; return snapshot != null; }
            public bool TryReadBackup(out string snapshot) { snapshot = null; return false; }
            public void SetLastKnownGood(string snapshot) { }
            public bool TryCommit(string snapshot, out string error)
            {
                error = FailCommit ? "Test failure" : string.Empty;
                if (FailCommit) return false;
                Primary = snapshot;
                return true;
            }
        }
    }
}
#endif
