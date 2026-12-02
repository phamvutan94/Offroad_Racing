using ALIyerEdon;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Car showroom: spawns the selected car prefab at the garage spawn point, handles buying (coins)
    /// and starting the race on the track chosen in the World Tour. Replaces the old CarSelect UI logic
    /// and keeps its PlayerPrefs keys ("CarID", "Car{i}", "TotalScores").
    /// </summary>
    public sealed class GarageCarSelector : MonoBehaviour
    {
        [Header("Cars")]
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private GameObject[] carPrefabs;
        [SerializeField] private int[] carPrices;
        [SerializeField] private string[] carNames;
        [Tooltip("Title art per car (Art/Cars/carN_title), shown on the tuning car card")]
        [SerializeField] private Sprite[] carTitles;

        [Header("Performance bars (stats from the tuning config, upgrades included)")]
        [SerializeField] private TuningConfig tuning;
        [Tooltip("Stat value (0..10) shown as an empty / full bar; a narrow range makes the differences between cars visible")]
        [SerializeField] private float statEmpty = 1f;
        [SerializeField] private float statFull = 10f;

        [Header("UI")]
        [SerializeField] private Text[] nameLabels;
        [SerializeField] private Text[] statusLabels;
        [Tooltip("Shows \"CLASS A\" etc. for the shown car")]
        [SerializeField] private Text[] classLabels;
        [SerializeField] private Text counterLabel;
        [SerializeField] private Text priceLabel;
        [SerializeField] private GameObject priceGroup;
        [SerializeField] private GameObject buyButton;
        [SerializeField] private StatBar speedBar;
        [SerializeField] private StatBar accelerationBar;
        [SerializeField] private StatBar handlingBar;
        [UnityEngine.Serialization.FormerlySerializedAs("nitroBar")]
        [SerializeField] private StatBar offroadBar;

        [Header("Car shards (free chest)")]
        [SerializeField] private ChestConfig chestConfig;
        [Tooltip("Shown for a car not owned yet once it has shards")]
        [SerializeField] private GameObject shardGroup;
        [SerializeField] private Slider shardBar;
        [SerializeField] private Text shardText;

        [Tooltip("Paints from the season pass, shown on the showroom car")]
        [SerializeField] private PaintConfig paints;

        [Tooltip("Car-only fill light and reflections of the showroom")]
        [SerializeField] private CarLighting carLighting;

        [Header("Flow")]
        [SerializeField] private UIDialog dialog;
        [SerializeField] private LevelSelector levelSelector;

        private int index;
        private GameObject spawnedCar;
        private bool statsShown;

        public int Index => index;
        public string CarDisplayName => CarName(index);
        public int CarCount => carPrefabs.Length;
        /// Re-reads ownership/stats after save data changed outside the garage UI (test menu).
        public void RefreshView() => Refresh();
        public Sprite CarTitle => index < carTitles.Length ? carTitles[index] : null;
        public TuningConfig Tuning => tuning;
        public string NameAt(int i) => CarName(i);
        public int PriceAt(int i) => i < carPrices.Length ? carPrices[i] : 0;
        public int[] Prices => carPrices;
        /// The car shown in the showroom (paint preview).
        public GameObject SpawnedCar => spawnedCar;
        /// Rare cars unlock with shards only (not sold for coins).
        public bool IsRareAt(int i) => chestConfig != null && chestConfig.IsRare(i);
        public int ShardsNeededAt(int i) => chestConfig != null ? chestConfig.ShardsNeeded(i) : 0;
        public Sprite TitleAt(int i) => i < carTitles.Length ? carTitles[i] : null;
        /// Raised after the view refreshed (car switched, bought, save data changed).
        public event System.Action Changed;

        /// Shows car i in the showroom (e.g. from the featured "new car" card).
        public void ShowCarAt(int i)
        {
            index = Mathf.Clamp(i, 0, carPrefabs.Length - 1);
            ShowCar();
        }

        private void Start()
        {
            TimeAttack.Active = false; // back in the garage: the next race is a normal one unless time attack starts it
            index = Mathf.Clamp(GameSave.SelectedCar, 0, carPrefabs.Length - 1);
            ShowCar();
        }

        private void OnEnable() { CarTuning.Changed += OnTuningChanged; FreeChest.Changed += Refresh; CarShards.Changed += Refresh; }
        private void OnDisable() { CarTuning.Changed -= OnTuningChanged; FreeChest.Changed -= Refresh; CarShards.Changed -= Refresh; }

        private void OnTuningChanged(int car)
        {
            if (car == index) RefreshStats();
        }

        public void Next() { index = (index + 1) % carPrefabs.Length; ShowCar(); }
        public void Previous() { index = (index + carPrefabs.Length - 1) % carPrefabs.Length; ShowCar(); }

        public void Buy()
        {
            if (GameSave.IsCarOwned(index)) return;
            if (IsRareAt(index))
            {
                dialog.ShowInfo("RARE CAR", CarName(index) + " can't be bought with coins. Collect " + ShardsNeededAt(index)
                                + " shards from free packs, daily missions and race wins to unlock it.");
                return;
            }
            int price = carPrices[index];
            dialog.Show("BUY " + CarName(index), "Unlock this car for " + price.ToString("N0") + " coins?", "BUY", () =>
            {
                if (GameSave.TrySpend(price)) { GameSave.SetCarOwned(index); GameSave.SelectedCar = index; Refresh(); GameAnalytics.CarBuy(index, price); }
                else dialog.ShowInfo("NOT ENOUGH COINS", "You need " + (price - GameSave.Coins).ToString("N0") + " more coins. Win races to earn more.");
            });
        }

        /// Starts the race with this car on the track selected in the World Tour.
        public void SelectAndRace()
        {
            if (!GameSave.IsCarOwned(index)) { Buy(); return; }
            GameSave.SelectedCar = index;
            // scene info read now: the selection must not change while an interstitial is open
            string scene = levelSelector.SelectedSceneName, title = levelSelector.SelectedTitle;
            var thumbnail = levelSelector.SelectedThumbnail;
            var titleArt = levelSelector.SelectedTitleArt;
            GameAds.ShowInterstitialOnPlay(() => SceneNavigation.Load(scene, thumbnail, title, titleArt));
        }

        private void ShowCar()
        {
            // hide the old car at once: Destroy waits for the end of the frame, and both cars overlapping
            // for a physics step can push the new one over
            if (spawnedCar != null) { spawnedCar.SetActive(false); Destroy(spawnedCar); }
            if (spawnPoint != null && carPrefabs[index] != null)
            {
                spawnedCar = Instantiate(carPrefabs[index], spawnPoint.position, spawnPoint.rotation);
                // showroom car: let the suspension settle but never roll off the platform
                Rigidbody body = spawnedCar.GetComponent<Rigidbody>();
                if (body != null)
                    body.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationY;
                if (carLighting != null) carLighting.RegisterCar(spawnedCar);
                if (paints != null) CarPaint.ApplySaved(spawnedCar, index, paints);
            }
            if (GameSave.IsCarOwned(index)) GameSave.SelectedCar = index;
            Refresh();
        }

        private void Refresh()
        {
            bool owned = GameSave.IsCarOwned(index);
            bool rare = IsRareAt(index);
            string price = rare ? CarShards.Get(index) + " / " + ShardsNeededAt(index) + " SHARDS" : carPrices[index].ToString("N0") + " COINS";
            foreach (Text t in nameLabels) if (t != null) t.text = CarName(index);
            foreach (Text t in statusLabels) if (t != null) t.text = owned ? "OWNED" : rare ? "RARE CAR" : price;
            if (classLabels != null && tuning != null)
                foreach (Text t in classLabels) if (t != null) t.text = "CLASS " + tuning.ClassOf(index);
            if (counterLabel != null) counterLabel.text = (index + 1).ToString("00") + " / " + carPrefabs.Length.ToString("00");
            if (priceLabel != null) priceLabel.text = price;
            if (priceGroup != null) priceGroup.SetActive(!owned);
            if (buyButton != null) buyButton.SetActive(!owned && !rare);
            RefreshShards(owned);
            RefreshStats();
            Changed?.Invoke();
        }

        private void RefreshShards(bool owned)
        {
            if (shardGroup == null || chestConfig == null) return;
            int shards = CarShards.Get(index);
            bool show = !owned && chestConfig.IsRare(index);
            shardGroup.SetActive(show);
            if (!show) return;
            int needed = Mathf.Max(1, chestConfig.ShardsNeeded(index));
            if (shardBar != null) shardBar.value = Mathf.Clamp01(shards / (float)needed);
            if (shardText != null) shardText.text = shards + " / " + needed;
        }

        private void RefreshStats()
        {
            if (tuning == null) return;
            float[] stats = tuning.Stats(index, CarTuning.Levels(tuning, index));
            SetStat(speedBar, stats[(int)TuningStat.Speed]);
            SetStat(accelerationBar, stats[(int)TuningStat.Acceleration]);
            SetStat(handlingBar, stats[(int)TuningStat.Handling]);
            SetStat(offroadBar, stats[(int)TuningStat.Offroad]);
            statsShown = true;
        }

        private void SetStat(StatBar bar, float stat)
        {
            if (bar == null) return;
            float value = Mathf.Clamp01(Mathf.InverseLerp(statEmpty, statFull, stat));
            // first fill jumps; switching cars or upgrading slides the bar
            if (statsShown) bar.AnimateTo(value); else bar.SetValue(value);
        }

        private string CarName(int i) => i < carNames.Length && !string.IsNullOrEmpty(carNames[i]) ? carNames[i] : "CAR " + (i + 1);
    }
}
