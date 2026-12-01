using System.Collections;
using ALIyerEdon;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Finish screen. Race_Manager.Finish_Race activates it and Start_Finish_UI grants the award coins;
    /// this view then shows the final position, reward and standings.
    /// </summary>
    public sealed class RaceResultView : MonoBehaviour
    {
        [SerializeField] private RaceSceneLinks links;
        [SerializeField] private Start_Finish_UI startFinish;
        [SerializeField] private RaceHUD hud;

        [SerializeField] private Text positionText;
        [SerializeField] private Text captionText;
        [SerializeField] private Text rewardText;
        [SerializeField] private Text[] rowPositions;
        [SerializeField] private Text[] rowNames;
        [SerializeField] private Text[] rowTimes;
        [SerializeField] private Image[] rowBackgrounds;
        [SerializeField] private Color playerRowColor = RaceUITheme.Accent;
        [SerializeField] private Color otherRowColor = RaceUITheme.Row;

        [Header("Stars (win, under the target time, no crashes)")]
        [SerializeField] private TrackStarsConfig starsConfig;
        [Tooltip("Time attack: records the run and replays the best one")]
        [SerializeField] private TimeAttackGhost timeAttack;
        [Tooltip("Rare car shards for a win")]
        [SerializeField] private ChestConfig shardConfig;
        [SerializeField] private Image[] starIcons;
        [SerializeField] private Text[] starGoals;
        [SerializeField] private Color starOn = RaceUITheme.Gold;
        [SerializeField] private Color starOff = new Color(1f, 1f, 1f, 0.18f);
        [SerializeField] private Color goalDone = RaceUITheme.Gold;
        [SerializeField] private Color goalMissed = RaceUITheme.Muted;

        [Header("Rewarded ad: double the race coins")]
        [SerializeField] private RewardedAdButton doubleCoins;

        [Header("Entrance")]
        [SerializeField] private UISequenceAnimator entrance;
        [Tooltip("Seconds after the screen appears before the player's car brakes to a stop")]
        [SerializeField] private float stopCarDelay = 0.15f;
        [SerializeField] private float stopCarDamping = 2.5f;

        [Header("Finish FX (Epic Toon FX confetti, spawned around the player's car)")]
        [SerializeField] private GameObject confettiCannon;   // directional, fired from both sides of the car
        [SerializeField] private GameObject confettiShower;   // falls over the car
        [SerializeField] private GameObject confettiBlast;    // one burst in the middle of the screen
        [SerializeField] private float cannonSide = 4.5f;
        [SerializeField] private float showerHeight = 7f;
        [SerializeField] private float confettiScale = 2f;

        private void OnEnable()
        {
            if (hud != null) hud.MarkFinished();
            Tutorial.FinishRace(); // the guided first race is over: the garage tour comes next
            GameAds.HideBanner();  // the banner is for driving only
            StartCoroutine(FillNextFrame());
            PlayConfetti();
            StartCoroutine(StopPlayerCar());
        }

        private IEnumerator FillNextFrame()
        {
            yield return null; // Start_Finish_UI.Update_Award runs right after this screen is activated
            Race_Manager raceManager = links.RaceManager;
            Car_Position player = raceManager.PlayerPosition;
            if (player == null) yield break;

            if (TimeAttack.Active) { ShowTimeAttack(raceManager); yield break; }

            int place = player.currentPosition;
            int reward = place == 0 ? startFinish.goldAward : place == 1 ? startFinish.bronzeAward : place == 2 ? startFinish.silverAward : 0;
            positionText.text = GameSave.Ordinal(place);
            captionText.text = place == 0 ? "TRAIL CONQUERED" : place < 3 ? "ON THE PODIUM" : "KEEP PUSHING";
            int starCoins = ShowStars(raceManager, place);
            int total = reward + starCoins;
            if (total > 0) countUp = StartCoroutine(CountUp(total)); else rewardText.text = "NO REWARD";
            OfferDouble(total);
            GameSave.NotifyCoinsChanged();
            // before WeekendEvent.TryReport, which ends the event race (the mode parameter reads it)
            GameAnalytics.RaceFinish(place + 1, hud != null ? hud.RaceTime : 0f, total,
                starsConfig != null && starsConfig.coinsPerStar > 0 ? starCoins / starsConfig.coinsPerStar : 0, Crashes(raceManager));
            // the coins are already added; the garage shows the "coins received" popup for them
            string shardNote = "";
            if (place == 0 && shardConfig != null && shardConfig.raceWinShards > 0)
            {
                ShardGain gain = CarShards.Add(shardConfig, shardConfig.raceWinShards);
                if (gain.car >= 0) shardNote = gain.unlocked ? "\nA rare car is unlocked!" : "\n+" + gain.added + " rare car shard (" + gain.total + " / " + gain.needed + ")";
            }
            string eventNote = WeekendEvent.TryReport(place) ? "\nWeekend event race counted!" : "";
            GameSave.AddPendingReward(total, GameSave.Ordinal(place) + " place in " + links.TrackTitle
                                             + (starCoins > 0 ? " + new stars" : "") + shardNote + eventNote);
            GameSave.RecordRaceResult(place);
            SeasonPass.AddXp(place == 0 ? SeasonPass.XpWin : place < 3 ? SeasonPass.XpPodium : SeasonPass.XpFinish);
            DailyMissions.Report(MissionType.FinishRaces);
            if (place == 0) DailyMissions.Report(MissionType.WinRaces);
            if (place < 3) DailyMissions.Report(MissionType.Podiums);
            DailyMissions.Report(MissionType.EarnCoins, reward);

            for (int i = 0; i < rowNames.Length; i++)
            {
                string racer = raceManager.GetRacerNameAtPosition(i);
                bool used = racer.Length > 0;
                rowBackgrounds[i].gameObject.SetActive(used);
                if (!used) continue;
                bool isPlayer = racer == raceManager.PlayerName;
                rowPositions[i].text = (i + 1).ToString("00");
                rowNames[i].text = racer.ToUpperInvariant();
                rowTimes[i].text = isPlayer && hud != null ? RaceHUD.FormatTime(hud.RaceTime) : "RACING";
                rowBackgrounds[i].color = isPlayer ? playerRowColor : otherRowColor;
            }
        }

        /// Time attack result: the time, the record and the gap; a new record is saved with its ghost and paid.
        private void ShowTimeAttack(Race_Manager raceManager)
        {
            float time = hud != null ? hud.RaceTime : 0f;
            string scene = gameObject.scene.name;
            float best = TimeAttack.Best(scene);
            GhostRun run = timeAttack != null ? timeAttack.Finish(time, GameSave.SelectedCar) : null;
            if (run == null) run = new GhostRun { car = GameSave.SelectedCar, time = time };
            bool record = TimeAttack.Submit(scene, run);

            positionText.text = RaceHUD.FormatTime(time);
            captionText.text = record ? (best > 0f ? "NEW RECORD!  " + TimeAttack.Delta(time - best) : "FIRST RECORD!")
                                      : "BEST " + RaceHUD.FormatTime(best) + "  " + TimeAttack.Delta(time - best);
            int coins = record ? TimeAttack.RecordReward : 0;
            if (coins > 0)
            {
                GameSave.Coins += coins;
                countUp = StartCoroutine(CountUp(coins));
                GameSave.AddPendingReward(coins, "New time attack record on " + links.TrackTitle + ": " + RaceHUD.FormatTime(time));
            }
            else rewardText.text = "NO REWARD";
            OfferDouble(coins);
            GameSave.NotifyCoinsChanged();
            GameAnalytics.RaceFinish(0, time, coins, 0, Crashes(raceManager));
            DailyMissions.Report(MissionType.FinishRaces);
            SeasonPass.AddXp(SeasonPass.XpTimeAttack);

            string[] lines = { "TIME  " + RaceHUD.FormatTime(time),
                               "RECORD  " + RaceHUD.FormatTime(record ? time : best),
                               record ? "+" + TimeAttack.RecordReward + " COINS FOR THE RECORD" : "BEAT YOUR GHOST TO SET A RECORD" };
            for (int i = 0; i < starGoals.Length; i++)
            {
                if (i < starIcons.Length) starIcons[i].enabled = false; // no stars in time attack
                starGoals[i].text = i < lines.Length ? lines[i] : "";
                starGoals[i].color = i == 2 && !record ? goalMissed : goalDone;
            }
            for (int i = 0; i < rowNames.Length; i++)
            {
                rowBackgrounds[i].gameObject.SetActive(i == 0);
                if (i != 0) continue;
                rowPositions[i].text = "01";
                rowNames[i].text = raceManager.PlayerName.ToUpperInvariant();
                rowTimes[i].text = RaceHUD.FormatTime(time);
                rowBackgrounds[i].color = playerRowColor;
            }
        }

        /// x2 COINS: one rewarded ad pays the race coins again. Not in the guided first race.
        private void OfferDouble(int coins)
        {
            if (doubleCoins == null) return;
            bool offer = coins > 0 && !RaceTutorial.Running;
            doubleCoins.gameObject.SetActive(offer);
            if (!offer) return;
            doubleCoins.Label = "x2  +" + coins.ToString("N0");
            doubleCoins.Rewarded -= doubleHandler;
            doubleHandler = () =>
            {
                doubleCoins.gameObject.SetActive(false);
                GameSave.Coins += coins;
                string source = GameSave.PendingRewardSource;
                GameSave.AddPendingReward(coins, source.Length > 0 ? source + "\nDoubled by a video!" : "Doubled race reward");
                GameAnalytics.EarnCoins(coins, "ad_race_x2");
                if (countUp != null) StopCoroutine(countUp);
                rewardText.text = "+" + (coins * 2).ToString("N0") + " COINS";
                GameSave.NotifyCoinsChanged();
            };
            doubleCoins.Rewarded += doubleHandler;
        }

        private System.Action doubleHandler;
        private Coroutine countUp;

        private static int Crashes(Race_Manager raceManager)
        {
            EasyCarController car = raceManager.PlayerCar;
            CarImpactCounter impacts = car != null ? car.GetComponent<CarImpactCounter>() : null;
            return impacts != null ? impacts.Crashes : 0;
        }

        /// Grades this race against the track's 3 goals, saves new stars, pays their coins and fills the star row.
        /// Returns the coins paid for new stars.
        private int ShowStars(Race_Manager raceManager, int place)
        {
            if (starsConfig == null || starIcons == null || starIcons.Length < TrackStars.PerTrack) return 0;
            int level = raceManager.levelID;
            float target = starsConfig.TargetFor(level);
            float time = hud != null ? hud.RaceTime : float.MaxValue;
            EasyCarController car = raceManager.PlayerCar;
            CarImpactCounter impacts = car != null ? car.GetComponent<CarImpactCounter>() : null;

            int mask = 0;
            if (place == 0) mask |= TrackStars.Win;
            // the guided race is shorter than the track's target, so it cannot earn the time star
            if (target > 0f && time <= target && !RaceTutorial.Running) mask |= TrackStars.Time;
            if (impacts != null && impacts.Crashes == 0) mask |= TrackStars.Clean;
            int added = TrackStars.Earn(level, mask);
            int coins = TrackStars.Count(added) * starsConfig.coinsPerStar;
            if (coins > 0) GameSave.Coins += coins;

            int best = TrackStars.Get(level);
            string[] goals = { "WIN THE RACE", "FINISH UNDER " + (int)(target / 60f) + ":" + ((int)target % 60).ToString("00"), "NO CRASHES" };
            for (int i = 0; i < TrackStars.PerTrack; i++)
            {
                int bit = 1 << i;
                starIcons[i].color = (best & bit) != 0 ? starOn : starOff;
                if (starGoals != null && i < starGoals.Length && starGoals[i] != null)
                {
                    starGoals[i].text = goals[i] + ((added & bit) != 0 ? "   +" + starsConfig.coinsPerStar.ToString("N0") : "");
                    starGoals[i].color = (mask & bit) != 0 ? goalDone : goalMissed;
                }
                if ((added & bit) != 0) StartCoroutine(PopStar(starIcons[i].rectTransform, 0.6f + 0.25f * i));
            }
            if (added != 0) DailyMissions.Report(MissionType.EarnStars, TrackStars.Count(added));
            return coins;
        }

        private IEnumerator PopStar(RectTransform star, float delay)
        {
            star.localScale = Vector3.zero;
            float wait = (entrance != null ? entrance.Duration - 0.5f : 0f) + delay;
            float start = Time.realtimeSinceStartup + wait;
            while (Time.realtimeSinceStartup < start) yield return null;
            const float duration = 0.35f;
            for (float t = 0; t < duration; t = Time.realtimeSinceStartup - start)
            {
                float k = t / duration;
                star.localScale = Vector3.one * (1f + 0.45f * Mathf.Sin(k * Mathf.PI) * (1f - k * 0.5f)) * Mathf.Min(1f, k * 3f);
                yield return null;
            }
            star.localScale = Vector3.one;
        }

        private IEnumerator CountUp(int reward)
        {
            rewardText.text = "+0 COINS";
            float wait = entrance != null ? entrance.Duration - 0.5f : 0f;
            float start = Time.realtimeSinceStartup + wait;
            while (Time.realtimeSinceStartup < start) yield return null;
            const float duration = 0.9f;
            for (float t = 0; t < duration; t = Time.realtimeSinceStartup - start)
            {
                float k = 1f - Mathf.Pow(1f - t / duration, 3f);
                rewardText.text = "+" + Mathf.RoundToInt(reward * k).ToString("N0") + " COINS";
                yield return null;
            }
            rewardText.text = "+" + reward.ToString("N0") + " COINS";
        }

        /// The original game hands the player's car to its AI after the finish line; brake it to a stop instead.
        private IEnumerator StopPlayerCar()
        {
            for (float t = 0; t < stopCarDelay; t += Time.unscaledDeltaTime) yield return null;
            EasyCarController car = links.RaceManager != null ? links.RaceManager.PlayerCar : null;
            if (car == null) yield break;
            Car_AI ai = car.GetComponent<Car_AI>();
            if (ai != null) ai.enabled = false;
            Rigidbody body = car.GetComponent<Rigidbody>();
            while (car != null && isActiveAndEnabled)
            {
                car.throttleInput = 0f;
                car.steerInput = 0f;
                if (body != null)
                {
                    // EasyCarController resets the rigidbody drag every frame, so damp the horizontal velocity here
                    float k = Mathf.Exp(-stopCarDamping * Time.fixedDeltaTime);
                    Vector3 v = body.linearVelocity;
                    body.linearVelocity = new Vector3(v.x * k, v.y, v.z * k);
                    body.angularVelocity *= k;
                    if (new Vector2(v.x, v.z).sqrMagnitude < 0.25f) body.linearVelocity = new Vector3(0f, Mathf.Min(0f, v.y), 0f);
                }
                yield return new WaitForFixedUpdate();
            }
        }

        private void PlayConfetti()
        {
            Transform cam = links.FinishCamera;
            if (cam != null)
            {
                // attached to the finish camera so the celebration is always on screen
                // spread over the whole view (about +-9 m wide at 8 m in front of the camera on a 19.5:9 screen)
                if (confettiBlast != null)
                    foreach (var p in BlastSpots)
                        Spawn(confettiBlast, cam, p, Quaternion.LookRotation(Vector3.up), 1.8f, 7f);
                if (confettiCannon != null)
                    foreach (float side in new[] { -1f, 1f })
                        Spawn(confettiCannon, cam, new Vector3(side * 7.5f, -4f, 8f),
                              Quaternion.LookRotation(new Vector3(-side * 0.4f, 1f, 0.1f)), 1.8f, 7f);
                if (confettiShower != null)
                {
                    GameObject fx = Spawn(confettiShower, cam, new Vector3(0f, 5f, 7f), Quaternion.Euler(270f, 0f, 0f), 1.6f, 9f);
                    WidenShower(fx, 22f, 6f, 1.6f);
                }
                return;
            }
            // fallback: around the player's car
            EasyCarController car = links.RaceManager != null ? links.RaceManager.PlayerCar : null;
            if (car == null) return;
            Transform t = car.transform;
            if (confettiCannon != null)
                foreach (float side in new[] { -1f, 1f })
                {
                    GameObject fx = Instantiate(confettiCannon, t.position + t.right * side * cannonSide, Quaternion.LookRotation(Vector3.up * 1.6f - t.right * side));
                    fx.transform.localScale = Vector3.one * confettiScale;
                    Destroy(fx, 8f);
                }
            if (confettiShower != null)
            {
                GameObject fx = Instantiate(confettiShower, t.position + Vector3.up * showerHeight, confettiShower.transform.rotation);
                fx.transform.localScale = Vector3.one * confettiScale;
                Destroy(fx, 10f);
            }
        }

        private static readonly Vector3[] BlastSpots =
        {
            new Vector3(-6f, 1.5f, 8f), new Vector3(6f, 1.5f, 8f), new Vector3(-3f, -1.5f, 7f), new Vector3(3f, -1.5f, 7f), new Vector3(0f, 2.5f, 9f),
        };

        /// Stretches the shower's emitter box to width x depth metres (keeping the density) so it covers the screen.
        private static void WidenShower(GameObject fx, float width, float depth, float scale)
        {
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
            {
                var shape = ps.shape; Vector3 box = shape.scale;
                float kx = width / Mathf.Max(0.01f, box.x * scale), ky = depth / Mathf.Max(0.01f, box.y * scale);
                shape.scale = new Vector3(box.x * kx, box.y * ky, box.z);
                var emission = ps.emission; emission.rateOverTimeMultiplier *= kx * ky;
                var main = ps.main; main.maxParticles = Mathf.Max(main.maxParticles, 3000);
            }
        }

        private static GameObject Spawn(GameObject prefab, Transform parent, Vector3 localPos, Quaternion localRot, float scale, float life)
        {
            GameObject fx = Instantiate(prefab, parent);
            fx.transform.localPosition = localPos;
            fx.transform.localRotation = localRot;
            fx.transform.localScale = Vector3.one * scale;
            Destroy(fx, life);
            return fx;
        }
    }
}
