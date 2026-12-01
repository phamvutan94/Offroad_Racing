using System;
using UnityEngine;

namespace RaceUI
{
    public enum AchievementStat
    {
        RacesFinished, Wins, Podiums, Stars, NitroUses, Upgrades, CarsOwned, TracksUnlocked, DailyClaims, MissionsDone, CoinsEarned
    }

    [Serializable]
    public sealed class AchievementDef
    {
        [Tooltip("Save key, keep it unique and never change it once shipped")]
        public string id;
        public string title;
        [Tooltip("{0} = target, e.g. \"Win {0} races\"")]
        public string description;
        public AchievementStat stat;
        public int target = 1;
        public int reward = 1000;
        public Sprite icon;

        public string Describe() => string.Format(description, target.ToString("N0"));
    }

    /// <summary>The achievement list shown in the profile (order = display order).</summary>
    [CreateAssetMenu(fileName = "AchievementConfig", menuName = "RaceUI/Achievement Config")]
    public sealed class AchievementConfig : ScriptableObject
    {
        public AchievementDef[] achievements;
        [Tooltip("Number of cars / tracks in the game, for the collection achievements")]
        public int carCount = 15;
        public int trackCount = 17;
    }
}
