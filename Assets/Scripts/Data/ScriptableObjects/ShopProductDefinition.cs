using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>Real-money product. storeProductId must match App Store Connect / Google Play Console.</summary>
    [CreateAssetMenu(menuName = "Golden Coop/Shop Product (IAP)", fileName = "Product_")]
    public class ShopProductDefinition : DefinitionBase
    {
        public string storeProductId = "com.goldencoop.gems.handful";
        public ShopProductKind kind;
        public long gems;
        [Tooltip("Shown until the store returns a localized price.")]
        public string fallbackPriceLabel = "$0.99";
        public bool grantsNoAds;
        public bool grantsAutoCollector;
        public string badge; // e.g. "BEST VALUE"

        public bool IsConsumable => kind == ShopProductKind.GemPack;
    }
}
