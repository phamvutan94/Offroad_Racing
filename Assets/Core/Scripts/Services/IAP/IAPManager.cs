using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

namespace Core.Services.IAP
{
    // The store connection (Unity IAP). The game fills Catalog, Deliver and Restored before this starts; everywhere in
    // game code products go by their short id ("coins_1000"), and the store id is IdPrefix + that.
    public class IAPManager : MonoBehaviour
    {
        public const string IdPrefix = "com.c2t.offroadrush.";

        [Serializable]
        public class ProductConfig
        {
            [Tooltip("Short id; the store id is IdPrefix + this.")]
            public string id;
            public ProductType type = ProductType.Consumable;
        }

        // Everything the store sells.
        public static List<ProductConfig> Catalog = new List<ProductConfig>();
        // Gives a paid product to the player. False = it cannot be given yet: the order stays open and is tried again.
        public static Func<string, bool> Deliver;
        // A one-time product the player already owns (reinstall, new device).
        public static Action<string> Restored;

        static IAPManager current;

        // ================== SỰ KIỆN CHO GAMEPLAY LẮNG NGHE ==================

        /// <summary>Bắn ra khi IAP kết nối cửa hàng + tải xong danh sách sản phẩm, sẵn sàng cho mua hàng.</summary>
        public event Action OnIAPReady;
        /// <summary>Bắn ra khi kết nối/tải sản phẩm thất bại, kèm thông báo lỗi.</summary>
        public event Action<string> OnIAPInitFailed;
        /// <summary>Bắn ra khi 1 giao dịch đã được xác nhận thành công và đã giao hàng cho người chơi.</summary>
        public event Action<string> OnPurchaseGranted; // productId
        /// <summary>Bắn ra khi giao dịch thất bại, kèm lý do.</summary>
        public event Action<string, string> OnPurchaseFailedEvent; // productId, reason
        /// <summary>Bắn ra khi RestorePurchases hoàn tất (không đồng nghĩa có gì được khôi phục).</summary>
        public event Action<bool> OnRestoreComplete;

        private StoreController m_StoreController;
        private bool isReady;

        // Paid orders that could not be delivered yet; RetryDeferred tries them again.
        private readonly List<PendingOrder> deferred = new List<PendingOrder>();

        // Chống giao hàng trùng lặp nếu app crash giữa lúc xử lý OnPurchasePending
        private const string KEY_PROCESSED_TX = "iap_processed_tx_ids";
        private HashSet<string> processedTransactionIds = new HashSet<string>();

        private static string StoreId(string id) => IdPrefix + id;

        private static string ShortId(string storeId) =>
            storeId != null && storeId.StartsWith(IdPrefix) ? storeId.Substring(IdPrefix.Length) : storeId;

        public static IAPManager Instance { get; private set; }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            current = this;
            DontDestroyOnLoad(gameObject);
            LoadProcessedTransactions();
        }

        async void Start()
        {
            if (current != this) return;
            await InitializeIAP();
        }

        // ================== KHỞI TẠO ==================

        private async System.Threading.Tasks.Task InitializeIAP()
        {
            m_StoreController = UnityIAPServices.StoreController();

            // Đăng ký sự kiện TRƯỚC khi Connect() để không bỏ lỡ giao dịch treo (pending) từ phiên trước
            m_StoreController.OnPurchasePending += OnPurchasePending;
            m_StoreController.OnPurchaseFailed += OnPurchaseFailed;
            m_StoreController.OnStoreDisconnected += OnStoreDisconnected;

            try
            {
                await m_StoreController.Connect();
            }
            catch (Exception e)
            {
                Debug.LogError($"[IAPManager] ket noi store that bai: {e.Message}");
                OnIAPInitFailed?.Invoke(e.Message);
                return;
            }

            m_StoreController.OnProductsFetched += OnProductsFetched;
            m_StoreController.OnProductsFetchFailed += OnProductsFetchFailed;
            m_StoreController.OnPurchasesFetched += OnPurchasesFetched;
            m_StoreController.OnPurchasesFetchFailed += OnPurchasesFetchFailed;

            var definitions = Catalog.Select(p => new ProductDefinition(StoreId(p.id), p.type)).ToList();
            GameLog.Log($"[IAPManager] Số sản phẩm chuẩn bị fetch: {definitions.Count}");
            m_StoreController.FetchProducts(definitions);
        }

