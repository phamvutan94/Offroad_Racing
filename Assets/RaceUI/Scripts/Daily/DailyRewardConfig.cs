using UnityEngine;

namespace RaceUI
{
    /// <summary>Coins given on each of the 7 login days; one day can give a car instead (coins once the car is owned).</summary>
    [CreateAssetMenu(fileName = "DailyRewardConfig", menuName = "RaceUI/Daily Reward Config")]
    public sealed class DailyRewardConfig : ScriptableObject
    {
        public int[] coins = { 500, 750, 1000, 1500, 2000, 2500, 5000 };

        [Header("Car reward")]
        [Tooltip("Day (0-based) that gives a car instead of coins; -1 = none")]
        public int carDay = 6;
        [Tooltip("Car index (garage order) given on that day")]
        public int carIndex = 6;

        public int Days => coins.Length;

        /// True when this day gives the car now (the car is not owned yet).
        public bool GivesCar(int day) => day == carDay && carIndex >= 0 && !GameSave.IsCarOwned(carIndex);
        public int CoinsFor(int day) => day >= 0 && day < coins.Length ? coins[day] : 0;
    }
}
