using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fishapocalypse.Fishing
{
    [Serializable]
    public sealed class FishingEconomyProduct
    {
        [SerializeField] private string productId;
        [SerializeField] private string displayName;
        [SerializeField] private FishingProductKind kind;
        [SerializeField, Min(0)] private int tier;
        [SerializeField, Min(0)] private int price;
        [SerializeField] private float effectValue;
        [SerializeField] private string prerequisiteProductId;
        [SerializeField] private string weaponId;

        public string ProductId => productId;
        public string DisplayName => displayName;
        public FishingProductKind Kind => kind;
        public int Tier => tier;
        public int Price => price;
        public float EffectValue => effectValue;
        public string PrerequisiteProductId => prerequisiteProductId;
        public string WeaponId => weaponId;
    }

    [CreateAssetMenu(fileName = "FishingEconomyCatalog", menuName = "Fishapocalypse/Fishing Economy Catalog")]
    public sealed class FishingEconomyCatalog : ScriptableObject
    {
        public const int CurrentSaveVersion = 2;

        [SerializeField, Min(1)] private int saveVersion = CurrentSaveVersion;
        [SerializeField] private string defaultWeaponId = "pistol";
        [SerializeField] private List<FishingEconomyProduct> products = new List<FishingEconomyProduct>();

        private readonly Dictionary<string, FishingEconomyProduct> productsById =
            new Dictionary<string, FishingEconomyProduct>(StringComparer.Ordinal);
        private bool cacheBuilt;

        public int SaveVersion => saveVersion;
        public string DefaultWeaponId => defaultWeaponId;
        public IReadOnlyList<FishingEconomyProduct> Products => products;

        public bool TryGetProduct(string productId, out FishingEconomyProduct product)
        {
            BuildCache();
            return productsById.TryGetValue(productId ?? string.Empty, out product);
        }

        public bool TryGetTierProduct(
            FishingProductKind kind,
            int tier,
            out FishingEconomyProduct product)
        {
            for (int i = 0; i < products.Count; i++)
            {
                FishingEconomyProduct candidate = products[i];
                if (candidate != null && candidate.Kind == kind && candidate.Tier == tier)
                {
                    product = candidate;
                    return true;
                }
            }

            product = null;
            return false;
        }

        public bool TryGetTierEffect(FishingProductKind kind, int tier, out float effectValue)
        {
            if (TryGetTierProduct(kind, tier, out FishingEconomyProduct product))
            {
                effectValue = product.EffectValue;
                return true;
            }

            effectValue = 0f;
            return false;
        }

        public bool IsKnownWeapon(string weaponId)
        {
            if (string.IsNullOrWhiteSpace(weaponId)) return false;
            for (int i = 0; i < products.Count; i++)
            {
                FishingEconomyProduct product = products[i];
                if (product != null && product.Kind == FishingProductKind.WeaponUnlock &&
                    string.Equals(product.WeaponId, weaponId, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        public bool HasTier(FishingProductKind kind, int tier)
        {
            return TryGetTierEffect(kind, tier, out _);
        }

        public bool TryValidate(out string error)
        {
            if (saveVersion != CurrentSaveVersion)
            {
                error = $"Catalog save version must be {CurrentSaveVersion}.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(defaultWeaponId))
            {
                error = "The economy catalog requires a default weapon ID.";
                return false;
            }

            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < products.Count; i++)
            {
                FishingEconomyProduct product = products[i];
                if (product == null || string.IsNullOrWhiteSpace(product.ProductId))
                {
                    error = $"Economy product {i} has no stable ID.";
                    return false;
                }
                if (!ids.Add(product.ProductId))
                {
                    error = $"Duplicate economy product ID '{product.ProductId}'.";
                    return false;
                }
                if (string.IsNullOrWhiteSpace(product.DisplayName) || product.Tier < 0 ||
                    product.Price < 0 || product.EffectValue < 0f ||
                    float.IsNaN(product.EffectValue) || float.IsInfinity(product.EffectValue) ||
                    !Enum.IsDefined(typeof(FishingProductKind), product.Kind))
                {
                    error = $"Economy product '{product.ProductId}' has invalid values.";
                    return false;
                }
                if (product.Kind == FishingProductKind.WeaponUnlock &&
                    string.IsNullOrWhiteSpace(product.WeaponId))
                {
                    error = $"Weapon product '{product.ProductId}' has no stable weapon ID.";
                    return false;
                }
            }

            FishingProductKind[] tierKinds =
            {
                FishingProductKind.LineDepth,
                FishingProductKind.HookCapacity,
                FishingProductKind.PistolDamage,
                FishingProductKind.PistolReloadTime,
                FishingProductKind.ShotgunDamage,
                FishingProductKind.ShotgunSpread,
                FishingProductKind.ShotgunCapacity,
                FishingProductKind.ShotgunReloadTime,
                FishingProductKind.LaserDamage,
                FishingProductKind.LaserRadius,
                FishingProductKind.LaserFireInterval
            };
            for (int i = 0; i < tierKinds.Length; i++)
            {
                if (!HasTier(tierKinds[i], 0))
                {
                    error = $"Economy catalog is missing tier zero for {tierKinds[i]}.";
                    return false;
                }
            }
            if (!IsKnownWeapon(defaultWeaponId))
            {
                error = $"Default weapon '{defaultWeaponId}' is not configured.";
                return false;
            }

            error = string.Empty;
            cacheBuilt = false;
            BuildCache();
            return true;
        }

        private void BuildCache()
        {
            if (cacheBuilt) return;
            productsById.Clear();
            for (int i = 0; i < products.Count; i++)
            {
                FishingEconomyProduct product = products[i];
                if (product != null && !string.IsNullOrWhiteSpace(product.ProductId))
                    productsById[product.ProductId] = product;
            }
            cacheBuilt = true;
        }

        private void OnValidate()
        {
            saveVersion = CurrentSaveVersion;
            cacheBuilt = false;
        }
    }
}
