using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// First-time player tutorial: a guided first race, then a guided tour of the garage (tuning, missions, race).
    /// Progress lives in PlayerPrefs so quitting halfway resumes at the same step.
    /// </summary>
    public static class Tutorial
    {
        public enum Stage { Race = 0, Garage = 1, Done = 2 }

        /// The track of the guided first race.
        public const string RaceScene = "Race_Track_1";

        private const string StageKey = "Tutorial_Stage";
        private const string GarageStepKey = "Tutorial_GarageStep";

        public static Stage Current
        {
            get
            {
                // Players who already raced before the tutorial existed never see it.
                if (!PlayerPrefs.HasKey(StageKey)) return GameSave.RacesPlayed > 0 ? Stage.Done : Stage.Race;
                return (Stage)Mathf.Clamp(PlayerPrefs.GetInt(StageKey), 0, 2);
            }
            private set { PlayerPrefs.SetInt(StageKey, (int)value); PlayerPrefs.Save(); }
        }

        public static bool IsDone => Current == Stage.Done;

        /// The garage tour runs after the first race, or when the player left that race early.
        public static bool GarageTourPending => Current != Stage.Done;

        public static int GarageStep
        {
            get => PlayerPrefs.GetInt(GarageStepKey, 0);
            set { PlayerPrefs.SetInt(GarageStepKey, value); PlayerPrefs.Save(); }
        }

        public static void FinishRace()
        {
            if (Current == Stage.Race) Current = Stage.Garage;
        }

        public static void Complete()
        {
            Current = Stage.Done;
            PlayerPrefs.DeleteKey(GarageStepKey);
            PlayerPrefs.Save();
        }

        /// Debug: play the tutorial again from the first race.
        public static void Restart()
        {
            Current = Stage.Race;
            PlayerPrefs.DeleteKey(GarageStepKey);
            PlayerPrefs.Save();
        }
    }
}
