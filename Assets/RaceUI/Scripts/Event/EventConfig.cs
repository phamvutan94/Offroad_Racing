using System;
using UnityEngine;

namespace RaceUI
{
    public enum EventGoalType { Finish, Podium, Win }

    /// <summary>
    /// Weekend event: one track per week (rotating through the list), a car class limit and 3 reward goals.
    /// The event runs from startDay 00:00 to Monday 00:00 (local time).
    /// </summary>
    [CreateAssetMenu(menuName = "RaceUI/Event Config", fileName = "EventConfig")]
    public sealed class EventConfig : ScriptableObject
    {
        [Serializable]
        public sealed class EventDef
        {
            public string title = "RIVER STORM";
            [Tooltip("Track index (World Tour order); the event can be raced even if the track is locked")]
            public int track = 4;
            [Tooltip("Highest car class allowed")]
            public CarClass maxClass = CarClass.C;
        }

        [Serializable]
        public sealed class EventGoal
        {
            public EventGoalType type = EventGoalType.Finish;
            [Min(1)] public int target = 1;
            public int coins = 1000;
            [Tooltip("Rare car shards")]
            public int shards;

            public string Describe()
            {
                string races = target + (target == 1 ? " EVENT RACE" : " EVENT RACES");
                return type == EventGoalType.Win ? "WIN " + races
                     : type == EventGoalType.Podium ? "FINISH TOP 3 IN " + races
                     : "FINISH " + races;
            }
        }

        public DayOfWeek startDay = DayOfWeek.Friday;
        public EventDef[] events = new EventDef[0];
        public EventGoal[] goals = new EventGoal[0];
        [Tooltip("Where rare car shards go")]
        public ChestConfig shardConfig;

        public static string ClassRule(CarClass max) =>
            max == CarClass.C ? "CLASS C CARS ONLY" : max == CarClass.A ? "ALL CLASSES" : "CLASS " + max + " OR LOWER";
    }
}
