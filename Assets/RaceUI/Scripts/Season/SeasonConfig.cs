using System;
using UnityEngine;

namespace RaceUI
{
    public enum SeasonRewardType { Coins, Shards, Paint, Gems }

    /// <summary>
    /// Season pass: 30 tiers of free rewards, XP per tier, and the season length (28 days). The premium pass
    /// (bought with gems in the shop or the pass page) adds a second reward on every tier.
    /// </summary>
    [CreateAssetMenu(menuName = "RaceUI/Season Config", fileName = "SeasonConfig")]
    public sealed class SeasonConfig : ScriptableObject
    {
        [Serializable]
        public sealed class Tier
        {
            public SeasonRewardType type = SeasonRewardType.Coins;
            [Tooltip("Coins or shards; for a paint: the paint index")]
            public int amount = 500;
        }

        [Min(1)] public int xpPerTier = 400;
        public Tier[] tiers = new Tier[0];
        [Tooltip("Premium pass rewards, one per tier (same index as tiers)")]
        public Tier[] premiumTiers = new Tier[0];
        public PaintConfig paints;
        [Tooltip("Where rare car shards go")]
        public ChestConfig shardConfig;

        public int MaxXp => xpPerTier * tiers.Length;
    }
}
