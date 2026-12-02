using System;
using System.Collections.Generic;
using Core.Services.IAP;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.SceneManagement;

namespace RaceUI
{
    /// <summary>
    /// Connects everything the game sells to the store (IAPManager). Same as Ant Colony's GameStore: a static class that
    /// creates the "@IAPManager" object itself before the first scene loads. The product list comes from ShopConfig
    /// (Resources/ShopConfig). In the Editor Unity IAP uses its test store.
    /// </summary>
    public static class GameStore
    {
        static ShopConfig config;
        static string waitingProduct;
        static Action<bool> waitingDone;

        static ShopConfig Config
        {
            get
            {
                if (!config) config = Resources.Load<ShopConfig>("ShopConfig");
                if (!config) config = ScriptableObject.CreateInstance<ShopConfig>();
                return config;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            IAPManager.Catalog = BuildCatalog();
            IAPManager.Deliver = Deliver;
            IAPManager.Restored = Restore;

            var manager = new GameObject("@IAPManager").AddComponent<IAPManager>();
            manager.OnPurchaseFailedEvent += (id, reason) => { if (id == waitingProduct) Finish(false); };
            SceneManager.sceneLoaded += (scene, mode) => manager.RetryDeferred();
        }

        static List<IAPManager.ProductConfig> BuildCatalog()
        {
            var catalog = new List<IAPManager.ProductConfig>();
            foreach (var pack in Config.gemPacks)
                catalog.Add(new IAPManager.ProductConfig { id = pack.productId, type = ProductType.Consumable });
            catalog.Add(new IAPManager.ProductConfig { id = Config.starterProductId, type = ProductType.NonConsumable });
            return catalog;
        }

        // ---- API for the shop ----

        /// The store's localized price, or the price written in ShopConfig while the store is not ready.
        public static string Price(string productId, string fallback) => IAPManager.PriceOr(productId, fallback);

        // One purchase at a time; done(true) runs when it is paid and the shop then gives the rewards itself.
        public static void Buy(string productId, Action<bool> done)
        {
            var manager = UnityEngine.Object.FindAnyObjectByType<IAPManager>();
            if (waitingDone != null || manager == null)
            {
                done(false);
                return;
            }
            waitingProduct = productId;
            waitingDone = done;
            GameAnalytics.PurchaseStart(productId, manager.IsReady);
            if (!manager.BuyProduct(productId)) Finish(false);
        }

        static void Finish(bool paid)
        {
            var done = waitingDone;
            waitingDone = null;
            waitingProduct = null;
            done?.Invoke(paid);
        }

        // ---- store callbacks ----

        static bool Deliver(string productId)
        {
            if (productId == waitingProduct)
            {
                Finish(true);
                return true;
            }
            return DeliverWithoutPopup(productId);
        }

        // A payment from an earlier session (the game closed before it was delivered). False = try again later.
        static bool DeliverWithoutPopup(string productId)
        {
            foreach (var pack in Config.gemPacks)
                if (pack.productId == productId) { Shop.GrantGems(pack.gems, "shop_" + productId); return true; }
            if (productId == Config.starterProductId) { if (!Shop.StarterBought) Shop.GrantStarter(Config); return true; }
            return false;
        }

        // One-time purchases the player already owns (reinstall, new device).
        static void Restore(string productId)
        {
            if (productId == Config.starterProductId) Shop.MarkStarterBought();
        }
    }
}
