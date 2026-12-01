using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Shop state and grants: the one-time starter pack, the daily free gems, buying coins / rare cars with gems.
    /// Real-money items go through <see cref="StorePurchase"/>; the grant functions here pay them out.
    /// </summary>
    public static class Shop
    {
        public static event Action Changed;

        private const string StarterKey = "Shop_StarterBought", DailyGemsKey = "Shop_DailyGemsDay";

        public static bool StarterBought => PlayerPrefs.GetInt(StarterKey, 0) == 1;
        public static bool DailyGemsReady => PlayerPrefs.GetInt(DailyGemsKey, -1) != DailyClock.Today;

        /// Something free to take in the shop (red dot on the SHOP button and the FEATURED tab).
        public static bool HasFreeGift => DailyGemsReady;

        public static void GrantGems(int gems, string source)
        {
            GameSave.Gems += gems;
            GameAnalytics.EarnGems(gems, source);
            Changed?.Invoke();
        }

        /// Starter pack restored from the store (already bought on another install): sold out, no rewards again.
        public static void MarkStarterBought()
        {
            if (StarterBought) return;
            PlayerPrefs.SetInt(StarterKey, 1);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static ShardGain GrantStarter(ShopConfig c)
        {
            PlayerPrefs.SetInt(StarterKey, 1);
            GameSave.Gems += c.starterGems;
            GameSave.Coins += c.starterCoins;
            ShardGain shards = default; shards.car = -1;
            if (c.shardConfig != null && c.starterShards > 0) shards = CarShards.Add(c.shardConfig, c.starterShards);
            PlayerPrefs.Save();
            GameAnalytics.EarnGems(c.starterGems, "starter_pack");
            GameAnalytics.EarnCoins(c.starterCoins, "starter_pack");
            Changed?.Invoke();
            return shards;
        }

        public static bool ClaimDailyGems(ShopConfig c)
        {
            if (!DailyGemsReady) return false;
            PlayerPrefs.SetInt(DailyGemsKey, DailyClock.Today);
            GrantGems(c.dailyFreeGems, "daily_gift");
            return true;
        }

        // ---- gems for rewarded ads (a few per day) ----
        private const string AdDayKey = "Shop_AdGemsDay", AdCountKey = "Shop_AdGemsCount";

        public static int AdGemsUsedToday => PlayerPrefs.GetInt(AdDayKey, -1) == DailyClock.Today ? PlayerPrefs.GetInt(AdCountKey, 0) : 0;
        public static int AdGemsLeft(ShopConfig c) => Mathf.Max(0, c.adGemsPerDay - AdGemsUsedToday);

        public static void GrantAdGems(ShopConfig c)
        {
            int used = AdGemsUsedToday;
            PlayerPrefs.SetInt(AdDayKey, DailyClock.Today);
            PlayerPrefs.SetInt(AdCountKey, used + 1);
            GrantGems(c.adGems, "ad_shop_free_gems");
        }

        public static bool BuyCoins(ShopConfig.CoinPack pack)
        {
            if (!GameSave.TrySpendGems(pack.gems)) return false;
            GameSave.Coins += pack.coins;
            GameAnalytics.SpendGems(pack.gems, "coins_" + pack.coins);
            GameAnalytics.EarnCoins(pack.coins, "shop");
            Changed?.Invoke();
            return true;
        }

        public static bool BuyCar(ShopConfig.CarOffer offer)
        {
            if (GameSave.IsCarOwned(offer.car) || !GameSave.TrySpendGems(offer.gems)) return false;
            GameSave.SetCarOwned(offer.car);
            PlayerPrefs.Save();
            GameAnalytics.CarBuy(offer.car, offer.gems, "gems");
            Changed?.Invoke();
            return true;
        }
    }
}
