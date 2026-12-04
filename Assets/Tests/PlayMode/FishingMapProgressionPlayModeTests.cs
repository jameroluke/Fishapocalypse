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
    public sealed class FishingMapProgressionPlayModeTests
    {
        private const int FishReward = 17;
        private GameObject root;
        private FishingHookMotor motor;
        private FishingRunController run;
        private FishingAirborneShootoutController shootout;
        private FishingEconomyController economy;
        private FishingTestSaveStore store;
        private FishingSaveRepository repository;
        private IReadOnlyList<FishingMapDefinition> Maps => run.Config.Maps;

        [SetUp]
        public void SetUp()
        {
            var config = AssetDatabase.LoadAssetAtPath<FishingRunConfig>("Assets/Config/FishingRunConfig.asset");
            var catalog = AssetDatabase.LoadAssetAtPath<FishingEconomyCatalog>("Assets/Config/FishingEconomyCatalog.asset");
            Assert.That(config, Is.Not.Null);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(config.Maps.Count, Is.EqualTo(3), "Exercise the authored maps, not a test map catalog.");

            store = new FishingTestSaveStore();
            repository = new FishingSaveRepository(store, catalog);
            var gear = new FishingSaveData { lineDepthTier = 4, equippedWeaponId = catalog.DefaultWeaponId };
            gear.unlockedWeaponIds.Add(catalog.DefaultWeaponId);
            Assert.That(repository.TrySave(gear, out string error), Is.True, error);

            root = new GameObject("Map progression test");
            root.SetActive(false); // Inject the wallet before Awake can open the live save.
            economy = root.AddComponent<FishingEconomyController>();
            Assert.That(economy.Initialize(catalog, store), Is.True);
            Transform surface = Child("Surface").transform;
            surface.position = Vector3.up * 6f;
            motor = Child("Hook").AddComponent<FishingHookMotor>();
            motor.enabled = false; // Step the hook position, not time or private phase state.
            run = root.AddComponent<FishingRunController>();
            shootout = root.AddComponent<FishingAirborneShootoutController>();
            root.SetActive(true);
            run.Configure(config, motor, surface);
            shootout.Configure(run);
            run.RegisterResultsPresenter(); // Keep Results available without loading the scene HUD.
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator UpgradedLineStopsAtEachMapCapAndAbandoningTheReelDoesNotUnlock()
        {
            int[] depths = { 100, 200, 300 };
            for (int i = 0; i < depths.Length; i++)
            {
                // Grant access only to arrange the next depth case. The progression test earns every unlock.
                if (i > 0) Assert.That(economy.TryCompleteMap(Maps[i - 1], out string error), Is.True, error);
                var map = Maps[i];
                int cap = depths[i];
                int writes = store.CommitAttempts;
                Cast(map);
                Assert.That(map.MaxDepthMeters, Is.EqualTo(cap));
                Assert.That(run.EquippedLineDepth, Is.GreaterThan(cap));
                Assert.That(run.EffectiveMaxLineDepth, Is.EqualTo(cap));
                SetDepth(-2f);
                Assert.That(run.CurrentDepth, Is.Zero);
                SetDepth(cap - 0.5f);
                yield return null;
                Assert.That(run.Phase, Is.EqualTo(FishingPhase.Descending));
                Assert.That(run.CurrentDepth, Is.EqualTo(cap - 0.5f));
                SetDepth(cap + 2f);
                Assert.That(run.CurrentDepth, Is.EqualTo(cap), "The HUD value must clamp even before Update moves the hook.");
                yield return null;
                Assert.That(motor.Body.position.y, Is.EqualTo(run.SurfaceY - cap));
                Assert.That(run.Phase, Is.EqualTo(FishingPhase.Reeling));
                Assert.That(run.ReelReason, Is.EqualTo(FishingReelReason.MaxDepth));
                Assert.That(run.ReachedMapBottom, Is.True);
                SetDepth(cap / 2f);
                Assert.That(run.CurrentDepth, Is.EqualTo(cap / 2f));

                run.PrepareRun();
                Assert.That(run.CurrentDepth, Is.Zero);
                Assert.That(run.ReachedMapBottom, Is.False);
                Assert.That(run.FinalizedSummary, Is.Null);
                Assert.That(store.CommitAttempts, Is.EqualTo(writes), "Touching bottom and abandoning is not a completion.");
                AssertProgress(i);
            }
        }

        [UnityTest]
        public IEnumerator ResolvingTheCatchSavesEachMapBeforePayoutAndAllowsReplay()
        {
            AssertProgress(0);
            Assert.That(run.TrySelectMap(Maps[1]), Is.False);
            Assert.That(run.TrySelectMap(Maps[2]), Is.False);
            FishingSaveData savedAtResults = null;
            run.RunFinalized += _ => savedAtResults = repository.Load();
            int cleared = 0;
            foreach (int index in new[] { 0, 1, 2, 0 }) // Replay the first map after finishing the third.
            {
                var map = Maps[index];
                bool replay = index < cleared;
                int balance = economy.WalletBalance, writes = store.CommitAttempts;
                savedAtResults = null;
                Cast(map);
                var fish = CatchFish();
                yield return LaunchFromBottom();
                yield return null; // Let the live shootout observe the still-unresolved fish.
                Assert.That(fish.IsAirborne, Is.True);
                Assert.That(shootout.RemainingFishCount, Is.EqualTo(1));
                Assert.That(run.FinalizedSummary, Is.Null);
                Assert.That(savedAtResults, Is.Null);
                Assert.That(store.CommitAttempts, Is.EqualTo(writes));
                AssertProgress(cleared);

                Assert.That(shootout.TryShootCollectible(fish), Is.True);
                Assert.That(fish.IsEliminated, Is.True);
                var summary = AssertResults(true, FishReward);
                Assert.That(savedAtResults, Is.Not.Null);
                Assert.That(savedAtResults.completedMapIds, Does.Contain(map.Id));
                Assert.That(savedAtResults.walletBalance, Is.EqualTo(balance));
                Assert.That(store.CommitAttempts, Is.EqualTo(writes + (replay ? 0 : 1)), "Replay must not rewrite map progress.");
                if (!replay) cleared++;
                AssertProgress(cleared);
                Assert.That(economy.TrySettle(summary).Succeeded, Is.True);
                Assert.That(repository.Load().walletBalance, Is.EqualTo(balance + FishReward));
                run.PrepareRun();
            }
        }

        [UnityTest]
        public IEnumerator HardObstacleResultPaysForTheCatchButDoesNotUnlock()
        {
            Cast(Maps[0]);
            SetDepth(12f);
            var fish = CatchFish();
            Assert.That(run.HitHardObstacle(Child("Rock").AddComponent<FishingHardObstacle>()), Is.True);
            Assert.That(run.ReelReason, Is.EqualTo(FishingReelReason.HardObstacle));
            yield return ReelToSurface();
            Assert.That(shootout.TryShootCollectible(fish), Is.True);
            SettleEarlyResult(FishReward);
        }

        [UnityTest]
        public IEnumerator FullHookResultDoesNotUnlock()
        {
            Cast(Maps[0]);
            SetDepth(12f);
            for (int i = 0; i < run.EffectiveHookCapacity; i++) CatchFish();
            Assert.That(run.ReelReason, Is.EqualTo(FishingReelReason.HookCapacityReached));
            yield return ReelToSurface();
            Assert.That(shootout.RemainingFishCount, Is.EqualTo(run.EffectiveHookCapacity));
            // Cross the surface in both directions so the normal escape path resolves the whole catch.
            foreach (float height in new[] { 2f, -2f })
            {
                foreach (var fish in shootout.AirborneItems)
                {
                    var body = fish.AirborneBody;
                    body.constraints = RigidbodyConstraints2D.FreezeAll;
                    body.position = new Vector2(0f, run.SurfaceY + height);
                }
                yield return null;
            }
            SettleEarlyResult(0);
        }

        [UnityTest]
        public IEnumerator FailedMapWriteKeepsTheFinalizedHaulForRetry()
        {
            Cast(Maps[0]);
            var fish = CatchFish();
            yield return LaunchFromBottom();
            int writes = store.CommitAttempts;
            store.FailCommit = true;
            Assert.That(shootout.TryShootCollectible(fish), Is.True);
            var summary = AssertResults(true, FishReward);
            Assert.That(store.CommitAttempts, Is.EqualTo(writes + 1), "Finalization must attempt the map write itself.");
            Assert.That(run.TrySaveMapCompletion(out string error), Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(run.FinalizedSummary, Is.SameAs(summary));
            AssertProgress(0);

            store.FailCommit = false;
            int beforeRetry = store.CommitAttempts;
            Assert.That(run.TrySaveMapCompletion(out error), Is.True, error);
            Assert.That(run.TrySaveMapCompletion(out error), Is.True, error);
            Assert.That(store.CommitAttempts, Is.EqualTo(beforeRetry + 1), "Repeating the successful retry must not write again.");
            AssertProgress(1);
            Assert.That(repository.Load().walletBalance, Is.Zero, "Retrying map progress is not a payout.");
            Assert.That(economy.TrySettle(summary).Succeeded, Is.True);
            Assert.That(economy.TrySettle(summary).Failure, Is.EqualTo(FishingEconomyFailure.DuplicateTransaction));
            Assert.That(repository.Load().walletBalance, Is.EqualTo(FishReward));
        }

        private void Cast(FishingMapDefinition map)
        {
            Assert.That(run.TrySelectMap(map), Is.True, map.Id);
            Assert.That(run.ActiveMap, Is.SameAs(map));
            Assert.That(run.TryCast(), Is.True);
            Assert.That(run.CurrentDepth, Is.Zero);
        }

        private FishingCollectible CatchFish()
        {
            var fish = Child("Fish").AddComponent<FishingCollectible>();
            fish.Configure(FishingCollectibleKind.Fish, "Test fish", 1f);
            fish.ConfigureCombat(1, FishReward, 0);
            Assert.That(run.TryCollect(fish), Is.True);
            return fish;
        }

        private IEnumerator LaunchFromBottom()
        {
            SetDepth(run.ActiveMap.MaxDepthMeters);
            yield return null;
            Assert.That(run.ReachedMapBottom, Is.True);
            Assert.That(run.FinalizedSummary, Is.Null);
            yield return ReelToSurface();
        }

        private IEnumerator ReelToSurface()
        {
            Assert.That(run.Phase, Is.EqualTo(FishingPhase.Reeling));
            SetDepth(0f);
            yield return null;
            Assert.That(run.Phase, Is.EqualTo(FishingPhase.AirborneShootout));
        }

        private FishingRunSummary AssertResults(bool reachedBottom, int reward)
        {
            Assert.That(run.Phase, Is.EqualTo(FishingPhase.Results));
            Assert.That(run.ReachedMapBottom, Is.EqualTo(reachedBottom));
            var summary = run.FinalizedSummary;
            Assert.That(summary, Is.Not.Null);
            Assert.That(summary.MapId, Is.EqualTo(run.ActiveMap.Id));
            Assert.That(summary.ReachedMapBottom, Is.EqualTo(reachedBottom));
            Assert.That(summary.FinalBalance, Is.EqualTo(reward));
            return summary;
        }

        private void SettleEarlyResult(int reward)
        {
            var summary = AssertResults(false, reward);
            Assert.That(run.TrySaveMapCompletion(out string error), Is.True, error);
            Assert.That(economy.TrySettle(summary).Succeeded, Is.True);
            Assert.That(repository.Load().walletBalance, Is.EqualTo(reward));
            AssertProgress(0);
        }

        private void AssertProgress(int cleared)
        {
            var saved = repository.Load();
            Assert.That(saved.completedMapIds.Count, Is.EqualTo(cleared));
            for (int i = 0; i < Maps.Count; i++)
            {
                var map = Maps[i];
                Assert.That(saved.completedMapIds.Contains(map.Id), Is.EqualTo(i < cleared), map.Id);
                Assert.That(run.IsMapCompleted(map), Is.EqualTo(i < cleared), map.Id);
                Assert.That(run.IsMapUnlocked(map), Is.EqualTo(i <= cleared), map.Id);
            }
        }

        private void SetDepth(float meters) => motor.Body.position = new Vector2(0f, run.SurfaceY - meters);

        private GameObject Child(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            return child;
        }
    }
}
#endif
