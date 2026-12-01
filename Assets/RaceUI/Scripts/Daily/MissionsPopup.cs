using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Daily missions panel (3 missions + a bonus for finishing all). Lives on an always-active object in the garage
    /// overlay; the Root child is toggled. Draws today's missions on Start and keeps the tile badge up to date.
    /// </summary>
    public sealed class MissionsPopup : MonoBehaviour
    {
        [SerializeField] private MissionConfig config;
        [SerializeField] private GameObject root;
        [SerializeField] private RectTransform panel;
        [SerializeField] private MissionRowView[] rows;
        [Tooltip("Icon per MissionType, in enum order: FinishRaces, WinRaces, Podiums, UseNitro, EarnCoins, UpgradeCar, EarnStars")]
        [SerializeField] private Sprite[] typeIcons;

        [Header("Bonus")]
        [SerializeField] private Text bonusText;
        [SerializeField] private Text bonusReward;
        [SerializeField] private Slider bonusProgress;
        [SerializeField] private Button bonusButton;
        [SerializeField] private GameObject bonusClaimedMark;
        [Tooltip("Pill with the bonus progress, shown until the bonus can be claimed")]
        [SerializeField] private GameObject bonusProgressPill;

        [SerializeField] private Button closeButton;
        [SerializeField] private Text timerText;
        [Tooltip("Red dot on the garage tile, shown while a reward is ready to claim")]
        [SerializeField] private GameObject badge;
        [SerializeField] private UIPopup rewardPopup;
        [Header("Rare car shards (bonus)")]
        [SerializeField] private ChestConfig shardConfig;
        [Tooltip("Car names for the reward message")]
        [SerializeField] private GarageCarSelector cars;
        [Tooltip("Bonus card line telling the shards it gives")]
        [SerializeField] private Text bonusShardsText;

        private bool listening;
        private float nextTick;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            for (int i = 0; i < rows.Length; i++)
            {
                int slot = i;
                rows[i].ClaimButton.onClick.AddListener(() => Claim(slot));
            }
            bonusButton.onClick.AddListener(ClaimBonus);
            closeButton.onClick.AddListener(Close);
        }

        private void OnEnable() => DailyMissions.Changed += OnChanged;
        private void OnDisable() => DailyMissions.Changed -= OnChanged;

        private void Start()
        {
            DailyMissions.EnsureToday(config);
            RefreshBadge();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            if (!DailyMissions.IsToday) { DailyMissions.EnsureToday(config); if (root.activeSelf) Refresh(); }
            RefreshBadge();
            if (root.activeSelf && timerText != null) timerText.text = TimerText;
        }

        private static string TimerText => "Claim rewards for completed missions. New in " + DailyClock.Countdown();

        private void OnChanged()
        {
            RefreshBadge();
            if (root.activeSelf) Refresh();
        }

        public void Open()
        {
            GameAnalytics.FeatureOpen("missions");
            Listen();
            DailyMissions.EnsureToday(config);
            Refresh();
            root.SetActive(true);
            StopAllCoroutines();
            StartCoroutine(Pop());
        }

        public void Close() => root.SetActive(false);

        private void Claim(int slot)
        {
            int coins = DailyMissions.Claim(slot);
            if (coins > 0 && rewardPopup != null) rewardPopup.ShowCoinsReceived(coins, "Mission complete: " + DailyMissions.Text(slot));
        }

        private void ClaimBonus()
        {
            int coins = DailyMissions.ClaimBonus();
            if (coins <= 0) return;
            string extra = "";
            if (shardConfig != null && shardConfig.missionBonusShards > 0)
            {
                ShardGain gain = CarShards.Add(shardConfig, shardConfig.missionBonusShards);
                if (gain.car >= 0) extra = "\n" + CarShards.Describe(gain, cars != null ? cars.NameAt(gain.car) : "Rare car");
            }
            if (rewardPopup != null) rewardPopup.ShowCoinsReceived(coins, "All daily missions complete!" + extra);
        }

        private void Refresh()
        {
            int count = DailyMissions.Count;
            for (int i = 0; i < rows.Length; i++)
            {
                bool used = i < count;
                rows[i].gameObject.SetActive(used);
                if (!used) continue;
                int type = (int)DailyMissions.TypeOf(i);
                rows[i].Set(type < typeIcons.Length ? typeIcons[type] : null, DailyMissions.Text(i), DailyMissions.Progress(i),
                            DailyMissions.Target(i), DailyMissions.Reward(i), DailyMissions.IsDone(i), DailyMissions.IsClaimed(i));
            }
            int claimed = DailyMissions.ClaimedCount;
            bonusText.text = claimed + " / " + count;
            bonusReward.text = "+" + DailyMissions.BonusReward.ToString("N0");
            if (bonusShardsText != null)
                bonusShardsText.text = shardConfig != null && CarShards.Target(shardConfig) >= 0
                    ? "+" + shardConfig.missionBonusShards + " rare car shards" : "Complete today's missions";
            bonusProgress.value = count > 0 ? claimed / (float)count : 0f;
            bonusButton.gameObject.SetActive(DailyMissions.CanClaimBonus);
            bonusClaimedMark.SetActive(DailyMissions.BonusClaimed);
            if (bonusProgressPill != null) bonusProgressPill.SetActive(!DailyMissions.CanClaimBonus && !DailyMissions.BonusClaimed);
            if (timerText != null) timerText.text = TimerText;
        }

        private void RefreshBadge()
        {
            bool on = DailyMissions.AnyClaimable;
            if (badge != null && badge.activeSelf != on) badge.SetActive(on);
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
