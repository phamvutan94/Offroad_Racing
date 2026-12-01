using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// 7-day login reward. One claim per local day; claiming on consecutive days walks through day 1..7 and then
    /// starts again at day 1. Missing a day restarts at day 1.
    /// </summary>
    public static class DailyRewards
    {
        private const string LastKey = "Daily_LastClaim"; // DailyClock.Today of the last claim, -1 = never
        private const string StreakKey = "Daily_Streak";  // index + 1 of the last claimed day (1..7)

        public static event Action Changed;

        private static int LastClaim => PlayerPrefs.GetInt(LastKey, -1);
        private static int Streak => PlayerPrefs.GetInt(StreakKey, 0);

        public static bool CanClaim => LastClaim != DailyClock.Today;

        /// Day (0-based) that is claimable now, or the one claimed today.
        public static int CurrentDay(int days)
        {
            int last = LastClaim, today = DailyClock.Today;
            if (last < 0) return 0;
            if (last == today) return Mathf.Clamp(Streak - 1, 0, days - 1);
            if (last == today - 1) return Streak % days;
            return 0; // a day was missed
        }

        /// Days already claimed in the current week (shown with a check).
        public static int ClaimedThisWeek(int days)
        {
            int last = LastClaim, today = DailyClock.Today;
            if (last < 0) return 0;
            if (last == today) return Streak;
            if (last == today - 1) return Streak % days;
            return 0;
        }

        /// Claims today's coins; returns the amount (0 if already claimed).
        public static int Claim(DailyRewardConfig config) => Claim(config, out _);

        /// Claims today's reward: coins, or the car of the car day (car = its index, else -1; coins are 0 then).
        public static int Claim(DailyRewardConfig config, out int car)
        {
            car = -1;
            if (!CanClaim || config == null) return 0;
            int day = CurrentDay(config.Days);
            int coins = 0;
            if (config.GivesCar(day))
            {
                car = config.carIndex;
                GameSave.SetCarOwned(car);
            }
            else
            {
                coins = config.CoinsFor(day);
                GameSave.Coins += coins;
                GameAnalytics.EarnCoins(coins, "daily_login");
            }
            PlayerPrefs.SetInt(LastKey, DailyClock.Today);
            PlayerPrefs.SetInt(StreakKey, day + 1);
            PlayerStats.Add(PlayerStats.Counter.DailyClaims);
            SeasonPass.AddXp(SeasonPass.XpLogin);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return coins;
        }
    }
}
