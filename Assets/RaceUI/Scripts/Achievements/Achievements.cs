using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>Progress and claim state of the achievements (claimed flag per id in PlayerPrefs).</summary>
    public static class Achievements
    {
        public static event Action Changed;

        private static string Key(AchievementDef a) => "Ach_" + a.id;

        public static int Value(AchievementConfig config, AchievementStat stat)
        {
            switch (stat)
            {
                case AchievementStat.RacesFinished: return GameSave.RacesPlayed;
                case AchievementStat.Wins: return GameSave.Wins;
                case AchievementStat.Podiums: return GameSave.Wins + GameSave.Seconds + GameSave.Thirds;
                case AchievementStat.Stars: return TrackStars.Total(config.trackCount);
                case AchievementStat.NitroUses: return PlayerStats.Get(PlayerStats.Counter.NitroUses);
                case AchievementStat.Upgrades: return PlayerStats.Get(PlayerStats.Counter.Upgrades);
                case AchievementStat.CarsOwned: { int n = 0; for (int i = 0; i < config.carCount; i++) if (GameSave.IsCarOwned(i)) n++; return n; }
                case AchievementStat.TracksUnlocked: { int n = 0; for (int i = 0; i < config.trackCount; i++) if (GameSave.IsLevelUnlocked(i)) n++; return n; }
                case AchievementStat.DailyClaims: return PlayerStats.Get(PlayerStats.Counter.DailyClaims);
                case AchievementStat.MissionsDone: return PlayerStats.Get(PlayerStats.Counter.MissionsDone);
                case AchievementStat.CoinsEarned: return PlayerStats.Get(PlayerStats.Counter.CoinsEarned);
            }
            return 0;
        }

        public static int Progress(AchievementConfig config, AchievementDef a) => Mathf.Min(a.target, Value(config, a.stat));
        public static bool IsDone(AchievementConfig config, AchievementDef a) => Value(config, a.stat) >= a.target;
        public static bool IsClaimed(AchievementDef a) => PlayerPrefs.GetInt(Key(a), 0) == 1;
        public static bool CanClaim(AchievementConfig config, AchievementDef a) => !IsClaimed(a) && IsDone(config, a);

        public static int ClaimableCount(AchievementConfig config)
        {
            if (config == null || config.achievements == null) return 0;
            int n = 0;
            foreach (var a in config.achievements) if (a != null && CanClaim(config, a)) n++;
            return n;
        }

        public static int ClaimedCount(AchievementConfig config)
        {
            if (config == null || config.achievements == null) return 0;
            int n = 0;
            foreach (var a in config.achievements) if (a != null && IsClaimed(a)) n++;
            return n;
        }

        public static int Claim(AchievementConfig config, AchievementDef a)
        {
            if (!CanClaim(config, a)) return 0;
            GameSave.Coins += a.reward;
            GameAnalytics.EarnCoins(a.reward, "achievement");
            PlayerPrefs.SetInt(Key(a), 1);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return a.reward;
        }
    }
}
