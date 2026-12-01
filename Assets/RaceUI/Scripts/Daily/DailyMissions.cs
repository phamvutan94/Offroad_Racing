using System;
using System.Collections.Generic;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Today's missions. A new set is drawn from MissionConfig on the first garage visit of each local day
    /// (seeded by the date, 3 different mission types). Each mission is stored in PlayerPrefs with its own
    /// type/target/reward/text, so the race scenes can report progress without the config.
    /// </summary>
    public static class DailyMissions
    {
        private const string DayKey = "Mission_Day";
        private const string CountKey = "Mission_Count";
        private const string BonusKey = "Mission_BonusClaimed";
        private const string BonusRewardKey = "Mission_BonusReward";

        public static event Action Changed;

        public static int Count => IsToday ? PlayerPrefs.GetInt(CountKey, 0) : 0;
        public static bool IsToday => PlayerPrefs.GetInt(DayKey, -1) == DailyClock.Today;

        private static string K(int slot, string field) => "Mission_" + slot + "_" + field;

        public static MissionType TypeOf(int slot) => (MissionType)PlayerPrefs.GetInt(K(slot, "Type"));
        public static int Target(int slot) => Mathf.Max(1, PlayerPrefs.GetInt(K(slot, "Target"), 1));
        public static int Reward(int slot) => PlayerPrefs.GetInt(K(slot, "Reward"));
        public static string Text(int slot) => PlayerPrefs.GetString(K(slot, "Text"));
        public static int Progress(int slot) => Mathf.Min(Target(slot), PlayerPrefs.GetInt(K(slot, "Progress")));
        public static bool IsDone(int slot) => Progress(slot) >= Target(slot);
        public static bool IsClaimed(int slot) => PlayerPrefs.GetInt(K(slot, "Claimed")) == 1;
        public static bool CanClaim(int slot) => IsToday && IsDone(slot) && !IsClaimed(slot);

        public static int BonusReward => PlayerPrefs.GetInt(BonusRewardKey, 0);
        public static bool BonusClaimed => PlayerPrefs.GetInt(BonusKey) == 1;
        public static int ClaimedCount { get { int n = 0; for (int i = 0; i < Count; i++) if (IsClaimed(i)) n++; return n; } }
        public static bool CanClaimBonus => IsToday && Count > 0 && ClaimedCount == Count && !BonusClaimed;

        public static bool AnyClaimable
        {
            get
            {
                if (!IsToday) return false;
                for (int i = 0; i < Count; i++) if (CanClaim(i)) return true;
                return CanClaimBonus;
            }
        }

        /// Draws today's missions if the stored set is from another day.
        public static void EnsureToday(MissionConfig config)
        {
            if (IsToday || config == null || config.pool == null || config.pool.Length == 0) return;
            var rng = new System.Random(DailyClock.Today * 7919 + 17);
            var order = new List<MissionDef>(config.pool);
            for (int i = order.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = order[i]; order[i] = order[j]; order[j] = t; }
            var used = new HashSet<MissionType>();
            int count = 0;
            foreach (MissionDef def in order)
            {
                if (count >= config.missionsPerDay) break;
                if (def == null || !used.Add(def.type)) continue;
                PlayerPrefs.SetInt(K(count, "Type"), (int)def.type);
                PlayerPrefs.SetInt(K(count, "Target"), def.target);
                PlayerPrefs.SetInt(K(count, "Reward"), def.reward);
                PlayerPrefs.SetString(K(count, "Text"), def.Describe());
                PlayerPrefs.SetInt(K(count, "Progress"), 0);
                PlayerPrefs.SetInt(K(count, "Claimed"), 0);
                count++;
            }
            PlayerPrefs.SetInt(CountKey, count);
            PlayerPrefs.SetInt(BonusKey, 0);
            PlayerPrefs.SetInt(BonusRewardKey, config.bonusReward);
            PlayerPrefs.SetInt(DayKey, DailyClock.Today);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// Adds progress to today's missions of this type (called from the race and the garage).
        public static void Report(MissionType type, int amount = 1)
        {
            if (amount > 0) PlayerStats.FromMission(type, amount); // lifetime counters for the achievements
            if (!IsToday || amount <= 0) return;
            bool changed = false;
            for (int i = 0; i < Count; i++)
            {
                if (TypeOf(i) != type || IsClaimed(i) || IsDone(i)) continue;
                PlayerPrefs.SetInt(K(i, "Progress"), Mathf.Min(Target(i), PlayerPrefs.GetInt(K(i, "Progress")) + amount));
                changed = true;
            }
            if (!changed) return;
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static int Claim(int slot)
        {
            if (!CanClaim(slot)) return 0;
            int coins = Reward(slot);
            GameSave.Coins += coins;
            GameAnalytics.EarnCoins(coins, "missions");
            PlayerPrefs.SetInt(K(slot, "Claimed"), 1);
            PlayerStats.Add(PlayerStats.Counter.MissionsDone);
            SeasonPass.AddXp(SeasonPass.XpMission);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return coins;
        }

        public static int ClaimBonus()
        {
            if (!CanClaimBonus) return 0;
            int coins = BonusReward;
            GameSave.Coins += coins;
            GameAnalytics.EarnCoins(coins, "missions");
            PlayerPrefs.SetInt(BonusKey, 1);
            SeasonPass.AddXp(SeasonPass.XpMissionsBonus);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return coins;
        }
    }
}
