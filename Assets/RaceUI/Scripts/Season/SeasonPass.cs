using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Season pass state: the season number (a new one every N days), season XP and claimed tiers. XP comes from
    /// races, missions, the login reward and event goals (amounts below).
    /// </summary>
    public static class SeasonPass
    {
        public const int XpWin = 120, XpPodium = 90, XpFinish = 60, XpTimeAttack = 40;
        public const int XpMission = 50, XpMissionsBonus = 100, XpLogin = 30, XpEventGoal = 100;
        private const int SeasonDays = 28;
        private static readonly DateTime FirstMonday = new DateTime(2000, 1, 3);

        public static event Action Changed;

        private static DateTime Now => DailyClock.Now;

        public static int Season => (int)Math.Floor((Now.Date - FirstMonday).TotalDays / SeasonDays);
        /// Season number shown to the player (starts at 1 from a recent date).
        public static int DisplayNumber => Season - 350;

        public static DateTime End => FirstMonday.AddDays((Season + 1) * SeasonDays);

        public static string Countdown()
        {
            TimeSpan t = End - Now;
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return t.Days + "d " + t.Hours.ToString("00") + ":" + t.Minutes.ToString("00");
        }

        private static string K(string name) => "Season_" + Season + "_" + name;

        public static int Xp => PlayerPrefs.GetInt(K("XP"), 0);

        public static void AddXp(int amount)
        {
            if (amount <= 0) return;
            PlayerPrefs.SetInt(K("XP"), Xp + amount);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// Tiers reached (0..tier count).
        public static int TierReached(SeasonConfig c) => c == null ? 0 : Mathf.Min(c.tiers.Length, Xp / c.xpPerTier);

        public static bool IsClaimed(int tier) => PlayerPrefs.GetInt(K("Claimed" + tier), 0) == 1;
        public static bool CanClaim(SeasonConfig c, int tier) => c != null && tier < TierReached(c) && !IsClaimed(tier);

        public static int ClaimableCount(SeasonConfig c)
        {
            int n = 0;
            if (c != null) for (int i = 0; i < c.tiers.Length; i++) if (CanClaim(c, i)) n++;
            return n;
        }

        /// Pays a tier. Returns false if it cannot be claimed.
        public static bool Claim(SeasonConfig c, int tier, out ShardGain shards)
        {
            shards = default; shards.car = -1;
            if (!CanClaim(c, tier)) return false;
            var t = c.tiers[tier];
            switch (t.type)
            {
                case SeasonRewardType.Coins: GameSave.Coins += t.amount; break;
                case SeasonRewardType.Shards: if (c.shardConfig != null) shards = CarShards.Add(c.shardConfig, t.amount); break;
                case SeasonRewardType.Paint: CarPaint.Unlock(t.amount); break;
            }
            PlayerPrefs.SetInt(K("Claimed" + tier), 1);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }
    }
}
