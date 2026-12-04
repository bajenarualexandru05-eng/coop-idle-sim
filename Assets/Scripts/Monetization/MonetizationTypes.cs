using System;

namespace GoldenCoop.Monetization
{
    public enum AdResult
    {
        Completed,   // user watched to the end -> grant reward
        Skipped,     // user closed early -> no reward
        Failed,      // SDK error / load failure
        NotReady,    // no fill / not loaded yet
    }

    public enum PurchaseStatus
    {
        Succeeded,
        Cancelled,
        Failed,
        Pending,     // deferred (e.g. Ask to Buy); granted later via OnDeferredPurchaseResolved
    }

    public sealed class PurchaseResult
    {
        public PurchaseStatus Status;
        public string StoreProductId;
        public string TransactionId;
        public string Message;
        /// <summary>Raw store receipt, for optional server-side validation (see Docs/MONETIZATION_SETUP.md).</summary>
        public string Receipt;

        public static PurchaseResult Fail(string productId, PurchaseStatus status, string message)
            => new PurchaseResult { Status = status, StoreProductId = productId, Message = message };
    }

    public sealed class RestoreResult
    {
        public bool Success;
        public string Message;
        /// <summary>Store ids of non-consumables the account owns.</summary>
        public string[] RestoredProductIds = Array.Empty<string>();
    }

    /// <summary>Localized store info. Falls back to the definition's fallbackPriceLabel.</summary>
    public sealed class StoreProductInfo
    {
        public string StoreProductId;
        public string LocalizedPrice;
        public string LocalizedTitle;
        public bool Available;
    }

    /// <summary>What the monetization layer is doing right now (drives busy overlays / button states).</summary>
    public enum MonetizationBusyState
    {
        Idle,
        Initializing,
        LoadingAd,
        ShowingAd,
        Purchasing,
        Restoring,
    }
}
