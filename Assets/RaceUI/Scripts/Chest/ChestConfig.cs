using UnityEngine;

namespace RaceUI
{
    /// <summary>Free garage chest: how often it opens and what it can give (coins or shards of a car not owned yet).</summary>
    [CreateAssetMenu(menuName = "RaceUI/Chest Config", fileName = "ChestConfig")]
    public sealed class ChestConfig : ScriptableObject
    {
        [Min(0.01f)] public float intervalHours = 4f;

        [Header("Coins")]
        public int coinsMin = 400;
        public int coinsMax = 1200;
        [Min(1)] public int coinsStep = 50;

        [Header("Car shards")]
        [Tooltip("Chance that the chest gives car shards instead of coins (only while some car is not owned)")]
        [Range(0f, 1f)] public float shardChance = 0.4f;
        public int shardsMin = 2;
        public int shardsMax = 4;
        [Tooltip("Shards needed to unlock a car = price / this, clamped to the range below")]
        [Min(1)] public int coinsPerShard = 2500;
        public int minShardsToUnlock = 10;
        public int maxShardsToUnlock = 25;

        public long IntervalSeconds => (long)(intervalHours * 3600f);

        public int ShardsToUnlock(int price) =>
            Mathf.Clamp(Mathf.RoundToInt(price / (float)coinsPerShard), minShardsToUnlock, maxShardsToUnlock);
    }
}
