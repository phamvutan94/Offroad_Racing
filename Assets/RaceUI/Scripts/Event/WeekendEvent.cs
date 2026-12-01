using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Weekend event state: which event runs this week, whether it is live, the race counters and the goal claims.
    /// Everything is keyed by the week number, so a new week starts with fresh counters.
    /// </summary>
    public static class WeekendEvent
    {
        private const string RaceKey = "Event_RaceWeek"; // week of an event race in progress (-1 = none)
        private static readonly DateTime FirstMonday = new DateTime(2000, 1, 3);

        public static event Action Changed;

        private static DateTime Now => DailyClock.Now;

        /// Weeks since Monday 2000-01-03.
        public static int Week => (int)Math.Floor((Now.Date - FirstMonday).TotalDays / 7.0);

        private static DateTime WeekStart => FirstMonday.AddDays(Week * 7);

        private static int StartOffset(EventConfig c) => ((int)c.startDay + 6) % 7; // Monday = 0

        public static DateTime StartTime(EventConfig c) => WeekStart.AddDays(StartOffset(c));
        public static DateTime EndTime => WeekStart.AddDays(7);

        public static bool IsLive(EventConfig c) => c != null && Now >= StartTime(c) && Now < EndTime;

        public static EventConfig.EventDef Current(EventConfig c) =>
            c == null || c.events == null || c.events.Length == 0 ? null : c.events[((Week % c.events.Length) + c.events.Length) % c.events.Length];

        /// "1d 04:12:30" until the event ends (live) or starts.
        public static string Countdown(EventConfig c)
        {
            TimeSpan t = (IsLive(c) ? EndTime : StartTime(c)) - Now;
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            string hms = t.Hours.ToString("00") + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00");
            return t.Days > 0 ? t.Days + "d " + hms : hms;
        }

        private static string K(string name) => "Event_" + Week + "_" + name;

        public static int Count(EventGoalType type) => PlayerPrefs.GetInt(K(type.ToString()), 0);
        public static bool IsDone(EventConfig.EventGoal g) => Count(g.type) >= g.target;
        public static bool IsClaimed(int goal) => PlayerPrefs.GetInt(K("Claimed" + goal), 0) == 1;
        public static bool CanClaim(EventConfig c, int goal) =>
            c != null && goal < c.goals.Length && IsDone(c.goals[goal]) && !IsClaimed(goal);

        public static bool AnyClaimable(EventConfig c)
        {
            if (c == null) return false;
            for (int i = 0; i < c.goals.Length; i++) if (CanClaim(c, i)) return true;
            return false;
        }

        /// Pays the goal: coins and rare car shards. Returns the coins (0 = nothing to claim).
        public static int Claim(EventConfig c, int goal, out ShardGain shards)
        {
            shards = default; shards.car = -1;
            if (!CanClaim(c, goal)) return 0;
            var g = c.goals[goal];
            GameSave.Coins += g.coins;
            GameAnalytics.EarnCoins(g.coins, "weekend_event");
            PlayerPrefs.SetInt(K("Claimed" + goal), 1);
            SeasonPass.AddXp(SeasonPass.XpEventGoal);
            if (g.shards > 0 && c.shardConfig != null) shards = CarShards.Add(c.shardConfig, g.shards);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return Mathf.Max(1, g.coins);
        }

        /// Called when an event race starts; the race result reports back with TryReport.
        public static void BeginRace() { PlayerPrefs.SetInt(RaceKey, Week); PlayerPrefs.Save(); }

        /// Clears a race flag left over (player quit the race).
        public static void CancelRace() => PlayerPrefs.DeleteKey(RaceKey);

        /// Race result: counts the race if it was started from this week's event. Returns true if it counted.
        public static bool TryReport(int place)
        {
            if (PlayerPrefs.GetInt(RaceKey, -1) != Week) { CancelRace(); return false; }
            CancelRace();
            Add(EventGoalType.Finish);
            if (place < 3) Add(EventGoalType.Podium);
            if (place == 0) Add(EventGoalType.Win);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }

        public static bool RacePending => PlayerPrefs.GetInt(RaceKey, -1) == Week;

        private static void Add(EventGoalType t) => PlayerPrefs.SetInt(K(t.ToString()), Count(t) + 1);
    }
}
