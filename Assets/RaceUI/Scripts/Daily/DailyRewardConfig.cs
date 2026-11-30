using UnityEngine;

namespace RaceUI
{
    /// <summary>Coins given on each of the 7 login days (day 7 is the big one).</summary>
    [CreateAssetMenu(fileName = "DailyRewardConfig", menuName = "RaceUI/Daily Reward Config")]
    public sealed class DailyRewardConfig : ScriptableObject
    {
        public int[] coins = { 500, 750, 1000, 1500, 2000, 2500, 5000 };

        public int Days => coins.Length;
        public int CoinsFor(int day) => day >= 0 && day < coins.Length ? coins[day] : 0;
    }
}
