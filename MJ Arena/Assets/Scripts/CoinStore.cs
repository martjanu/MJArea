using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;

namespace MJArena
{
    /// <summary>
    /// COIN PACKS for real money (BACKLOG 14) through Google Play Billing / the App Store, with Unity IAP 5
    /// (com.unity.purchasing). Android and iOS only (other platforms show the packs as "phone app only"). The same
    /// product ids must exist as consumable in-app products in the Play Console and in App Store Connect. On iOS the
    /// receipt check is StoreKit 2's own (local validation is a no-op there).
    ///
    /// Purchase contract (save before confirm): OnPurchasePending -> validate the receipt -> add the coins + remember the
    /// order id (Economy.GrantPurchase saves the wallet, which Cloud Save then uploads) -> ConfirmPurchase. An order id
    /// already in the wallet's ledger is confirmed without paying out again (Google re-delivers unconfirmed orders).
    /// </summary>
    public class CoinStore : MonoBehaviour
    {
        public struct Pack { public string id; public int coins; public string fallbackPrice; }

        /// <summary>The packs, in the SHOP's order (create these ids in the Play Console: Monetize > In-app products).</summary>
        public static readonly Pack[] Packs =
        {
            new Pack { id = "com.mjgames.mjarena.coins500", coins = 500, fallbackPrice = "0.99 €" },
            new Pack { id = "com.mjgames.mjarena.coins1500", coins = 1500, fallbackPrice = "2.99 €" },
            new Pack { id = "com.mjgames.mjarena.coins5000", coins = 5000, fallbackPrice = "7.99 €" },
        };

        public enum State { Unsupported, Connecting, Ready, Failed }
        public static State Status { get; private set; }
        /// <summary>A purchase is on its way (buttons wait).</summary>
        public static bool Busy { get; private set; }

        /// <summary>Products, prices or the busy state changed (the SHOP redraws).</summary>
        public static event Action Changed;
        /// <summary>A purchase ended: (coins added (0 = none), a message for the player).</summary>
        public static event Action<int, string> Finished;

        static CoinStore hub;
        StoreController store;
        readonly Dictionary<string, string> prices = new Dictionary<string, string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (hub != null) return;
            var go = new GameObject("CoinStore");
            DontDestroyOnLoad(go);
            hub = go.AddComponent<CoinStore>();
        }

        static void Raise() { if (Changed != null) Changed(); }

        /// <summary>The price the store shows for a pack (localized), or its fallback before the store answered.</summary>
        public static string PriceOf(int pack)
        {
            string p;
            if (hub != null && hub.prices.TryGetValue(Packs[pack].id, out p) && !string.IsNullOrEmpty(p)) return p;
            return Packs[pack].fallbackPrice;
        }

        /// <summary>Buys a pack. False (with a message) if buying isn't possible right now.</summary>
        public static bool Buy(int pack, out string why)
        {
            why = "";
            if (Status == State.Unsupported) { why = "Coin packs can be bought in the phone app."; return false; }
            if (Status != State.Ready || hub == null || hub.store == null) { why = "The store isn't ready yet - try again in a moment."; return false; }
            if (Busy) { why = "A purchase is already on its way."; return false; }
            var product = hub.store.GetProductById(Packs[pack].id);
            if (product == null || !product.availableToPurchase) { why = "This pack isn't available right now."; return false; }
            Busy = true;
            Raise();
            hub.store.PurchaseProduct(product);
            return true;
        }

        async void Awake()
        {
#if UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR
            Status = State.Connecting;
            store = UnityIAPServices.StoreController();
            // every event before Connect: an unconfirmed purchase from last time may arrive right away
            store.OnPurchasePending += OnPending;
            store.OnPurchaseConfirmed += OnConfirmed;
            store.OnPurchaseFailed += OnFailed;
            store.OnPurchaseDeferred += OnDeferred;
            store.OnStoreConnected += OnConnected;
            store.OnStoreDisconnected += f => { Debug.LogWarning("CoinStore: store disconnected (" + f.Message + ")"); Status = State.Failed; Busy = false; Raise(); };
            store.OnProductsFetched += OnProducts;
            store.OnProductsFetchFailed += f => { Debug.LogWarning("CoinStore: products not fetched (" + f.FailureReason + ")"); Status = State.Failed; Raise(); };
            store.OnPurchasesFetched += o => { };
            store.OnPurchasesFetchFailed += f => Debug.LogWarning("CoinStore: purchases not fetched (" + f.Message + ")");
            try { await store.Connect(); }
            catch (Exception e) { Debug.LogWarning("CoinStore: couldn't connect (" + e.Message + ")"); Status = State.Failed; Raise(); }
#else
            Status = State.Unsupported;
            await System.Threading.Tasks.Task.CompletedTask;
#endif
        }

