using System;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    [DisallowMultipleComponent]
    public sealed class FishingShopProductRow : MonoBehaviour
    {
        [SerializeField] private string productId;
        [SerializeField] private Text label;
        [SerializeField] private Button purchaseButton;

        private FishingEconomyController economy;
        private FishingEconomyProduct product;
        private Action<FishingPurchaseResult> purchaseCompleted;

        public string ProductId => productId;

        private void OnDestroy()
        {
            if (purchaseButton != null) purchaseButton.onClick.RemoveListener(OnPurchaseClicked);
        }

        public bool Bind(
            FishingEconomyController economyController,
            FishingEconomyProduct configuredProduct,
            Action<FishingPurchaseResult> resultHandler)
        {
            if (configuredProduct == null || !string.Equals(
                productId, configuredProduct.ProductId, StringComparison.Ordinal)) return false;

            if (purchaseButton != null) purchaseButton.onClick.RemoveListener(OnPurchaseClicked);
            economy = economyController;
            product = configuredProduct;
            purchaseCompleted = resultHandler;
            if (purchaseButton != null) purchaseButton.onClick.AddListener(OnPurchaseClicked);
            Refresh();
            return true;
        }

        public void Refresh()
        {
            if (economy == null || product == null || label == null || purchaseButton == null) return;

            bool owned = economy.IsProductOwned(product);
            bool prerequisiteOwned = economy.HasPrerequisite(product);
            bool affordable = economy.CanAfford(product.Price);
            string price = product.Price == 0 ? "DEFAULT" : FishingCurrencyFormatter.Format(product.Price);

            if (owned)
            {
                label.text = $"{product.DisplayName}     OWNED";
                label.color = new Color(0.45f, 1f, 0.65f);
                purchaseButton.interactable = false;
            }
            else if (!prerequisiteOwned)
            {
                label.text = $"{product.DisplayName}     {price}     LOCKED";
                label.color = new Color(0.65f, 0.68f, 0.75f);
                purchaseButton.interactable = false;
            }
            else if (!affordable)
            {
                label.text = $"{product.DisplayName}     {price}     UNAFFORDABLE";
                label.color = new Color(1f, 0.55f, 0.5f);
                purchaseButton.interactable = false;
            }
            else
            {
                label.text = $"{product.DisplayName}     {price}";
                label.color = Color.white;
                purchaseButton.interactable = true;
            }
        }

        private void OnPurchaseClicked()
        {
            if (economy == null || product == null) return;
            purchaseCompleted?.Invoke(economy.TryPurchase(product.ProductId));
        }
    }
}
