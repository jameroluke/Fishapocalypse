using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    public sealed class FishingHarborShopTabs : MonoBehaviour
    {
        [SerializeField] private FishingEconomyController economyController;
        [SerializeField] private RectTransform shopContent;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private Button hookTab;
        [SerializeField] private Button pistolTab;
        [SerializeField] private Button shotgunTab;
        [SerializeField] private Button laserTab;
        [SerializeField] private TextMeshProUGUI descriptionLabel;
        [SerializeField] private Color selectedColor = new Color(0.08f, 0.72f, 0.65f);
        [SerializeField] private Color unselectedColor = new Color(0.08f, 0.23f, 0.32f);

        private readonly List<FishingShopProductRow> rows = new List<FishingShopProductRow>();
        public string ActiveTab { get; private set; } = "hook";

        private void Awake()
        {
            hookTab?.onClick.AddListener(SelectHook);
            pistolTab?.onClick.AddListener(SelectPistol);
            shotgunTab?.onClick.AddListener(SelectShotgun);
            laserTab?.onClick.AddListener(SelectLaser);
        }

        private void OnEnable()
        {
            rows.Clear();
            if (shopContent != null) shopContent.GetComponentsInChildren(true, rows);
            if (economyController != null) economyController.OwnershipChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (economyController != null) economyController.OwnershipChanged -= Refresh;
        }

        private void OnDestroy()
        {
            hookTab?.onClick.RemoveListener(SelectHook);
            pistolTab?.onClick.RemoveListener(SelectPistol);
            shotgunTab?.onClick.RemoveListener(SelectShotgun);
            laserTab?.onClick.RemoveListener(SelectLaser);
        }

        public void SelectTab(string tab)
        {
            if (tab != "hook" && tab != "pistol" && tab != "shotgun" && tab != "laser") return;
            ActiveTab = tab;
            Refresh();
        }

        private void SelectHook() => SelectTab("hook");
        private void SelectPistol() => SelectTab("pistol");
        private void SelectShotgun() => SelectTab("shotgun");
        private void SelectLaser() => SelectTab("laser");

        private void Refresh()
        {
            if (economyController == null || economyController.Catalog == null) return;
            bool unlocked = ActiveTab == "hook" || economyController.IsWeaponUnlocked(ActiveTab);
            foreach (FishingShopProductRow row in rows)
            {
                if (row == null) continue;
                bool visible = false;
                if (economyController.Catalog.TryGetProduct(row.ProductId, out FishingEconomyProduct product) &&
                    Category(product) == ActiveTab)
                {
                    visible = product.Kind == FishingProductKind.WeaponUnlock
                        ? !economyController.IsProductOwned(product)
                        : unlocked;
                }
                row.gameObject.SetActive(visible);
            }
            UpdateTab(hookTab, "hook");
            UpdateTab(pistolTab, "pistol");
            UpdateTab(shotgunTab, "shotgun");
            UpdateTab(laserTab, "laser");
            if (descriptionLabel != null)
                descriptionLabel.text = !unlocked ? "Unlock this weapon to reveal its upgrades."
                    : ActiveTab == "hook" ? "Reach deeper water and bring back a bigger catch."
                    : ActiveTab == "pistol" ? "Upgrade precision damage and reload speed."
                    : ActiveTab == "shotgun" ? "Upgrade spread, damage, shell capacity and reload speed."
                    : "Upgrade beam damage, firing rate and damage area.";
            if (shopContent != null) LayoutRebuilder.MarkLayoutForRebuild(shopContent);
            if (scrollRect != null)
            {
                scrollRect.StopMovement();
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void UpdateTab(Button button, string tab)
        {
            if (button == null) return;
            if (button.targetGraphic != null) button.targetGraphic.color = ActiveTab == tab ? selectedColor : unselectedColor;
            button.interactable = ActiveTab != tab;
        }

        private static string Category(FishingEconomyProduct product)
        {
            switch (product.Kind)
            {
                case FishingProductKind.LineDepth:
                case FishingProductKind.HookCapacity: return "hook";
                case FishingProductKind.PistolDamage:
                case FishingProductKind.PistolReloadTime: return "pistol";
                default: return product.WeaponId;
            }
        }
    }
}
