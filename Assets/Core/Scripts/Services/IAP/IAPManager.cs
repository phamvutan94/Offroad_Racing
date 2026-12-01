using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

namespace Core.Services.IAP
{
    /// <summary>
    /// The store connection (Unity IAP 5), ported from Ant Colony's Core. The game fills Catalog, Deliver and Restored
    /// before Start; game code uses short product ids ("gems_500") and the store id is idPrefix + that.
    /// Lives in the Boot scene and stays for the whole session (Instance). In the Editor Unity IAP uses its fake store.
    /// </summary>
    public sealed class IAPManager : MonoBehaviour
    {
        [Serializable]
        public sealed class ProductConfig
        {
            [Tooltip("Short id; the store id is idPrefix + this.")]
            public string id;
            public ProductType type = ProductType.Consumable;
        }

        [Tooltip("Store product ids are this prefix + the short id (e.g. com.c2t.offroadrush.gems_500)")]
        [SerializeField] private string idPrefix = "com.c2t.offroadrush.";

        public static IAPManager Instance { get; private set; }

        /// Everything the store sells.
        public static List<ProductConfig> Catalog = new List<ProductConfig>();
        /// Gives a paid product to the player. False = it cannot be given yet: the order stays open and is tried again.
        public static Func<string, bool> Deliver;
        /// A one-time product the player already owns (reinstall, new device).
        public static Action<string> Restored;

        public event Action OnIAPReady;
        public event Action<string> OnIAPInitFailed;
        public event Action<string> OnPurchaseGranted;            // short id
        public event Action<string, string> OnPurchaseFailedEvent; // short id, reason
        public event Action<bool> OnRestoreComplete;

        public bool IsReady { get; private set; }
        public string IdPrefix => idPrefix;

        private StoreController store;
        private readonly List<PendingOrder> deferred = new List<PendingOrder>();

        // no double delivery if the app dies while an order is being handled
        private const string ProcessedKey = "iap_processed_tx_ids";
        private HashSet<string> processed = new HashSet<string>();

        private string StoreId(string id) => idPrefix + id;
        private string ShortId(string storeId) =>
            storeId != null && storeId.StartsWith(idPrefix) ? storeId.Substring(idPrefix.Length) : storeId;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadProcessed();
        }

        private async void Start()
        {
            if (Instance != this) return;
            store = UnityIAPServices.StoreController();
            // before Connect, so pending orders from an earlier session are not missed
            store.OnPurchasePending += OnPurchasePending;
            store.OnPurchaseFailed += OnPurchaseFailed;
            store.OnStoreDisconnected += OnStoreDisconnected;
            try
            {
                await store.Connect();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[IAP] Store connection failed: " + e.Message);
                OnIAPInitFailed?.Invoke(e.Message);
                return;
            }
            store.OnProductsFetched += OnProductsFetched;
            store.OnProductsFetchFailed += error => { Debug.LogWarning("[IAP] Products fetch failed: " + error.FailureReason); OnIAPInitFailed?.Invoke(error.ToString()); };
            store.OnPurchasesFetched += OnPurchasesFetched;
            store.OnPurchasesFetchFailed += error => { Debug.LogWarning("[IAP] Purchases fetch failed: " + error); SetReady(); };
            var definitions = Catalog.Select(p => new ProductDefinition(StoreId(p.id), p.type)).ToList();
            GameLog.Log("[IAP] Fetching " + definitions.Count + " products");
            store.FetchProducts(definitions);
        }

        private void OnProductsFetched(List<Product> products)
        {
            GameLog.Log("[IAP] " + products.Count + " products fetched");
            store.FetchPurchases(); // non-consumables bought before come back here
        }

        private void OnPurchasesFetched(Orders orders)
        {
            foreach (var confirmed in orders.ConfirmedOrders)
            {
                var item = confirmed.CartOrdered.Items().FirstOrDefault();
                if (item != null && item.Product.definition.type != ProductType.Consumable)
                    Restored?.Invoke(ShortId(item.Product.definition.id));
            }
            SetReady();
        }

