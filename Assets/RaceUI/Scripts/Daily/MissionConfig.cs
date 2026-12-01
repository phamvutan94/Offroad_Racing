using System;
using UnityEngine;

namespace RaceUI
{
    public enum MissionType { FinishRaces, WinRaces, Podiums, UseNitro, EarnCoins, UpgradeCar, EarnStars }

    [Serializable]
    public sealed class MissionDef
    {
        public MissionType type;
        public int target = 1;
        public int reward = 1000;
        [Tooltip("Text shown in the list, {0} = target, e.g. \"WIN {0} RACES\"")]
        public string text = "FINISH {0} RACES";

        public string Describe() => string.Format(text, target.ToString("N0"));
    }

    /// <summary>Pool of daily missions (3 different types are drawn every day) and the bonus for finishing all 3.</summary>
    [CreateAssetMenu(fileName = "MissionConfig", menuName = "RaceUI/Mission Config")]
    public sealed class MissionConfig : ScriptableObject
    {
        public MissionDef[] pool;
        public int missionsPerDay = 3;
        public int bonusReward = 2500;
    }
}
