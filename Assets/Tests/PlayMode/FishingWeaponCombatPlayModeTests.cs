#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingWeaponCombatPlayModeTests
    {
        private GameObject root;
        private FishingRunConfig config;
        private FishingEconomyController economy;
        private FishingRunController run;
        private FishingHookMotor motor;
        private FishingAirborneShootoutController shootout;
        private Camera camera;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            root = new GameObject("Weapon Combat Test Root");
            root.SetActive(false);
            config = ScriptableObject.CreateInstance<FishingRunConfig>();
            FishingEconomyCatalog catalog = AssetDatabase.LoadAssetAtPath<FishingEconomyCatalog>(
                "Assets/Config/FishingEconomyCatalog.asset");
            Assert.That(catalog, Is.Not.Null);
            var store = new MemorySaveStore();
            var repository = new FishingSaveRepository(store, catalog);
            Assert.That(repository.TrySave(new FishingSaveData
            {
                walletBalance = 100000,
                unlockedWeaponIds = new List<string> { "pistol", "shotgun", "laser" }
            }, out string saveError), Is.True, saveError);
            economy = root.AddComponent<FishingEconomyController>();
            Assert.That(economy.Initialize(catalog, store), Is.True);

            GameObject surface = Child("Surface");
            motor = Child("Hook").AddComponent<FishingHookMotor>();
            run = root.AddComponent<FishingRunController>();
            run.Configure(config, motor, surface.transform);
            camera = Child("Weapon Camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6f;
            camera.transform.position = new Vector3(0f, 5f, -10f);
            shootout = root.AddComponent<FishingAirborneShootoutController>();
            shootout.Configure(run, camera: camera);
            root.SetActive(true);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(root);
            Object.Destroy(config);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ShotgunSpreadHitsEachFishOnceAndExcludesTargetsOutsideSpread()
        {
            Assert.That(shootout.TryEquipWeapon("shotgun"), Is.True);
            FishingCollectible center = Fish("Center", duplicateCollider: true);
            FishingCollectible nearby = Fish("Nearby");
            FishingCollectible outside = Fish("Outside");
            yield return Launch(center, nearby, outside);
            Place(center, 0f);
            Place(nearby, 1f);
            Place(outside, 2.5f);
            Physics2D.SyncTransforms();

            Assert.That(shootout.TryShootScreenPosition(Aim), Is.True);

            Assert.That(center.CurrentHealth, Is.EqualTo(99), "Multiple colliders must not multiply damage.");
            Assert.That(nearby.CurrentHealth, Is.EqualTo(99), "A wide shot must damage adjacent fish.");
            Assert.That(outside.CurrentHealth, Is.EqualTo(100));
            Assert.That(shootout.CurrentRounds, Is.EqualTo(1), "One spread consumes one shell.");
        }

        [UnityTest]
        public IEnumerator ShotgunHasTwoShellsThenBlocksShotsUntilAutomaticReloadCompletes()
        {
            Assert.That(shootout.TryEquipWeapon("shotgun"), Is.True);
            FishingCollectible fish = Fish("Durable Fish");
            yield return Launch(fish);
            Assert.That(shootout.CurrentRounds, Is.EqualTo(2));
            Assert.That(shootout.TryShootCollectible(fish), Is.True);
            Assert.That(shootout.TryShootCollectible(fish), Is.True);
            Assert.That(shootout.CurrentRounds, Is.Zero);
            Assert.That(shootout.IsReloading, Is.True);
            Assert.That(shootout.TryShootCollectible(fish), Is.False);
            Assert.That(fish.CurrentHealth, Is.EqualTo(98));

            yield return new WaitForSeconds(shootout.EffectiveReloadDuration + 0.05f);
            yield return null;

            Assert.That(shootout.IsReloading, Is.False);
            Assert.That(shootout.CurrentRounds, Is.EqualTo(2));
            Assert.That(shootout.TryShootCollectible(fish), Is.True);
            Assert.That(fish.CurrentHealth, Is.EqualTo(97));
        }

        [UnityTest]
        public IEnumerator LaserDamagesSmallAreaOncePerIntervalWithoutReloading()
        {
            Assert.That(shootout.TryEquipWeapon("laser"), Is.True);
            FishingCollectible center = Fish("Center", duplicateCollider: true);
            FishingCollectible nearby = Fish("Nearby");
            FishingCollectible outside = Fish("Outside");
            yield return Launch(center, nearby, outside);
            Place(center, 0f);
            Place(nearby, 0.2f);
            Place(outside, 1f);
            Physics2D.SyncTransforms();

            Assert.That(shootout.TryShootScreenPosition(Aim), Is.True);
            Assert.That(shootout.TryShootScreenPosition(Aim), Is.False, "Laser ticks must be rate limited.");
            Assert.That(center.CurrentHealth, Is.EqualTo(99));
            Assert.That(nearby.CurrentHealth, Is.EqualTo(99));
            Assert.That(outside.CurrentHealth, Is.EqualTo(100));
            Assert.That(shootout.IsReloading, Is.False);

            yield return new WaitForSeconds(shootout.EffectiveFireInterval + 0.02f);
            Assert.That(shootout.TryShootScreenPosition(Aim), Is.True);
            Assert.That(center.CurrentHealth, Is.EqualTo(98));
            Assert.That(shootout.IsReloading, Is.False);
        }

        [UnityTest]
        public IEnumerator HoldingLaserFiresRepeatedlyAndReleaseStopsDamage()
        {
            Assert.That(shootout.TryEquipWeapon("laser"), Is.True);
            FishingCollectible fish = Fish("Laser Target");
            yield return Launch(fish);
            shootout.SetTriggerHeld(true, Aim);
            yield return new WaitForSeconds(shootout.EffectiveFireInterval * 2.5f);
            Assert.That(fish.CurrentHealth, Is.LessThanOrEqualTo(98));
            Assert.That(shootout.IsLaserFiring, Is.True);
            Assert.That(shootout.IsReloading, Is.False);

            shootout.SetTriggerHeld(false, Aim);
            int healthAtRelease = fish.CurrentHealth;
            yield return new WaitForSeconds(shootout.EffectiveFireInterval * 1.5f);
            Assert.That(fish.CurrentHealth, Is.EqualTo(healthAtRelease));
            Assert.That(shootout.IsLaserFiring, Is.False);
        }

        [UnityTest]
        public IEnumerator PreparingRunStopsHeldLaserAndWeaponSelectionIsLockedDuringCombat()
        {
            Assert.That(shootout.TryEquipWeapon("laser"), Is.True);
            FishingCollectible fish = Fish("Laser Target");
            yield return Launch(fish);
            Assert.That(shootout.TryEquipWeapon("shotgun"), Is.False);
            Assert.That(shootout.EquippedWeaponId, Is.EqualTo("laser"));
            shootout.SetTriggerHeld(true, Aim);
            run.PrepareRun();
            Assert.That(shootout.IsLaserFiring, Is.False);
            Assert.That(shootout.TryEquipWeapon("shotgun"), Is.True);
            Assert.That(shootout.TryEquipWeapon("unknown_weapon"), Is.False);
        }

        [UnityTest]
        public IEnumerator PistolKeepsSingleTargetShotsWhenFishAreAdjacent()
        {
            Assert.That(shootout.TryEquipWeapon("pistol"), Is.True);
            FishingCollectible center = Fish("Center");
            FishingCollectible nearby = Fish("Nearby");
            yield return Launch(center, nearby);
            Place(center, 0f);
            Place(nearby, 0.25f);
            Physics2D.SyncTransforms();
            Assert.That(shootout.TryShootScreenPosition(Aim), Is.True);
            Assert.That(center.CurrentHealth, Is.EqualTo(99));
            Assert.That(nearby.CurrentHealth, Is.EqualTo(100));
            Assert.That(shootout.CurrentRounds, Is.EqualTo(6));
        }

        [Test]
        public void ShotgunPurchasesIncreaseDamageSpreadAndCapacityAndReduceReloadTime()
        {
            Assert.That(shootout.TryEquipWeapon("shotgun"), Is.True);
            int damage = shootout.EffectiveDamage;
            float radius = shootout.EffectiveShotRadius;
            int capacity = shootout.EffectiveMagazineCapacity;
            float reload = shootout.EffectiveReloadDuration;
            Purchase("shotgun_damage_1");
            Purchase("shotgun_spread_1");
            Purchase("shotgun_capacity_1");
            Purchase("shotgun_reload_1");
            Assert.That(shootout.EffectiveDamage, Is.GreaterThan(damage));
            Assert.That(shootout.EffectiveShotRadius, Is.GreaterThan(radius));
            Assert.That(shootout.EffectiveMagazineCapacity, Is.GreaterThan(capacity));
            Assert.That(shootout.EffectiveReloadDuration, Is.LessThan(reload));
        }

        [Test]
        public void LaserPurchasesIncreaseDamageAndAreaAndSpeedUpContinuousFire()
        {
            Assert.That(shootout.TryEquipWeapon("laser"), Is.True);
            int damage = shootout.EffectiveDamage;
            float radius = shootout.EffectiveShotRadius;
            float interval = shootout.EffectiveFireInterval;
            Purchase("laser_damage_1");
            Purchase("laser_radius_1");
            Purchase("laser_fire_interval_1");
            Assert.That(shootout.EffectiveDamage, Is.GreaterThan(damage));
            Assert.That(shootout.EffectiveShotRadius, Is.GreaterThan(radius));
            Assert.That(shootout.EffectiveFireInterval, Is.LessThan(interval));
        }

        private Vector2 Aim => camera.WorldToScreenPoint(new Vector3(0f, 5f, 0f));

        private GameObject Child(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform);
            return child;
        }

        private FishingCollectible Fish(string name, bool duplicateCollider = false)
        {
            GameObject fishObject = Child(name);
            fishObject.AddComponent<CircleCollider2D>().radius = 0.05f;
            if (duplicateCollider) fishObject.AddComponent<BoxCollider2D>().size = Vector2.one * 0.1f;
            FishingCollectible fish = fishObject.AddComponent<FishingCollectible>();
            fish.Configure(FishingCollectibleKind.Fish, name, 1f);
            fish.ConfigureCombat(100, 0, 0);
            return fish;
        }

        private IEnumerator Launch(params FishingCollectible[] fish)
        {
            Assert.That(run.TryCast(), Is.True);
            foreach (FishingCollectible item in fish) Assert.That(run.TryCollect(item), Is.True);
            Assert.That(run.HitHardObstacle(Child("Launch Trigger").AddComponent<FishingHardObstacle>()), Is.True);
            motor.Body.position = new Vector2(0f, run.SurfaceY);
            yield return null;
            Assert.That(shootout.IsActive, Is.True);
            foreach (FishingCollectible item in fish) Place(item, 0f);
            Physics2D.SyncTransforms();
        }

        private static void Place(FishingCollectible fish, float x)
        {
            fish.AirborneBody.constraints = RigidbodyConstraints2D.FreezeAll;
            fish.AirborneBody.linearVelocity = Vector2.zero;
            fish.AirborneBody.angularVelocity = 0f;
            fish.AirborneBody.interpolation = RigidbodyInterpolation2D.None;
            fish.AirborneBody.position = new Vector2(x, 5f);
            fish.transform.position = new Vector3(x, 5f, 0f);
        }

        private void Purchase(string productId)
        {
            FishingPurchaseResult result = economy.TryPurchase(productId);
            Assert.That(result.Succeeded, Is.True, result.Message);
        }

        private sealed class MemorySaveStore : IFishingSaveStore
        {
            private string primary;
            public bool TryReadPrimary(out string snapshot)
            {
                snapshot = primary;
                return !string.IsNullOrEmpty(snapshot);
            }
            public bool TryReadBackup(out string snapshot) { snapshot = null; return false; }
            public void SetLastKnownGood(string snapshot) { }
            public bool TryCommit(string snapshot, out string error)
            {
                primary = snapshot;
                error = string.Empty;
                return true;
            }
        }
    }
}
#endif