        private void OnProductsFetched(List<UnityEngine.Purchasing.Product> fetchedProducts)
        {
            GameLog.Log($"[IAPManager] Đã tải {fetchedProducts.Count} sản phẩm.");
            // Tải danh sách giao dịch đã mua trước đó (non-consumable / subscription sẽ được trả về ở đây)
            m_StoreController.FetchPurchases();
        }

        private void OnProductsFetchFailed(ProductFetchFailed error)
        {
            Debug.LogError($"[IAPManager] tai san pham that bai: {error}");
            Debug.LogError($"[IAPManager] Fetch failed. Reason: {error.FailureReason}");
            OnIAPInitFailed?.Invoke(error.ToString());
        }

        private void OnPurchasesFetched(Orders orders)
        {
            // Xử lý các giao dịch đã xác nhận từ trước (vd: cài lại app, đăng nhập thiết bị mới)
            // Consumable đã tiêu thụ sẽ KHÔNG xuất hiện lại ở đây — cửa hàng không trả về consumable đã fulfill.
            foreach (var confirmed in orders.ConfirmedOrders)
            {
                var item = confirmed.CartOrdered.Items().FirstOrDefault();
                if (item != null && item.Product.definition.type != ProductType.Consumable)
                    Restored?.Invoke(ShortId(item.Product.definition.id));
            }

            isReady = true;
            OnIAPReady?.Invoke();
            GameLog.Log("[IAPManager] IAP đã sẵn sàng.");
        }

        private void OnPurchasesFetchFailed(PurchasesFetchFailureDescription error)
        {
            Debug.LogError($"[IAPManager] tai lich su giao dich that bai: {error}");
            // Vẫn coi là sẵn sàng để không khoá tính năng mua hàng mới, chỉ là chưa khôi phục được lịch sử cũ
            isReady = true;
            OnIAPReady?.Invoke();
        }

        private void OnStoreDisconnected(StoreConnectionFailureDescription error)
        {
            Debug.LogError($"[IAPManager] mat ket noi cua hang: {error}");
            isReady = false;
            OnIAPInitFailed?.Invoke(error.ToString());
        }

        // ================== MUA HÀNG ==================

        public bool IsReady => isReady;

        /// <summary>Bắt đầu mua 1 sản phẩm theo short id. Trả về false nếu IAP chưa sẵn sàng hoặc không tìm thấy sản phẩm.</summary>
        public bool BuyProduct(string productId)
        {
            if (!isReady)
            {
                Debug.LogWarning("[IAPManager] IAP chua san sang, chua the mua hang.");
                return false;
            }

            var product = FindProduct(productId);
            if (product == null)
            {
                Debug.LogWarning($"[IAPManager] khong tim thay san pham: {productId}");
                return false;
            }

            m_StoreController.PurchaseProduct(product);
            return true;
        }

        private UnityEngine.Purchasing.Product FindProduct(string productId) =>
            m_StoreController?.GetProducts().FirstOrDefault(p => p.definition.id == StoreId(productId));

        /// <summary>Được gọi khi có giao dịch mới đang chờ giao hàng (mua mới), hoặc giao dịch chưa xử lý xong từ phiên trước.</summary>
        private void OnPurchasePending(PendingOrder order)
        {
            // Chống xử lý trùng nếu app khởi động lại giữa lúc đang xử lý giao dịch này
            if (processedTransactionIds.Contains(order.Info.TransactionID))
            {
                m_StoreController.ConfirmPurchase(order);
                return;
            }
            if (!TryDeliver(order) && !deferred.Contains(order)) deferred.Add(order);
        }

