using System;
using System.Collections;
using System.Collections.Generic;
using ALIyerEdon;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Guided first race (Tutorial stage Race on <see cref="Tutorial.RaceScene"/>): one lap against slower AI.
    /// Each hint slows the game down and points at one control until the player uses it:
    /// throttle at the start, steering before the first curve, brake before a sharp curve, nitro on a straight,
    /// handbrake at the next curve. Curves come from the scene's AI lane (RaceSceneLinks.TrackLanes).
    /// </summary>
    public sealed class RaceTutorial : MonoBehaviour
    {
        [SerializeField] private RaceSceneLinks links;
        [SerializeField] private TutorialOverlay overlay;

        [Header("Controls to point at")]
        [SerializeField] private RectTransform throttle;
        [Tooltip("Left and right steering buttons (one hole around both)")]
        [SerializeField] private RectTransform[] steering;
        [SerializeField] private RectTransform brake;
        [SerializeField] private RectTransform nitro;
        [SerializeField] private RectTransform handbrake;

        [Header("Coach lines")]
        [SerializeField, TextArea] private string welcomeText = "Welcome, rookie! I'm your coach. Let's drive one practice lap together.";
        [SerializeField, TextArea] private string throttleText = "Hold GAS to get moving!";
        [SerializeField, TextArea] private string steerText = "Curve ahead! Hold LEFT or RIGHT to steer along the road.";
        [SerializeField, TextArea] private string brakeText = "Sharp turn coming. Tap BRAKE to slow down or you'll fly off!";
        [SerializeField, TextArea] private string nitroText = "Long straight! Hit NITRO for a speed boost.";
        [SerializeField, TextArea] private string handbrakeText = "Pro tip: hold the HANDBRAKE in a turn to drift.";

        [Header("Race")]
        [SerializeField, Min(1)] private int laps = 1;
        [Tooltip("AI top speed multiplier so a new player can win")]
        [SerializeField, Range(0.4f, 1f)] private float aiSpeedFactor = 0.8f;
        [SerializeField, Range(0.05f, 1f)] private float slowMotion = 0.3f;

        [Header("Hint timing")]
        [Tooltip("Game seconds between two hints")]
        [SerializeField] private float minGap = 3f;
        [Tooltip("Game seconds a hint waits for its road situation before showing anyway")]
        [SerializeField] private float fallbackDelay = 18f;
        [Tooltip("Real seconds a hint stays up when the player does not react")]
        [SerializeField] private float hintTimeout = 10f;
        [SerializeField] private float minSpeed = 12f;

        [Header("Road reading (AI lane)")]
        [Tooltip("Turn angle (deg) within the look-ahead that counts as a curve")]
        [SerializeField] private float curveAngle = 25f;
        [Tooltip("Turn angle (deg) that needs the brake")]
        [SerializeField] private float sharpAngle = 45f;
        [Tooltip("Largest turn angle (deg) over the straight look-ahead that still counts as straight")]
        [SerializeField] private float straightAngle = 8f;
        [SerializeField] private Vector2 curveLookAhead = new Vector2(15f, 70f);
        [SerializeField] private float straightLookAhead = 110f;

        /// True while the guided race is loaded (the result screen skips the time star: the race is shorter).
        public static bool Running { get; private set; }

        private bool active, skipped, tapped;
        private int step;
        private float normalTimeScale = 1f, normalFixedDelta = 0.02f, lastHint;
        private readonly List<Vector3> lane = new List<Vector3>();
        private int nearest;

        private void Awake()
        {
            active = Tutorial.Current == Tutorial.Stage.Race && gameObject.scene.name == Tutorial.RaceScene
                     && !TimeAttack.Active && links.RaceManager != null;
            Running = active;
            // before Race_Manager.Start reads it
            if (active) links.RaceManager.totalLaps = laps;
        }

        private void OnEnable()
        {
            overlay.Tapped += OnTapped;
            overlay.SkipPressed += Skip;
        }

        private void OnDisable()
        {
            overlay.Tapped -= OnTapped;
            overlay.SkipPressed -= Skip;
        }

        private void OnDestroy()
        {
            if (active && !skipped) RestoreTime();
            Running = false;
        }

        private void OnTapped() => tapped = true;

        private void LogStep(string name) => GameAnalytics.TutorialStep("race", ++step, name);

        private void Skip()
        {
            skipped = true;
            overlay.Hide();
            RestoreTime();
            Tutorial.Complete();
            GameAnalytics.TutorialSkip("race", step);
            StopAllCoroutines();
        }

        private IEnumerator Start()
        {
            if (!active) yield break;
            Race_Manager race = links.RaceManager;
            normalTimeScale = race.timeScale;
            normalFixedDelta = Time.fixedDeltaTime;
            BuildLane();

            while (race.PlayerCar == null || (SceneLoadingService.Instance != null && SceneLoadingService.Instance.IsLoading))
                yield return null;
            SlowAi(race);
            yield return new WaitForSecondsRealtime(0.5f);

            // welcome: everything frozen until the player taps
            Time.timeScale = 0f;
            tapped = false;
            LogStep("welcome");
            overlay.Show(welcomeText, (RectTransform)null, true);
            while (!tapped) yield return null;
            overlay.Hide();
            RestoreTime();

            EasyCarController car = race.PlayerCar;
            InputSystem input = links.InputSystem;
            while (!links.PauseMenu.raceIsStarted) yield return null;

            yield return Hint("throttle", throttleText, throttle, () => input.MotorInput > 0.5f, 0.3f);
            yield return WaitFor(() => CurveAhead(car) > curveAngle, car);
            yield return Hint("steer", steerText, steering, () => Mathf.Abs(input.SteerInput) > 0.4f, 0.25f);
            yield return WaitFor(() => CurveAhead(car) > sharpAngle && car.currentSpeed > minSpeed * 2f, car);
            yield return Hint("brake", brakeText, brake, () => input.MotorInput < -0.5f, 0.2f);
            yield return WaitFor(() => StraightAhead(car), car);
            Nitro_Feature tank = car.GetComponent<Nitro_Feature>();
            if (tank != null && tank.enableNitro)
            {
                tank.Amount = 100f; // full tank for the lesson
                yield return Hint("nitro", nitroText, nitro, () => car.nitro_Mode, 0.15f);
            }
            yield return WaitFor(() => CurveAhead(car) > curveAngle, car);
            yield return Hint("handbrake", handbrakeText, handbrake, () => input.HandBrakeHeld, 0.2f);
        }

        private void SlowAi(Race_Manager race)
        {
            if (race.CarPositions == null) return;
            foreach (Car_Position racer in race.CarPositions)
            {
                if (racer == null || racer == race.PlayerPosition) continue;
                EasyCarController ai = racer.GetComponent<EasyCarController>();
                if (ai == null) continue;
                ai.maxSpeed *= aiSpeedFactor;
                ai.originalMaxSpeed *= aiSpeedFactor;
            }
        }

        /// Waits (game time) for the road situation, at least minGap after the last hint; shows anyway after fallbackDelay.
        private IEnumerator WaitFor(Func<bool> situation, EasyCarController car)
        {
            float since = Time.time;
            while (true)
            {
                bool ready = Time.time - lastHint >= minGap && car != null && Mathf.Abs(car.currentSpeed) >= minSpeed;
                if (ready && (situation() || Time.time - since > fallbackDelay)) yield break;
                yield return null;
            }
        }

        /// Slow motion + highlight until done() holds for holdSeconds (real time), or the hint times out.
        private IEnumerator Hint(string name, string text, RectTransform target, Func<bool> done, float holdSeconds) =>
            Hint(name, text, new[] { target }, done, holdSeconds);

        private IEnumerator Hint(string name, string text, RectTransform[] targets, Func<bool> done, float holdSeconds)
        {
            LogStep(name);
            overlay.Show(text, targets, false);
            SetSlowMotion();
            float held = 0f, start = Time.unscaledTime;
            while (Time.unscaledTime - start < hintTimeout)
            {
                held = done() ? held + Time.unscaledDeltaTime : 0f;
                if (held >= holdSeconds) break;
                yield return null;
            }
            overlay.Hide();
            RestoreTime();
            lastHint = Time.time;
        }

        private void SetSlowMotion()
        {
            Time.timeScale = normalTimeScale * slowMotion;
            Time.fixedDeltaTime = normalFixedDelta * slowMotion;
        }

        private void RestoreTime()
        {
            Time.timeScale = normalTimeScale;
            Time.fixedDeltaTime = normalFixedDelta;
        }

        // ---- road reading ----

        private void BuildLane()
        {
            lane.Clear();
            Waypoint_System[] lanes = links.TrackLanes;
            if (lanes == null || lanes.Length == 0 || lanes[0] == null) return;
            foreach (Transform w in lanes[0].waypoints) if (w != null) lane.Add(w.position);
        }

        private int Nearest(Vector3 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < lane.Count; i++)
            {
                Vector3 d = lane[i] - p; d.y *= 0.5f;
                float s = d.sqrMagnitude;
                if (s < best) { best = s; nearest = i; }
            }
            return nearest;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// Largest heading change (deg) of the lane between from and to metres ahead of the car.
        private float TurnAhead(EasyCarController car, float from, float to)
        {
            if (car == null || lane.Count < 3) return 0f;
            int n = lane.Count, i = Nearest(car.transform.position);
            Vector3 heading = Flat(lane[(i + 1) % n] - lane[i]);
            float dist = 0f, max = 0f;
            for (int k = 0; k < n && dist < to; k++)
            {
                Vector3 a = lane[(i + k) % n], b = lane[(i + k + 1) % n];
                Vector3 seg = Flat(b - a);
                if (dist >= from && seg.sqrMagnitude > 0.01f) max = Mathf.Max(max, Vector3.Angle(heading, seg));
                dist += seg.magnitude;
            }
            return max;
        }

        private float CurveAhead(EasyCarController car) => TurnAhead(car, curveLookAhead.x, curveLookAhead.y);

        private bool StraightAhead(EasyCarController car) => lane.Count >= 3 && TurnAhead(car, 0f, straightLookAhead) < straightAngle;
    }
}
