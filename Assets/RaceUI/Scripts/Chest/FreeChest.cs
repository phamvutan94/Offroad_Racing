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

        /// Rewarded ad: the pack is ready now.
        public static void SkipWait()
        {
            ReadyAt = Now;
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static int Shards(int car) => CarShards.Get(car);

        /// Opens the pack if it is ready: adds coins or rare car shards and starts the next wait.
        public static bool TryOpen(ChestConfig config, out ChestReward reward)
        {
            reward = new ChestReward { car = -1 };
            if (!IsReady(config)) return false;

            ShardGain gain = default;
            gain.car = -1;
            if (CarShards.Target(config) >= 0 && UnityEngine.Random.value < config.shardChance)
                gain = CarShards.Add(config, UnityEngine.Random.Range(config.shardsMin, config.shardsMax + 1));
            if (gain.car >= 0)
            {
                reward.car = gain.car;
                reward.shards = gain.added;
                reward.needed = gain.needed;
                reward.total = gain.total;
                reward.unlocked = gain.unlocked;
            }
            else
            {
                int steps = Mathf.Max(0, (config.coinsMax - config.coinsMin) / config.coinsStep);
                reward.coins = config.coinsMin + UnityEngine.Random.Range(0, steps + 1) * config.coinsStep;
                GameSave.Coins += reward.coins;
                GameAnalytics.EarnCoins(reward.coins, "free_pack");
            }

            ReadyAt = Now + config.IntervalSeconds;
            PlayerPrefs.SetInt(OpenedKey, Opened + 1);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }
    }
}
