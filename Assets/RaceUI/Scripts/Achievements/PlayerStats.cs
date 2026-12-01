using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Lifetime counters used by the achievements that the original save does not keep
    /// (races, wins and podiums already live in GameSave).
    /// </summary>
    public static class PlayerStats
    {
        public enum Counter { NitroUses, Upgrades, CoinsEarned, DailyClaims, MissionsDone }

        public static event Action Changed;

        private static string Key(Counter c) => "Stat_" + c;

        public static int Get(Counter c) => PlayerPrefs.GetInt(Key(c), 0);

        public static void Add(Counter c, int amount = 1)
        {
            if (amount <= 0) return;
            PlayerPrefs.SetInt(Key(c), Get(c) + amount);
            Changed?.Invoke();
        }

        /// Mirrors the daily-mission events into the lifetime counters (called from DailyMissions.Report).
        public static void FromMission(MissionType type, int amount)
        {
            switch (type)
            {
                case MissionType.UseNitro: Add(Counter.NitroUses, amount); break;
                case MissionType.UpgradeCar: Add(Counter.Upgrades, amount); break;
                case MissionType.EarnCoins: Add(Counter.CoinsEarned, amount); break;
                default: Changed?.Invoke(); break; // races / stars come from GameSave and TrackStars
            }
        }
    }
}
