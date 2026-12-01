using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>Shards added by one source (pack, missions bonus, race win).</summary>
    public struct ShardGain
    {
        public int car;      // -1 = nothing added (every rare car owned)
        public int added;
        public int total;    // shards of that car now
        public int needed;
        public bool unlocked;
    }

    /// <summary>
    /// Rare cars are not sold for coins: they unlock with shards from packs, the daily missions bonus and race wins.
    /// New shards go to the rare car the player already collects (most shards), otherwise the first rare car not owned.
    /// </summary>
    public static class CarShards
    {
        private static string Key(int car) => "Shards_Car" + car;

        public static event Action Changed;

        public static int Get(int car) => PlayerPrefs.GetInt(Key(car), 0);

        /// Rare car shards are collected for right now (-1 = every rare car owned).
        public static int Target(ChestConfig config)
        {
            if (config == null || config.rareCars == null) return -1;
            int best = -1, bestShards = -1;
            foreach (var r in config.rareCars)
            {
                if (r == null || GameSave.IsCarOwned(r.car)) continue;
                int s = Get(r.car);
                if (s > bestShards) { best = r.car; bestShards = s; }
            }
            return best;
        }

        /// Adds shards to the target rare car; unlocks it once complete.
        public static ShardGain Add(ChestConfig config, int amount)
        {
            var gain = new ShardGain { car = Target(config) };
            if (gain.car < 0 || amount <= 0) { gain.car = -1; return gain; }
            gain.needed = config.ShardsNeeded(gain.car);
            gain.added = amount;
            gain.total = Mathf.Min(gain.needed, Get(gain.car) + amount);
            PlayerPrefs.SetInt(Key(gain.car), gain.total);
            if (gain.total >= gain.needed)
            {
                gain.unlocked = true;
                GameSave.SetCarOwned(gain.car);
            }
            PlayerPrefs.Save();
            Changed?.Invoke();
            return gain;
        }

        /// "STORM HOPPER: 6 / 19" style text for messages ("" when nothing was added).
        public static string Describe(ShardGain gain, string carName) =>
            gain.car < 0 ? "" : gain.unlocked ? carName + " unlocked!" : "+" + gain.added + " " + carName + " shard" + (gain.added == 1 ? "" : "s")
                                                                            + " (" + gain.total + " / " + gain.needed + ")";
    }
}
