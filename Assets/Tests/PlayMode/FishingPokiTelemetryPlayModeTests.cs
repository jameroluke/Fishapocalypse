#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Fishapocalypse.Fishing;
using Fishapocalypse.Platform;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingPokiTelemetryPlayModeTests
    {
        private GameObject root;
        private FishingRunConfig config;
        private readonly List<string> events = new List<string>();

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Poki Telemetry Test");
            config = ScriptableObject.CreateInstance<FishingRunConfig>();
            FishingPokiService.EventMeasured += Record;
        }

        [TearDown]
        public void TearDown()
        {
            FishingPokiService.EventMeasured -= Record;
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(config);
            events.Clear();
        }

        [Test]
        public void RejectedCastAndRepeatedResetDoNotDuplicateRunEvents()
        {
            FishingRunController run = CreateRun();
            Assert.That(events, Is.Empty, "Preparing a run is not starting gameplay.");
            Assert.That(run.TryCast(), Is.True);
            Assert.That(run.TryCast(), Is.False);
            run.PrepareRun();
            run.PrepareRun();
            CollectionAssert.AreEqual(new[]
            {
                "run:fishing:start", "stage:descent:start", "stage:descent:fail", "run:fishing:fail"
            }, events);
        }

        [Test]
        public void ObstacleFailsDescentButFinishedRunHasOnlyOneSuccessfulOutcome()
        {
            FishingRunController run = CreateRun();
            Assert.That(run.TryCast(), Is.True);
            FishingHardObstacle obstacle = root.AddComponent<FishingHardObstacle>();
            Assert.That(run.HitHardObstacle(obstacle), Is.True);
            Assert.That(run.HitHardObstacle(obstacle), Is.False);
            // The test hook is still at the surface, so the next normal controller update finishes reeling.
            Invoke(run, "Update");
            Assert.That(run.EnterAirborneShootout(), Is.True);
            run.FinalizeCurrentRun();
            run.FinalizeCurrentRun();
            run.PrepareRun();

            Assert.That(events.Count(e => e == "stage:descent:fail"), Is.EqualTo(1));
            Assert.That(events, Does.Not.Contain("stage:descent:complete"));
            Assert.That(events.Count(e => e == "stage:reeling:complete"), Is.EqualTo(1));
            Assert.That(events.Count(e => e == "stage:shootout:complete"), Is.EqualTo(1));
            Assert.That(events.Count(e => e == "run:fishing:complete"), Is.EqualTo(1));
            Assert.That(events, Does.Not.Contain("run:fishing:fail"));
            Assert.That(events, Does.Contain("run-outcome:payout:0"));
        }

        [Test]
        public void PurchasesAndSettlementsAreMeasuredOnlyAfterSuccessfulSave()
        {
            FishingEconomyController economy = CreateEconomy(out MemoryStore store);
            store.FailCommit = true;
            Assert.That(economy.TryPurchase("weapon_shotgun").Succeeded, Is.False);
            Assert.That(events, Is.Empty);
            store.FailCommit = false;
            Assert.That(economy.TryPurchase("weapon_shotgun").Succeeded, Is.True);
            Assert.That(economy.TryPurchase("weapon_shotgun").Succeeded, Is.False);
            Assert.That(events.Count(e => e == "shop-item:weapon_shotgun:purchased"), Is.EqualTo(1));
            Assert.That(events.Count(e => e == "weapon:shotgun:unlocked"), Is.EqualTo(1));

            var ledger = new FishingRunLedger("private-test-run-id");
            ledger.RewardFish("private-fish-id", "fish", 125);
            FishingRunSummary summary = ledger.FinalizeRun();
            store.FailCommit = true;
            Assert.That(economy.TrySettle(summary).Succeeded, Is.False);
            Assert.That(events.Any(e => e.StartsWith("economy:")), Is.False);
            store.FailCommit = false;
            Assert.That(economy.TrySettle(summary).Succeeded, Is.True);
            Assert.That(economy.TrySettle(summary).Succeeded, Is.False);
            Assert.That(events.Count(e => e == "economy:settled-payout:100-499"), Is.EqualTo(1));
            Assert.That(events.Any(e => e.Contains("private-")), Is.False);
        }

        [Test]
        public void HiddenShopRowsDoNotReportExposureAndRepeatedRefreshDoesNotDuplicateIt()
        {
            FishingEconomyController economy = CreateEconomy(out _);
            GameObject canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(root.transform);
            GameObject rowObject = new GameObject("Row", typeof(RectTransform));
            rowObject.transform.SetParent(canvasObject.transform);
            rowObject.SetActive(false);
            FishingShopProductRow row = rowObject.AddComponent<FishingShopProductRow>();
            Button button = rowObject.AddComponent<Button>();
            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(rowObject.transform);
            SetField(row, "productId", "weapon_shotgun");
            SetField(row, "purchaseButton", button);
            SetField(row, "label", labelObject.GetComponent<TextMeshProUGUI>());
            Assert.That(economy.Catalog.TryGetProduct("weapon_shotgun", out FishingEconomyProduct product), Is.True);
            Assert.That(row.Bind(economy, product, null), Is.True);
            Invoke(row, "LateUpdate");
            Assert.That(events, Is.Empty);
            rowObject.SetActive(true);
            root.SetActive(true);
            Invoke(row, "LateUpdate");
            row.Refresh();
            Invoke(row, "LateUpdate");
            Assert.That(events.Count(e => e == "shop-item:weapon_shotgun:visible"), Is.EqualTo(1));
            button.onClick.Invoke();
            Assert.That(events.Count(e => e == "shop-item:weapon_shotgun:interact"), Is.EqualTo(1));
            Assert.That(events.Count(e => e == "shop-item:weapon_shotgun:purchased"), Is.EqualTo(1));
        }

        private FishingRunController CreateRun()
        {
            GameObject hook = new GameObject("Hook");
            hook.transform.SetParent(root.transform);
            FishingHookMotor motor = hook.AddComponent<FishingHookMotor>();
            GameObject surface = new GameObject("Surface");
            surface.transform.SetParent(root.transform);
            FishingRunController run = root.AddComponent<FishingRunController>();
            run.Configure(config, motor, surface.transform);
            return run;
        }

        private FishingEconomyController CreateEconomy(out MemoryStore store)
        {
            root.SetActive(false);
            FishingEconomyCatalog catalog = AssetDatabase.LoadAssetAtPath<FishingEconomyCatalog>(
                "Assets/Config/FishingEconomyCatalog.asset");
            store = new MemoryStore();
            var repository = new FishingSaveRepository(store, catalog);
            Assert.That(repository.TrySave(new FishingSaveData
            {
                walletBalance = 100000,
                unlockedWeaponIds = new List<string> { "pistol" }
            }, out string error), Is.True, error);
            FishingEconomyController economy = root.AddComponent<FishingEconomyController>();
            Assert.That(economy.Initialize(catalog, store), Is.True);
            return economy;
        }

        private void Record(string category, string what, string action) => events.Add(category + ":" + what + ":" + action);
        private static void Invoke(object target, string method) => target.GetType()
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
        private static void SetField(object target, string name, object value) => target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private sealed class MemoryStore : IFishingSaveStore
        {
            public string Primary;
            public bool FailCommit;
            public bool TryReadPrimary(out string snapshot) { snapshot = Primary; return snapshot != null; }
            public bool TryReadBackup(out string snapshot) { snapshot = null; return false; }
            public void SetLastKnownGood(string snapshot) { }
            public bool TryCommit(string snapshot, out string error)
            {
                error = FailCommit ? "Simulated persistence failure" : string.Empty;
                if (FailCommit) return false;
                Primary = snapshot;
                return true;
            }
        }
    }
}
#endif
