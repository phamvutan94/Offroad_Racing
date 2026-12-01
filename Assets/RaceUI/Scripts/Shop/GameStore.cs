using System;
using System.Collections.Generic;
using Core.Services.IAP;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.SceneManagement;

namespace RaceUI
{
    /// <summary>
    /// Connects the shop's real-money products to the store (Core.Services.IAP.IAPManager): gem packs (consumable)
    /// and the starter pack (one-time). Sits next to IAPManager in the Boot scene and fills its catalog before the
    /// store connects. Same flow as Ant Colony's GameStore.
    /// </summary>
    public sealed class GameStore : MonoBehaviour
    {
        [SerializeField] private IAPManager iap;
        [SerializeField] private ShopConfig config;

        private static GameStore instance;
        private string waitingProduct;
        private Action<bool> waitingDone;

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            // before IAPManager.Start connects to the store
            IAPManager.Catalog = BuildCatalog();
            IAPManager.Deliver = Deliver;
            IAPManager.Restored = Restore;
            iap.OnPurchaseFailedEvent += (id, reason) => { if (id == waitingProduct) Finish(false, reason); };
            iap.PurchaseStarted += id => GameAnalytics.PurchaseStart(id, iap.IsReady);
            SceneManager.sceneLoaded += (scene, mode) => iap.RetryDeferred();
        }

        private List<IAPManager.ProductConfig> BuildCatalog()
        {
            var catalog = new List<IAPManager.ProductConfig>();
            foreach (var pack in config.gemPacks)
                catalog.Add(new IAPManager.ProductConfig { id = pack.productId, type = ProductType.Consumable });
            catalog.Add(new IAPManager.ProductConfig { id = config.starterProductId, type = ProductType.NonConsumable });
            return catalog;
        }

        // ---- API for the shop ----

        public static bool Ready => instance != null && instance.iap.IsReady;

        /// The store's localized price, or the price written in ShopConfig while the store is not ready.
        public static string Price(string productId, string fallback) =>
            instance != null ? instance.iap.PriceOr(productId, fallback) : fallback;

        /// Always calls the store's purchase API (opens the system purchase sheet). done(true) when paid; the shop then
        /// gives the rewards itself. done(false, reason): cancelled or failed, as the store reports it.
        public static void Buy(string productId, Action<bool, string> done)
        {
            GameStore s = instance;
            if (s == null) { done(false, "NoStoreObject"); return; }
            // a purchase the store never answered does not block a new one
            if (s.waitingDone != null) s.Finish(false, "Superseded");
            s.waitingProduct = productId;
            s.waitingDone = ok => done(ok, s.lastReason);
            s.lastReason = null;
            if (!s.iap.BuyProduct(productId)) s.Finish(false, "StoreNotStarted");
        }

        private string lastReason;

        private void Finish(bool paid, string reason = null)
        {
            Action<bool> done = waitingDone;
            lastReason = reason;
            waitingDone = null;
            waitingProduct = null;
            done?.Invoke(paid);
        }

        // ---- store callbacks ----

        private bool Deliver(string productId)
        {
            if (productId == waitingProduct) { Finish(true); return true; }
            // paid in an earlier session (the game closed before delivery): give it without the shop popup
            foreach (var pack in config.gemPacks)
                if (pack.productId == productId) { Shop.GrantGems(pack.gems, "shop_" + productId); return true; }
            if (productId == config.starterProductId) { if (!Shop.StarterBought) Shop.GrantStarter(config); return true; }
            return false;
        }

        /// The starter pack was bought before (reinstall, new device): it stays sold out, the rewards are not given again.
        private void Restore(string productId)
        {
            if (productId == config.starterProductId) Shop.MarkStarterBought();
        }
    }
}
