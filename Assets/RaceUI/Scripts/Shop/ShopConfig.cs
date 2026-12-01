using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Shop prices and offers. Real money only buys gems (and the one-time starter pack); everything else costs gems.
    /// productId is the store product for the real-money items (Google Play / App Store), used once IAP is plugged in.
    /// </summary>
    [CreateAssetMenu(menuName = "RaceUI/Shop Config", fileName = "ShopConfig")]
    public sealed class ShopConfig : ScriptableObject
    {
        [Serializable]
        public sealed class GemPack
        {
            public string productId = "gems_80";
            public int gems = 80;
            [Tooltip("Shown as the price on the button, e.g. $4.99 (the store's localized price replaces it once IAP is in)")]
            public string price = "$0.99";
            [Tooltip("Small tag top-left, e.g. +10%; empty = none")]
            public string bonus = "";
            [Tooltip("Corner ribbon, e.g. POPULAR; empty = none")]
            public string ribbon = "";
            public Sprite art;
        }

        [Serializable]
        public sealed class CoinPack
        {
            public int coins = 10000;
            public int gems = 50;
            public string bonus = "";
            public string ribbon = "";
            public Sprite art;
        }

        [Serializable]
        public sealed class CarOffer
        {
            [Tooltip("Car index in the garage")]
            public int car = 5;
            public int gems = 1000;
            public Sprite art;
        }

        [Header("Gems (real money)")]
        public GemPack[] gemPacks = new GemPack[0];

        [Header("Starter pack (real money, once)")]
        public string starterProductId = "starter_pack";
        public string starterPrice = "$1.99";
        public int starterGems = 500;
        public int starterCoins = 50000;
        public int starterShards = 5;
        public Sprite starterArt;

        [Header("Coins (gems)")]
        public CoinPack[] coinPacks = new CoinPack[0];

        [Header("Rare cars (gems)")]
        public CarOffer[] cars = new CarOffer[0];

        [Header("Free and pass")]
        [Tooltip("Free gems once a day")]
        public int dailyFreeGems = 10;
        [Tooltip("Gems for one rewarded ad, after the daily gift is taken")]
        public int adGems = 5;
        [Tooltip("Rewarded ads for gems per day")]
        public int adGemsPerDay = 3;
        [Tooltip("Premium season pass price in gems")]
        public int premiumPassGems = 950;
        [Tooltip("Where rare car shards go (starter pack)")]
        public ChestConfig shardConfig;
    }
}
