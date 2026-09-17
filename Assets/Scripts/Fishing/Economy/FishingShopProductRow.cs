using TMPro;
using System;
using Fishapocalypse.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    [DisallowMultipleComponent]
    public sealed class FishingShopProductRow : MonoBehaviour
    {
        [SerializeField] private string productId;
        [SerializeField] private TextMeshProUGUI label;
        [SerializeField] private TextMeshProUGUI priceLabel;
        [SerializeField] private TextMeshProUGUI statusLabel;
        [SerializeField] private Button purchaseButton;
        [SerializeField] private Image[] tierStars = Array.Empty<Image>();
        [SerializeField] private Sprite ownedStarSprite;
        [SerializeField] private Sprite unownedStarSprite;

        private FishingEconomyController economy;
        private FishingEconomyProduct anchorProduct;
        private FishingEconomyProduct purchaseProduct;
        private Action<FishingPurchaseResult> purchaseCompleted;
        private string visibleProductId;

        public string ProductId => productId;

        private void LateUpdate()
        {
            TrackVisibility();
        }

        private void OnDisable()
        {
            visibleProductId = null;
        }

        private void TrackVisibility()
        {
            string shownProduct = purchaseProduct != null && FishingPokiTelemetry.IsVisible(purchaseButton)
                ? purchaseProduct.ProductId : null;
            if (shownProduct == visibleProductId) return;
            visibleProductId = shownProduct;
            if (shownProduct != null) FishingPokiService.Measure("shop-item", shownProduct, "visible");
        }

        private void OnDestroy()
        {
            if (purchaseButton != null) purchaseButton.onClick.RemoveListener(OnPurchaseClicked);
        }

        public bool Bind(
            FishingEconomyController economyController,
            FishingEconomyProduct configuredProduct,
            Action<FishingPurchaseResult> resultHandler)
        {
            bool validAnchor = configuredProduct != null &&
                (configuredProduct.Kind == FishingProductKind.WeaponUnlock || configuredProduct.Tier == 0);
            if (!validAnchor || !string.Equals(
                productId, configuredProduct.ProductId, StringComparison.Ordinal)) return false;

            if (purchaseButton != null) purchaseButton.onClick.RemoveListener(OnPurchaseClicked);
            economy = economyController;
            anchorProduct = configuredProduct;
            purchaseCompleted = resultHandler;
            if (purchaseButton != null) purchaseButton.onClick.AddListener(OnPurchaseClicked);
            Refresh();
            return true;
        }

        public void Refresh()
        {
            if (economy == null || anchorProduct == null || label == null || purchaseButton == null) return;

            if (anchorProduct.Kind == FishingProductKind.WeaponUnlock)
                RefreshUnlockCard();
            else
                RefreshUpgradeCard();
        }

        private void RefreshUnlockCard()
        {
            purchaseProduct = anchorProduct;
            bool owned = economy.IsProductOwned(anchorProduct);
            bool prerequisiteOwned = economy.HasPrerequisite(anchorProduct);
            bool affordable = economy.CanAfford(anchorProduct.Price);
            string price = anchorProduct.Price == 0 ? "FREE" : FishingCurrencyFormatter.Format(anchorProduct.Price);
            string prerequisiteText = "PREVIOUS UNLOCK REQUIRED";
            if (economy.Catalog.TryGetProduct(
                anchorProduct.PrerequisiteProductId, out FishingEconomyProduct prerequisite))
                prerequisiteText = "UNLOCK " + prerequisite.DisplayName.ToUpperInvariant() + " FIRST";

            purchaseButton.interactable = !owned && prerequisiteOwned && affordable;
            if (priceLabel != null && statusLabel != null)
            {
                label.text = anchorProduct.DisplayName;
                label.color = Color.white;
                priceLabel.text = price;
                priceLabel.color = new Color(0.45f, 0.91f, 0.77f);
                statusLabel.text = owned ? "OWNED" : !prerequisiteOwned ? prerequisiteText
                    : !affordable ? "NOT ENOUGH FISH BUCKS" : "UNLOCK";
                statusLabel.color = owned ? new Color(0.45f, 1f, 0.65f)
                    : !prerequisiteOwned ? new Color(0.65f, 0.72f, 0.8f)
                    : !affordable ? new Color(1f, 0.65f, 0.55f) : new Color(0.4f, 1f, 0.9f);
                return;
            }

            string state = owned ? "OWNED" : !prerequisiteOwned ? "LOCKED"
                : !affordable ? "UNAFFORDABLE" : "UNLOCK";
            label.text = $"{anchorProduct.DisplayName}     {price}     {state}";
            label.color = purchaseButton.interactable ? Color.white : new Color(0.65f, 0.68f, 0.75f);
        }

        private void RefreshUpgradeCard()
        {
            int currentTier = economy.GetOwnedTier(anchorProduct.Kind);
            for (int i = 0; i < tierStars.Length; i++)
                if (tierStars[i] != null)
                    tierStars[i].sprite = i < currentTier ? ownedStarSprite : unownedStarSprite;
            if (currentTier < 0 || !economy.Catalog.TryGetTierProduct(
                anchorProduct.Kind, currentTier, out FishingEconomyProduct currentProduct))
            {
                purchaseProduct = null;
                purchaseButton.interactable = false;
                label.text = anchorProduct.DisplayName;
                if (priceLabel != null) priceLabel.text = "UNAVAILABLE";
                if (statusLabel != null) statusLabel.text = "CATALOG TIER MISSING";
                return;
            }

            bool hasNextTier = economy.Catalog.TryGetTierProduct(
                anchorProduct.Kind, currentTier + 1, out FishingEconomyProduct nextProduct);
            purchaseProduct = hasNextTier ? nextProduct : null;
            label.text = currentProduct.DisplayName;

            if (!hasNextTier)
            {
                purchaseButton.interactable = false;
                label.color = new Color(0.45f, 1f, 0.65f);
                if (priceLabel != null && statusLabel != null)
                {
                    priceLabel.text = "MAXED";
                    priceLabel.color = new Color(0.45f, 1f, 0.65f);
                    statusLabel.text = "ALL UPGRADES OWNED";
                    statusLabel.color = new Color(0.45f, 1f, 0.65f);
                }
                else
                {
                    label.text += "     MAXED";
                }
                return;
            }

            bool prerequisiteOwned = economy.HasPrerequisite(nextProduct);
            bool affordable = economy.CanAfford(nextProduct.Price);
            string price = nextProduct.Price == 0 ? "FREE" : FishingCurrencyFormatter.Format(nextProduct.Price);
            purchaseButton.interactable = prerequisiteOwned && affordable;
            label.color = Color.white;

            if (priceLabel != null && statusLabel != null)
            {
                priceLabel.text = price;
                priceLabel.color = new Color(0.45f, 0.91f, 0.77f);
                statusLabel.text = !prerequisiteOwned ? "PREVIOUS UPGRADE REQUIRED"
                    : !affordable ? "NOT ENOUGH FISH BUCKS" : "UPGRADE";
                statusLabel.color = !prerequisiteOwned ? new Color(0.65f, 0.72f, 0.8f)
                    : !affordable ? new Color(1f, 0.65f, 0.55f) : new Color(0.4f, 1f, 0.9f);
                return;
            }

            string state = !prerequisiteOwned ? "LOCKED" : !affordable ? "UNAFFORDABLE" : "UPGRADE";
            label.text += $"     {price}     {state}";
            label.color = purchaseButton.interactable ? Color.white : new Color(0.65f, 0.68f, 0.75f);
        }

        private void OnPurchaseClicked()
        {
            if (economy == null || purchaseProduct == null) return;
            string targetProductId = purchaseProduct.ProductId;
            TrackVisibility();
            if (visibleProductId == targetProductId && purchaseButton.IsInteractable())
                FishingPokiService.Measure("shop-item", targetProductId, "interact");
            FishingPurchaseResult result = economy.TryPurchase(targetProductId);
            purchaseCompleted?.Invoke(result);
            Refresh();
        }
    }
}
