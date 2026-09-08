#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingHarborShopTabsPlayModeTests
    {
        private GameObject root;
        private FishingEconomyController economy;
        private FishingHarborShopTabs tabs;
        private readonly Dictionary<string, FishingShopProductRow> rows = new Dictionary<string, FishingShopProductRow>();
        private readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();

        [SetUp]
        public void SetUp()
        {
            FishingEconomyCatalog catalog = AssetDatabase.LoadAssetAtPath<FishingEconomyCatalog>(
                "Assets/Config/FishingEconomyCatalog.asset");
            Assert.That(catalog, Is.Not.Null);
            var store = new MemoryStore();
            var repository = new FishingSaveRepository(store, catalog);
            Assert.That(repository.TrySave(new FishingSaveData
            {
                walletBalance = 100000,
                unlockedWeaponIds = new List<string> { "pistol" }
            }, out string error), Is.True, error);

            root = new GameObject("Harbor Shop Test", typeof(RectTransform));
            root.SetActive(false);
            economy = root.AddComponent<FishingEconomyController>();
            Assert.That(economy.Initialize(catalog, store), Is.True);
            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(root.transform, false);
            foreach (FishingEconomyProduct product in catalog.Products)
            {
                bool categoryAnchor = product.Kind != FishingProductKind.WeaponUnlock && product.Tier == 0;
                bool nonDefaultUnlock = product.Kind == FishingProductKind.WeaponUnlock &&
                    product.WeaponId != catalog.DefaultWeaponId;
                if (!categoryAnchor && !nonDefaultUnlock) continue;

                var rowObject = new GameObject(product.ProductId, typeof(RectTransform));
                rowObject.transform.SetParent(content, false);
                FishingShopProductRow row = rowObject.AddComponent<FishingShopProductRow>();
                SetField(row, "productId", product.ProductId);
                rows.Add(product.ProductId, row);
                // Include initially inactive cards to exercise serialized hidden categories.
                rowObject.SetActive(!product.ProductId.StartsWith("laser_"));
            }

            tabs = root.AddComponent<FishingHarborShopTabs>();
            SetField(tabs, "economyController", economy);
            SetField(tabs, "shopContent", content);
            foreach (string category in new[] { "hook", "pistol", "shotgun", "laser" })
            {
                var tabObject = new GameObject(category, typeof(RectTransform), typeof(Button));
                tabObject.transform.SetParent(root.transform, false);
                Button button = tabObject.GetComponent<Button>();
                buttons.Add(category, button);
                SetField(tabs, category + "Tab", button);
            }
            root.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            rows.Clear();
            buttons.Clear();
        }

        [Test]
        public void HookAndPistolTabsShowOnlyTheirOwnUpgrades()
        {
            Assert.That(tabs.ActiveTab, Is.EqualTo("hook"));
            AssertVisible(rows.Keys.Where(id => id.StartsWith("line_depth_") || id.StartsWith("hook_capacity_")));

            buttons["pistol"].onClick.Invoke();
            Assert.That(tabs.ActiveTab, Is.EqualTo("pistol"));
            AssertVisible(rows.Keys.Where(id => id.StartsWith("pistol_")));

            buttons["hook"].onClick.Invoke();
            AssertVisible(rows.Keys.Where(id => id.StartsWith("line_depth_") || id.StartsWith("hook_capacity_")));
        }

        [TestCase("shotgun")]
        [TestCase("laser")]
        public void LockedWeaponShowsOnlyItsUnlockAndPurchaseRevealsUpgradesImmediately(string weapon)
        {
            tabs.SelectTab(weapon);
            AssertVisible(new[] { "weapon_" + weapon });

            PurchaseWeaponUnlockWithPrerequisites(weapon);

            Assert.That(tabs.ActiveTab, Is.EqualTo(weapon));
            AssertVisible(rows.Keys.Where(id => id.StartsWith(weapon + "_")));
            Assert.That(rows["weapon_" + weapon].gameObject.activeSelf, Is.False);
        }

        [Test]
        public void SwitchingAndReopeningRestorePreviouslyHiddenCards()
        {
            PurchaseWeaponUnlockWithPrerequisites("laser");
            tabs.SelectTab("laser");
            string[] laserRows = rows.Keys.Where(id => id.StartsWith("laser_")).ToArray();
            Assert.That(laserRows.Length, Is.GreaterThan(0));
            AssertVisible(laserRows);

            tabs.SelectTab("pistol");
            root.SetActive(false);
            root.SetActive(true);
            tabs.SelectTab("laser");
            AssertVisible(laserRows);
        }

        [Test]
        public void UnlockWhileShopIsClosedIsReflectedWhenReopened()
        {
            tabs.SelectTab("shotgun");
            root.SetActive(false);
            Assert.That(economy.TryPurchase("weapon_shotgun").Succeeded, Is.True);
            root.SetActive(true);
            tabs.SelectTab("shotgun");
            AssertVisible(rows.Keys.Where(id => id.StartsWith("shotgun_")));
        }

        private void AssertVisible(IEnumerable<string> expected)
        {
            Assert.That(rows.Where(pair => pair.Value.gameObject.activeSelf).Select(pair => pair.Key),
                Is.EquivalentTo(expected));
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            field.SetValue(target, value);
        }

        private sealed class MemoryStore : IFishingSaveStore
        {
            private string primary;
            public bool TryReadPrimary(out string snapshot) { snapshot = primary; return snapshot != null; }
            public bool TryReadBackup(out string snapshot) { snapshot = null; return false; }
            public void SetLastKnownGood(string snapshot) { }
            public bool TryCommit(string snapshot, out string error)
            {
                primary = snapshot;
                error = string.Empty;
                return true;
            }
        }
    

        private void PurchaseWeaponUnlockWithPrerequisites(string weapon)
        {
            if (weapon == "laser" && !economy.IsWeaponUnlocked("shotgun"))
                Assert.That(economy.TryPurchase("weapon_shotgun").Succeeded, Is.True);

            Assert.That(economy.TryPurchase("weapon_" + weapon).Succeeded, Is.True);
        }
}
}
#endif