        private void SetReady()
        {
            IsReady = true;
            OnIAPReady?.Invoke();
            GameLog.Log("[IAP] Ready");
        }

        private void OnStoreDisconnected(StoreConnectionFailureDescription error)
        {
            Debug.LogWarning("[IAP] Store disconnected: " + error.message);
            IsReady = false;
            OnIAPInitFailed?.Invoke(error.message);
        }

        // ---- buying ----

        /// Calls the store's purchase API for a product by short id, which opens the system purchase sheet. No ready
        /// check: whatever the store answers comes back through OnPurchasePending / OnPurchaseFailed.
        /// False only when the store controller was never created.
        public bool BuyProduct(string productId)
        {
            if (store == null) { Debug.LogWarning("[IAP] Store not started, cannot buy " + productId); return false; }
            Debug.Log("[IAP] PurchaseProduct " + StoreId(productId) + " (ready=" + IsReady + ")");
            PurchaseStarted?.Invoke(productId);
            Product product = FindProduct(productId);
            if (product != null) store.PurchaseProduct(product);
            else store.PurchaseProduct(StoreId(productId)); // products not fetched yet: by store id
            return true;
        }

        /// The purchase API was called (the system purchase sheet should open).
        public event Action<string> PurchaseStarted;

        private Product FindProduct(string productId) =>
            store?.GetProducts().FirstOrDefault(p => p.definition.id == StoreId(productId));

        private void OnPurchasePending(PendingOrder order)
        {
            if (processed.Contains(order.Info.TransactionID)) { store.ConfirmPurchase(order); return; }
            if (!TryDeliver(order) && !deferred.Contains(order)) deferred.Add(order);
        }

        private bool TryDeliver(PendingOrder order)
        {
            var ids = order.CartOrdered.Items().Select(item => ShortId(item.Product.definition.id)).ToList();
            if (Deliver == null || !ids.All(id => Deliver(id))) return false;
            MarkProcessed(order.Info.TransactionID);
            store.ConfirmPurchase(order); // required, or the store refunds the order after a few days
            foreach (string id in ids) OnPurchaseGranted?.Invoke(id);
            return true;
        }

        /// Tries paid orders that could not be delivered earlier again (e.g. after a scene load).
        public void RetryDeferred()
        {
            foreach (var order in deferred.ToArray())
                if (TryDeliver(order)) deferred.Remove(order);
        }

        private void OnPurchaseFailed(FailedOrder order)
        {
            string id = ShortId(order.CartOrdered.Items().FirstOrDefault()?.Product.definition.id) ?? "unknown";
            Debug.LogWarning("[IAP] Purchase failed: " + id + " - " + order.FailureReason + " " + order.Details);
            OnPurchaseFailedEvent?.Invoke(id, order.FailureReason.ToString());
        }

        /// Restore purchases (required on iOS; Google Play restores non-consumables at start by itself).
        public void RestorePurchases()
        {
            if (store == null) return;
            store.RestoreTransactions((success, error) =>
            {
                if (!success) Debug.LogWarning("[IAP] Restore failed: " + error);
                OnRestoreComplete?.Invoke(success);
            });
        }

        /// The store's localized price ("$1.99", "49.000 ₫"), or the fallback while the store is not ready.
        public string PriceOr(string productId, string fallback)
        {
#if UNITY_EDITOR
            // the Editor's fake store prices everything at $0.01
            if (Application.isEditor) return fallback;
#endif
            string price = IsReady ? FindProduct(productId)?.metadata.localizedPriceString : null;
            return string.IsNullOrEmpty(price) ? fallback : price;
        }

        private void MarkProcessed(string transactionId)
        {
            processed.Add(transactionId);
            if (processed.Count > 200) processed = processed.Skip(processed.Count - 200).ToHashSet();
            PlayerPrefs.SetString(ProcessedKey, string.Join(",", processed));
            PlayerPrefs.Save();
        }

        private void LoadProcessed()
        {
            string raw = PlayerPrefs.GetString(ProcessedKey, "");
            if (!string.IsNullOrEmpty(raw)) processed = raw.Split(',').Where(s => s.Length > 0).ToHashSet();
        }
    }
}