        // Gives the order to the player and closes it; an order that cannot be given yet stays open.
        private bool TryDeliver(PendingOrder order)
        {
            var ids = order.CartOrdered.Items().Select(item => ShortId(item.Product.definition.id)).ToList();
            if (Deliver == null || !ids.All(id => Deliver(id))) return false;

            // Đánh dấu đã xử lý rồi mới xác nhận, tránh mất dấu nếu ConfirmPurchase thất bại giữa chừng
            MarkTransactionProcessed(order.Info.TransactionID);

            // Xác nhận với cửa hàng — BẮT BUỘC, nếu không cửa hàng sẽ tự hoàn tiền sau vài ngày
            m_StoreController.ConfirmPurchase(order);
            foreach (string id in ids) OnPurchaseGranted?.Invoke(id);
            return true;
        }

        /// <summary>Tries the paid orders that could not be delivered earlier again (e.g. after a new scene loaded).</summary>
        public void RetryDeferred()
        {
            foreach (var order in deferred.ToArray())
                if (TryDeliver(order)) deferred.Remove(order);
        }

        private void OnPurchaseFailed(FailedOrder order)
        {
            string productId = ShortId(order.CartOrdered.Items().FirstOrDefault()?.Product.definition.id) ?? "unknown";
            Debug.LogWarning($"[IAPManager] Mua thất bại: {productId} - {order.Info}");
            OnPurchaseFailedEvent?.Invoke(productId, order.Info.ToString());
        }

        // ================== KHÔI PHỤC GIAO DỊCH (bắt buộc trên iOS) ==================

        /// <summary>
        /// Apple bắt buộc app phải có nút "Khôi phục giao dịch". Gọi hàm này khi người dùng bấm nút đó.
        /// Trên Android, Google Play tự khôi phục non-consumable/subscription khi FetchPurchases() chạy lúc khởi động.
        /// </summary>
        public void RestorePurchases()
        {
            if (m_StoreController == null) return;

            m_StoreController.RestoreTransactions((success, error) =>
            {
                // success = true chỉ nghĩa là quá trình đồng bộ thành công, KHÔNG có nghĩa là có gì được khôi phục.
                // Sản phẩm thực sự sẽ được cấp lại thông qua OnPurchasesFetched sau khi đồng bộ xong.
                if (!success)
                    Debug.LogWarning($"[IAPManager] Khôi phục giao dịch thất bại: {error}");

                OnRestoreComplete?.Invoke(success);
            });
        }

        // ================== TIỆN ÍCH ==================

        /// <summary>Lấy chuỗi giá đã bản địa hoá, vd "$1.99", "39.000 ₫".</summary>
        public string GetLocalizedPrice(string productId) => FindProduct(productId)?.metadata.localizedPriceString ?? "--";

        public string GetLocalizedTitle(string productId) => FindProduct(productId)?.metadata.localizedTitle ?? productId;

        /// <summary>The store's price for a product, or the fallback while the store is not ready (and in the editor's test store).</summary>
        public static string PriceOr(string productId, string fallback)
        {
#if UNITY_EDITOR
            return fallback;
#else
            var product = current != null && current.isReady ? current.FindProduct(productId) : null;
            string price = product?.metadata.localizedPriceString;
            return string.IsNullOrEmpty(price) ? fallback : price;
#endif
        }

        // ================== CHỐNG GIAO HÀNG TRÙNG (persist qua PlayerPrefs) ==================

        private void MarkTransactionProcessed(string transactionId)
        {
            processedTransactionIds.Add(transactionId);
            // Giới hạn kích thước danh sách lưu trữ để không phình to vô hạn theo thời gian
            if (processedTransactionIds.Count > 200)
            {
                processedTransactionIds = processedTransactionIds.Skip(processedTransactionIds.Count - 200).ToHashSet();
            }
            SaveProcessedTransactions();
        }

        private void SaveProcessedTransactions()
        {
            PlayerPrefs.SetString(KEY_PROCESSED_TX, string.Join(",", processedTransactionIds));
            PlayerPrefs.Save();
        }

        private void LoadProcessedTransactions()
        {
            string raw = PlayerPrefs.GetString(KEY_PROCESSED_TX, "");
            if (string.IsNullOrEmpty(raw)) return;
            processedTransactionIds = raw.Split(',').Where(s => !string.IsNullOrEmpty(s)).ToHashSet();
        }
    }
}
