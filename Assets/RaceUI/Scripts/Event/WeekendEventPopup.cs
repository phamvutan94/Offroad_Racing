using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Weekend event page (garage banner): this week's track and class limit, a car picker among the owned cars that
    /// may enter, the RACE button (while the event is live) and the 3 reward goals. Keeps the garage banner up to date.
    /// Lives on an always-active object in the garage overlay; the Root child is toggled.
    /// </summary>
    public sealed class WeekendEventPopup : MonoBehaviour
    {
        [SerializeField] private EventConfig config;
        [SerializeField] private GarageCarSelector cars;
        [SerializeField] private LevelSelector levels;
        [SerializeField] private GameObject root;
        [SerializeField] private RectTransform panel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text tipText;

        [Header("Event card")]
        [SerializeField] private Image thumbnail;
        [SerializeField] private Text statusText;
        [SerializeField] private Text titleText;
        [SerializeField] private Text subtitleText;
        [SerializeField] private Image classBadge;
        [SerializeField] private Text classLetter;
        [SerializeField] private Text ruleText;
        [SerializeField] private Color[] classColors = { RaceUITheme.ClassC, RaceUITheme.ClassB, RaceUITheme.ClassA };

        [Header("Car picker")]
        [SerializeField] private Text carName;
        [SerializeField] private Image carBadge;
        [SerializeField] private Text carLetter;
        [SerializeField] private Button prevCar;
        [SerializeField] private Button nextCar;
        [SerializeField] private Button raceButton;
        [SerializeField] private Text raceLabel;
        [SerializeField] private Image raceImage;
        [SerializeField] private Color raceColor = new Color32(0x1F, 0xC4, 0x55, 0xFF);
        [SerializeField] private Color soonColor = new Color32(0x8C, 0x96, 0xA8, 0xFF);

        [Header("Goals")]
        [SerializeField] private EventGoalView[] goals;
        [SerializeField] private UIPopup rewardPopup;

        [Header("Garage banner")]
        [SerializeField] private Text bannerTitle;
        [SerializeField] private Text bannerTimer;
        [SerializeField] private GameObject bannerBadge;

        private readonly List<int> allowed = new List<int>();
        private int pick;
        private bool listening;
        private float nextTick;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            closeButton.onClick.AddListener(Close);
            prevCar.onClick.AddListener(() => Step(-1));
            nextCar.onClick.AddListener(() => Step(1));
            raceButton.onClick.AddListener(Race);
            for (int i = 0; i < goals.Length; i++)
            {
                int g = i;
                goals[i].ClaimButton.onClick.AddListener(() => Claim(g));
            }
        }

        private void OnEnable() { WeekendEvent.Changed += OnChanged; CarShards.Changed += OnChanged; }
        private void OnDisable() { WeekendEvent.Changed -= OnChanged; CarShards.Changed -= OnChanged; }

        private void Start()
        {
            WeekendEvent.CancelRace(); // back in the garage: no event race is running
            RefreshBanner();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            RefreshBanner();
            if (root.activeSelf) RefreshTimer();
        }

        private void OnChanged()
        {
            RefreshBanner();
            if (root.activeSelf) Refresh();
        }

        public void Open()
        {
            GameAnalytics.FeatureOpen("weekend_event");
            Listen();
            BuildCarList();
            Refresh();
            root.SetActive(true);
            StopAllCoroutines();
            StartCoroutine(Pop());
        }

        public void Close() => root.SetActive(false);

        private EventConfig.EventDef Current => WeekendEvent.Current(config);

        /// Owned cars the event accepts, strongest first; starts on the selected car when it may enter.
        private void BuildCarList()
        {
            allowed.Clear();
            var ev = Current;
            if (ev == null || cars == null || cars.Tuning == null) return;
            for (int i = 0; i < cars.CarCount; i++)
                if (GameSave.IsCarOwned(i) && cars.Tuning.ClassOf(i) <= ev.maxClass) allowed.Add(i);
            var t = cars.Tuning;
            allowed.Sort((a, b) => t.PerformanceIndex(t.Stats(b, CarTuning.Levels(t, b))).CompareTo(t.PerformanceIndex(t.Stats(a, CarTuning.Levels(t, a)))));
            pick = Mathf.Max(0, allowed.IndexOf(GameSave.SelectedCar));
        }

        private void Step(int dir)
        {
            if (allowed.Count == 0) return;
            pick = (pick + dir + allowed.Count) % allowed.Count;
            RefreshCar();
        }

        private void Refresh()
        {
            var ev = Current;
            if (ev == null) return;
            if (levels != null)
            {
                thumbnail.sprite = levels.ThumbnailAt(ev.track);
                subtitleText.text = levels.SubtitleAt(ev.track);
            }
            titleText.text = ev.title;
            classLetter.text = ev.maxClass.ToString();
            classBadge.color = CarCardView.ClassColor(classColors, ev.maxClass);
            ruleText.text = EventConfig.ClassRule(ev.maxClass);
            RefreshCar();
            for (int i = 0; i < goals.Length; i++)
            {
                bool used = i < config.goals.Length;
                goals[i].gameObject.SetActive(used);
                if (used) goals[i].Set(config.goals[i], WeekendEvent.Count(config.goals[i].type), WeekendEvent.IsClaimed(i));
            }
            RefreshTimer();
        }

        private void RefreshCar()
        {
            bool has = allowed.Count > 0;
            int car = has ? allowed[pick] : -1;
            carName.text = has ? cars.NameAt(car) : "NO CAR FOR THIS CLASS";
            carBadge.gameObject.SetActive(has);
            if (has)
            {
                CarClass cls = cars.Tuning.ClassOf(car);
                carLetter.text = cls.ToString();
                carBadge.color = CarCardView.ClassColor(classColors, cls);
            }
            prevCar.interactable = nextCar.interactable = allowed.Count > 1;
        }

        private void RefreshTimer()
        {
            bool live = WeekendEvent.IsLive(config);
            string time = WeekendEvent.Countdown(config);
            statusText.text = live ? "LIVE  /  ENDS IN " + time : "STARTS IN " + time;
            tipText.text = live ? "Race with the right class car to win coins and rare car shards."
                                : "A new event every weekend. Get your car ready!";
            raceButton.interactable = live && allowed.Count > 0;
            raceLabel.text = live ? "RACE" : "SOON";
            if (raceImage != null) raceImage.color = live && allowed.Count > 0 ? raceColor : soonColor;
        }

        private void RefreshBanner()
        {
            var ev = Current;
            if (ev == null) return;
            bool live = WeekendEvent.IsLive(config);
            if (bannerTitle != null) bannerTitle.text = ev.title;
            if (bannerTimer != null) bannerTimer.text = (live ? "ENDS IN " : "STARTS IN ") + WeekendEvent.Countdown(config);
            bool dot = WeekendEvent.AnyClaimable(config) || (live && WeekendEvent.Count(EventGoalType.Finish) == 0);
            if (bannerBadge != null && bannerBadge.activeSelf != dot) bannerBadge.SetActive(dot);
        }

        private void Race()
        {
            var ev = Current;
            if (ev == null || allowed.Count == 0 || !WeekendEvent.IsLive(config) || levels == null) return;
            GameSave.SelectedCar = allowed[pick];
            WeekendEvent.BeginRace();
            string scene = levels.SceneNameAt(ev.track), title = ev.title;
            var thumbnail = levels.ThumbnailAt(ev.track);
            var titleArt = levels.TitleArtAt(ev.track);
            GameAds.ShowInterstitialOnPlay(() => SceneNavigation.Load(scene, thumbnail, title, titleArt));
        }

        private void Claim(int goal)
        {
            int coins = WeekendEvent.Claim(config, goal, out ShardGain shards);
            if (coins <= 0 || rewardPopup == null) return;
            string text = "Weekend event reward!";
            if (shards.car >= 0) text += "\n" + CarShards.Describe(shards, cars != null ? cars.NameAt(shards.car) : "Rare car");
            rewardPopup.ShowCoinsReceived(config.goals[goal].coins, text);
        }

        private IEnumerator Pop()
        {
            for (float t = 0f; t < 0.22f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.22f;
                panel.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(k * Mathf.PI) - 0.25f * (1f - k) * (1f - k));
                yield return null;
            }
            panel.localScale = Vector3.one;
        }
    }
}
