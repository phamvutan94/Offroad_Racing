using ALIyerEdon;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// The only place in the shared race-UI prefab that references the race scene's systems.
    /// Each scene overrides these fields once; every button / EventTrigger in the prefab calls the proxy methods
    /// below, so the prefab itself never stores scene references and can be edited in one place.
    /// </summary>
    public sealed class RaceSceneLinks : MonoBehaviour
    {
        [Header("Scene systems (set per scene)")]
        [SerializeField] private Race_Manager raceManager;
        [SerializeField] private Pause_Menu pauseMenu;
        [SerializeField] private InputSystem inputSystem;
        [SerializeField] private Nitro nitro;
        [SerializeField] private Load_Settings loadSettings;
        [SerializeField] private Checkpoint_Manager checkpointManager;
        [SerializeField] private Behaviour sunShaftEffect;
        [SerializeField] private string trackTitle = "TRACK 1";
        [Tooltip("Camera used after the finish line (CameraSwitch slot 0, the Main Camera); finish FX are attached to it")]
        [SerializeField] private Transform finishCamera;
        [Tooltip("Two AI lanes either side of the centre (Path_2, Path_3); their average is the track centreline")]
        [SerializeField] private Waypoint_System[] trackLanes;
        [Tooltip("Horizontal distance from the centreline beyond which the player's car counts as off the track")]
        [SerializeField] private float trackLimit = 30f;
        [Tooltip("Root of the invisible guard walls (TrackGuardWalls). When set, the off-track limit follows the walls at each point of the track; trackLimit is the fallback where there is no wall.")]
        [SerializeField] private Transform guardWalls;
        [Tooltip("The map's baked reflection probe (Lighting/Reflection Probe); CarLighting reuses its cubemap on the car")]
        [SerializeField] private ReflectionProbe environmentProbe;

        [Header("Inside the prefab")]
        [SerializeField] private Text[] trackTitleLabels;
        [SerializeField] private Text trackSubtitle;

        [Header("Start")]
        [Tooltip("Start the race as soon as the game would show the pre-race menu (no START button).")]
        [SerializeField] private bool autoStart = true;
        [SerializeField] private GameObject raceMenus;   // Race_Manager.startUI / raceFinishUI
        [SerializeField] private GameObject resultScreen;
        [Tooltip("Race time for the quit / restart analytics events")]
        [SerializeField] private RaceHUD hud;

        private bool autoStarted, startLogged;

        public Race_Manager RaceManager => raceManager;
        public Pause_Menu PauseMenu => pauseMenu;
        public InputSystem InputSystem => inputSystem;
        public Load_Settings LoadSettings => loadSettings;
        public Checkpoint_Manager CheckpointManager => checkpointManager;
        public Behaviour SunShaftEffect => sunShaftEffect;
        public string TrackTitle => trackTitle;
        public Transform FinishCamera => finishCamera;
        public Waypoint_System[] TrackLanes => trackLanes;
        public float TrackLimit => trackLimit;
        public Transform GuardWalls => guardWalls;
        public ReflectionProbe EnvironmentProbe => environmentProbe;

        private void Start()
        {
            foreach (Text t in trackTitleLabels) if (t != null) t.text = trackTitle;
            if (trackSubtitle != null && raceManager != null)
                trackSubtitle.text = "CIRCUIT  /  " + raceManager.totalLaps + (raceManager.totalLaps == 1 ? " LAP" : " LAPS");
        }

        private void Update()
        {
            // Race_Manager activates the menus root when it is ready to start; the result screen is still hidden then.
            if (!autoStart || autoStarted || raceManager == null) return;
            if (raceMenus.activeInHierarchy && !resultScreen.activeSelf)
            {
                autoStarted = true;
                StartRace();
            }
        }

        // ---- menu proxies (buttons) ----
        public void StartRace()
        {
            raceManager.StartRace_Button();
            if (startLogged) return;
            startLogged = true;
            GameAnalytics.RaceStart(raceManager.totalLaps);
            GameAds.ShowBanner(); // the HUD's AdBannerSpace pushes the controls above it
        }

        public void Pause() => pauseMenu.Pause();
        public void Resume() => pauseMenu.Resume();

        public void Restart()
        {
            LogLeft(true);
            GameAds.ShowInterstitial("race_restart", () => SceneNavigation.ReloadActive(null, trackTitle));
        }

        public void ExitToGarage()
        {
            LogLeft(false);
            // an interstitial first when GameAds says one is due (after the finish or leaving mid-race)
            GameAds.ShowInterstitial("race_to_garage", () => SceneNavigation.Load(SceneNavigation.GarageScene, null, "GARAGE"));
        }

        /// Leaving before the finish line (the result screen's buttons use the same proxies, after the finish).
        private void LogLeft(bool restart)
        {
            if (!startLogged || resultScreen.activeInHierarchy) return;
            GameAnalytics.RaceLeft(restart, ProgressPercent(), hud != null ? hud.RaceTime : 0f);
        }

        /// Same progress as the HUD: checkpoints passed over all laps.
        private int ProgressPercent()
        {
            Car_Position position = raceManager != null ? raceManager.PlayerPosition : null;
            if (position == null) return 0;
            int laps = Mathf.Max(1, raceManager.totalLaps);
            int checkpoints = checkpointManager != null ? Mathf.Max(1, checkpointManager.checkpoints.Count) : 1;
            float done = (Mathf.Max(0, position.currentLap - 1) * checkpoints + position.currentCheckpoint) / (float)(laps * checkpoints);
            return Mathf.RoundToInt(Mathf.Clamp01(done) * 100f);
        }
        public void SwitchCamera() => inputSystem.Switch_Camera();

        // ---- driving proxies (EventTriggers on the touch controls) ----
        public void Throttle() => inputSystem.Throttle();
        public void ThrottleRelease() => inputSystem.ThrottleRelease();
        public void Brake(bool pressed) => inputSystem.Brake(pressed);
        public void HandBrake(bool pressed) => inputSystem.Hand_Brake(pressed);
        public void Steer(bool right) => inputSystem.Steer(right);
        public void SteerRelease() => inputSystem.SteerRelease();
        public void NitroPress() => nitro.Apply_Nitro();
        public void NitroRelease() => nitro.Release_Nitro();
    }
}
