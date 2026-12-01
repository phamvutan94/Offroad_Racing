using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Stars earned per track (levelID), saved as a 3-bit mask: bit 0 = win, bit 1 = under the target time,
    /// bit 2 = no crashes. Stars are kept once earned; each race can add the missing ones.
    /// </summary>
    public static class TrackStars
    {
        public const int Win = 1, Time = 2, Clean = 4, All = 7, PerTrack = 3;

        public static event Action Changed;

        private static string Key(int level) => "Stars_L" + level;

        public static int Get(int level) => PlayerPrefs.GetInt(Key(level), 0) & All;

        public static int Count(int mask) => (mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1);

        public static int Total(int levels)
        {
            int n = 0;
            for (int i = 0; i < levels; i++) n += Count(Get(i));
            return n;
        }

        /// Adds the stars of this race; returns the mask of stars earned for the first time.
        public static int Earn(int level, int mask)
        {
            int old = Get(level);
            int added = mask & All & ~old;
            if (added == 0) return 0;
            PlayerPrefs.SetInt(Key(level), old | added);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return added;
        }
    }
}
