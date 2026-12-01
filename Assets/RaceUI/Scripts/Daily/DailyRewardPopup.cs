using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// 7-day login reward popup. Lives on an always-active object in the garage overlay; the Root child is toggled.
    /// Opens by itself on entering the garage when today's reward is waiting (after the "coins received" popup).
    /// </summary>
    public sealed class DailyRewardPopup : MonoBehaviour
    {
        [SerializeField] private DailyRewardConfig config;
        [SerializeField] private GameObject root;
        [SerializeField] private RectTransform panel;
        [SerializeField] private DailyDayCard[] days;
        [SerializeField] private Button claimButton;
        [SerializeField] private Text claimLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text timerText;
        [Tooltip("Rewarded ad: claim today's coins twice (coin days only)")]
        [SerializeField] private RewardedAdButton claimDouble;
        [Tooltip("Red dot on the garage tile, shown while today's reward is waiting")]
        [SerializeField] private GameObject badge;

        [Header("Auto open")]
        [SerializeField] private bool openWhenClaimable = true;
        [Tooltip("Wait until this popup (coins received) is closed before opening")]
        [SerializeField] private GameObject waitWhileActive;
        [SerializeField] private UIPopup rewardPopup;
        [Tooltip("Car names / art for the car day, and to show the new car")]
        [SerializeField] private GarageCarSelector cars;

        private bool listening;
        private float nextTick;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            claimButton.onClick.AddListener(Claim);
            if (claimDouble != null) claimDouble.Rewarded += ClaimDouble;
            closeButton.onClick.AddListener(Close);
        }

        private IEnumerator Start()
        {
            RefreshBadge();
            // not over the tutorial's garage tour; it opens on the next garage visit
            if (!openWhenClaimable || !DailyRewards.CanClaim || Tutorial.GarageTourPending) yield break;
            yield return null; // let the garage show its own popups first
            while (waitWhileActive != null && waitWhileActive.activeInHierarchy) yield return null;
            if (DailyRewards.CanClaim) Open();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            RefreshBadge();
            if (root.activeSelf) RefreshTimer();
        }

        public void Open()
        {
            GameAnalytics.FeatureOpen("daily_rewards");
            Listen();
            Refresh();
            root.SetActive(true);
            StopAllCoroutines();
            StartCoroutine(Pop());
        }

        public void Close() => root.SetActive(false);

        private void Claim() => Claim(false);

        private void ClaimDouble() => Claim(true);

        private void Claim(bool doubled)
        {
            int coins = DailyRewards.Claim(config, out int car);
            if (doubled && coins > 0)
            {
                GameSave.Coins += coins;
                GameAnalytics.EarnCoins(coins, "ad_daily_x2");
                coins *= 2;
            }
            Refresh();
            RefreshBadge();
            if (car >= 0)
            {
                Close();
                if (cars != null) cars.RefreshView();
                if (rewardPopup != null)
                    rewardPopup.Show(cars != null ? cars.TitleAt(car) : null, RaceUITheme.Accent, "NEW CAR UNLOCKED",
                                     (cars != null ? cars.NameAt(car) : "A new car") + " is yours! Thanks for playing 7 days in a row.",
                                     null, "SEE CAR", () => { if (cars != null) cars.ShowCarAt(car); }, null, null);
                return;
            }
            if (coins <= 0) return;
            Close();
            if (rewardPopup != null)
                rewardPopup.ShowCoinsReceived(coins, "Day " + (DailyRewards.CurrentDay(config.Days) + 1) + " reward. Come back tomorrow!");
        }

        private void Refresh()
        {
            int total = config.Days;
            int today = DailyRewards.CurrentDay(total);
            int claimed = DailyRewards.ClaimedThisWeek(total);
            bool canClaim = DailyRewards.CanClaim;
            for (int i = 0; i < days.Length && i < total; i++)
            {
                DailyDayCard.State state = i < claimed ? DailyDayCard.State.Claimed
                    : (i == today && canClaim) ? DailyDayCard.State.Today : DailyDayCard.State.Upcoming;
                bool carDay = cars != null && i == config.carDay && config.carIndex >= 0
                              && (config.GivesCar(i) || state == DailyDayCard.State.Claimed);
                days[i].Set(i, config.CoinsFor(i), state, i - today,
                            carDay ? cars.TitleAt(config.carIndex) : null, carDay ? cars.NameAt(config.carIndex) : null);
            }
            claimButton.interactable = canClaim;
            claimLabel.text = canClaim ? "CLAIM" : "CLAIMED";
            // x2 next to CLAIM on coin days
            bool offer = claimDouble != null && canClaim && !config.GivesCar(today);
            if (claimDouble != null) claimDouble.Label = "CLAIM x2";
            ButtonRow.Arrange((RectTransform)claimButton.transform, claimDouble != null ? (RectTransform)claimDouble.transform : null, offer, 30f, 36f);
            RefreshTimer();
        }

        private void RefreshTimer()
        {
            if (timerText != null)
                timerText.text = DailyRewards.CanClaim
                    ? (cars != null && config.GivesCar(config.carDay) ? "Log in 7 days in a row to win " + cars.NameAt(config.carIndex) + "!"
                                                                       : "Log in every day. Missing a day restarts at day 1.")
                                                        : "Come back tomorrow! Next reward in " + DailyClock.Countdown();
            // the day can change while the popup is open
            if (claimButton.interactable != DailyRewards.CanClaim) Refresh();
        }

        private void RefreshBadge()
        {
            if (badge != null && badge.activeSelf != DailyRewards.CanClaim) badge.SetActive(DailyRewards.CanClaim);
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