        void OnConnected()
        {
            var defs = new List<ProductDefinition>();
            foreach (var p in Packs) defs.Add(new ProductDefinition(p.id, ProductType.Consumable));
            store.FetchProducts(defs);
            store.FetchPurchases();   // (re-delivers anything paid for but not confirmed yet)
        }

        void OnProducts(List<Product> products)
        {
            foreach (var p in products)
                if (p != null && p.metadata != null) prices[p.definition.id] = p.metadata.localizedPriceString;
            Status = State.Ready;
            Raise();
        }

        void OnPending(PendingOrder order)
        {
            string id = "";
            foreach (var item in order.CartOrdered.Items()) { if (item != null && item.Product != null) { id = item.Product.definition.id; break; } }
            int coins = 0;
            foreach (var p in Packs) if (p.id == id) coins = p.coins;
            string orderId = order.Info != null ? (order.Info.TransactionID ?? "") : "";
            if (coins <= 0 || orderId.Length == 0) { Debug.LogWarning("CoinStore: unknown order " + id); Busy = false; Raise(); return; }   // (not ours: never confirmed)
            if (!ReceiptLooksValid(order))
            {
                Busy = false; Raise();
                if (Finished != null) Finished(0, "The purchase couldn't be verified.");
                return;   // not confirmed, not paid out
            }
            bool fresh = Economy.GrantPurchase(orderId, coins);   // adds + saves (or knows it already did)
            store.ConfirmPurchase(order);
            Busy = false;
            Raise();
            if (fresh && Finished != null) Finished(coins, "+" + coins + " COINS\nThank you!");
        }

        void OnConfirmed(Order order)
        {
            var failed = order as FailedOrder;
            if (failed != null) Debug.LogWarning("CoinStore: confirmation failed (" + failed.FailureReason + " " + failed.Details + ")");
        }

        void OnFailed(FailedOrder order)
        {
            Busy = false;
            Raise();
            bool cancelled = order.FailureReason == PurchaseFailureReason.UserCancelled;
            if (!cancelled) Debug.LogWarning("CoinStore: purchase failed (" + order.FailureReason + " " + order.Details + ")");
            if (Finished != null) Finished(0, cancelled ? "" : "The purchase didn't go through.");
        }

        void OnDeferred(DeferredOrder order)
        {
            Busy = false;
            Raise();
            if (Finished != null) Finished(0, "Your purchase is waiting for approval.\nThe coins come as soon as it's approved.");
        }

        /// <summary>
        /// Google Play receipt check on the device (Unity's CrossPlatformValidator). It needs the obfuscated Play public
        /// key: Services > In-App Purchasing > Receipt Validation Obfuscator, which generates GooglePlayTangle. Until
        /// that file exists the check is skipped (logged once) - found by reflection so the game compiles without it.
        /// </summary>
        static bool warnedNoTangle;
        bool ReceiptLooksValid(PendingOrder order)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Type tangle = null;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                tangle = asm.GetType("UnityEngine.Purchasing.Security.GooglePlayTangle");
                if (tangle != null) break;
            }
            if (tangle == null)
            {
                if (!warnedNoTangle) { warnedNoTangle = true; Debug.LogWarning("CoinStore: no GooglePlayTangle - receipts are not validated (run the Receipt Validation Obfuscator)."); }
                return true;
            }
            try
            {
                var data = (byte[])tangle.GetMethod("Data").Invoke(null, null);
                var validator = new UnityEngine.Purchasing.Security.CrossPlatformValidator(data, Application.identifier);
                validator.Validate(order.Info.Receipt);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("CoinStore: invalid receipt (" + e.Message + ")");
                return false;
            }
#else
            return true;   // the editor's fake store
#endif
        }
    }
}
