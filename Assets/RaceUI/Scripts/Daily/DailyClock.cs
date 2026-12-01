using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// The local calendar day used by the daily rewards and missions (resets at local midnight).
    /// Debug builds can shift it with DebugDayOffset to test the next days without waiting.
    /// </summary>
    public static class DailyClock
    {
        private const string OffsetKey = "Debug_DayOffset";

        public static int DebugDayOffset
        {
            get => Debug.isDebugBuild ? PlayerPrefs.GetInt(OffsetKey, 0) : 0;
            set => PlayerPrefs.SetInt(OffsetKey, value);
        }

        /// Local time, shifted by the debug day offset.
        public static DateTime Now => DateTime.Now.AddDays(DebugDayOffset);

        /// Days since 2000-01-01 of the current local day.
        public static int Today => (int)(Now.Date - new DateTime(2000, 1, 1)).TotalDays;

        /// Time left until the next local midnight.
        public static TimeSpan UntilTomorrow => Now.Date.AddDays(1) - Now;

        public static string Countdown()
        {
            TimeSpan t = UntilTomorrow;
            return ((int)t.TotalHours).ToString("00") + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00");
        }
    }
}
