using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>What one chest gave.</summary>
    public struct ChestReward
    {
        public int coins;
        public int car;      // -1 when the chest gave coins
        public int shards;   // shards added this time
        public int total;    // shards of that car after this chest
        public int needed;   // shards needed to unlock that car
        public bool unlocked;
    }

    /// <summary>
    /// Free chest that opens every few hours (real time, UTC) and car shards. The shards of a chest go to the car the
    /// player already collects (most shards), otherwise to a random car not owned yet; enough shards unlock the car.
    /// </summary>
    public static class FreeChest
    {
        private const string ReadyKey = "Chest_ReadyAt";    // unix seconds (UTC) when the next chest opens
        private const string OpenedKey = "Chest_Opened";    // chests opened (lifetime)
        private static string ShardKey(int car) => "Shards_Car" + car;

        public static event Action Changed;

        private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        private static long ReadyAt
        {
            get { long v; return long.TryParse(PlayerPrefs.GetString(ReadyKey, "0"), out v) ? v : 0; }
            set => PlayerPrefs.SetString(ReadyKey, value.ToString());
        }

        /// Seconds until the next chest (0 = ready). A clock set back never makes the wait longer than one interval.
        public static long SecondsLeft(ChestConfig config) =>
            Math.Max(0, Math.Min(ReadyAt - Now, config.IntervalSeconds));

        public static bool IsReady(ChestConfig config) => config != null && SecondsLeft(config) <= 0;

        public static string Countdown(ChestConfig config)
        {
            long s = SecondsLeft(config);
            return (s / 3600).ToString("00") + ":" + (s / 60 % 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        public static int Opened => PlayerPrefs.GetInt(OpenedKey, 0);

        public static int Shards(int car) => PlayerPrefs.GetInt(ShardKey(car), 0);

        /// Opens the chest if it is ready: adds the coins or shards and starts the next wait.
        /// carPrices: price of every car (index = car), used for the shard count and to know which cars exist.
        public static bool TryOpen(ChestConfig config, int[] carPrices, out ChestReward reward)
        {
            reward = new ChestReward { car = -1 };
            if (!IsReady(config)) return false;

            int car = carPrices != null && UnityEngine.Random.value < config.shardChance ? PickCar(carPrices.Length) : -1;
            if (car >= 0)
            {
                reward.car = car;
                reward.shards = UnityEngine.Random.Range(config.shardsMin, config.shardsMax + 1);
                reward.needed = config.ShardsToUnlock(carPrices[car]);
                reward.total = Mathf.Min(reward.needed, Shards(car) + reward.shards);
                PlayerPrefs.SetInt(ShardKey(car), reward.total);
                if (reward.total >= reward.needed)
                {
                    reward.unlocked = true;
                    GameSave.SetCarOwned(car);
                }
            }
            else
            {
                int steps = Mathf.Max(0, (config.coinsMax - config.coinsMin) / config.coinsStep);
                reward.coins = config.coinsMin + UnityEngine.Random.Range(0, steps + 1) * config.coinsStep;
                GameSave.Coins += reward.coins;
            }

            ReadyAt = Now + config.IntervalSeconds;
            PlayerPrefs.SetInt(OpenedKey, Opened + 1);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }

        /// The car the shards go to: the one with most shards, otherwise a random car not owned yet (-1 = all owned).
        private static int PickCar(int carCount)
        {
            int best = -1, bestShards = 0, notOwned = 0;
            for (int i = 0; i < carCount; i++)
            {
                if (GameSave.IsCarOwned(i)) continue;
                notOwned++;
                int s = Shards(i);
                if (s > bestShards) { best = i; bestShards = s; }
            }
            if (best >= 0 || notOwned == 0) return best;
            int pick = UnityEngine.Random.Range(0, notOwned);
            for (int i = 0; i < carCount; i++)
                if (!GameSave.IsCarOwned(i) && pick-- == 0) return i;
            return -1;
        }
    }
}
