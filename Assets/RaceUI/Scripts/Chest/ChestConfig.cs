using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Free garage pack (how often it opens, what it gives) and the rare cars: shards only, never sold for coins.
    /// Shards come from packs, the daily missions bonus and race wins.
    /// </summary>
    [CreateAssetMenu(menuName = "RaceUI/Chest Config", fileName = "ChestConfig")]
    public sealed class ChestConfig : ScriptableObject
    {
        [Min(0.01f)] public float intervalHours = 4f;

        [Header("Coins")]
        public int coinsMin = 400;
        public int coinsMax = 1200;
        [Min(1)] public int coinsStep = 50;

        [Header("Car shards")]
        [Tooltip("Chance that the pack gives rare car shards instead of coins (only while a rare car is not owned)")]
        [Range(0f, 1f)] public float shardChance = 0.4f;
        public int shardsMin = 2;
        public int shardsMax = 4;
        [Serializable]
        public sealed class RareCar
        {
            [Tooltip("Car index (garage order)")]
            public int car;
            [Min(1)] public int shards = 20;
        }

        [Header("Rare cars (unlocked with shards only)")]
        public RareCar[] rareCars = new RareCar[0];
        [Tooltip("Shards for completing all daily missions")]
        public int missionBonusShards = 3;
        [Tooltip("Shards for winning a race")]
        public int raceWinShards = 1;

        public long IntervalSeconds => (long)(intervalHours * 3600f);

        public bool IsRare(int car)
        {
            if (rareCars != null) foreach (var r in rareCars) if (r != null && r.car == car) return true;
            return false;
        }

        public int ShardsNeeded(int car)
        {
            if (rareCars != null) foreach (var r in rareCars) if (r != null && r.car == car) return r.shards;
            return 0;
        }
    }
}
