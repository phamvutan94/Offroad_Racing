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
        [Tooltip("Red dot on the garage tile, shown while today's reward is waiting")]
        [SerializeField] private GameObject badge;

        [Header("Auto open")]
        [SerializeField] private bool openWhenClaimable = true;
        [Tooltip("Wait until this popup (coins received) is closed before opening")]
        [SerializeField] private GameObject waitWhileActive;
        [SerializeField] private UIPopup rewardPopup;

        private bool listening;
        private float nextTick;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            claimButton.onClick.AddListener(Claim);
            closeButton.onClick.AddListener(Close);
        }

        private IEnumerator Start()
        {
            RefreshBadge();
            if (!openWhenClaimable || !DailyRewards.CanClaim) yield break;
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
            Listen();
            Refresh();
            root.SetActive(true);
            StopAllCoroutines();
            StartCoroutine(Pop());
        }

        public void Close() => root.SetActive(false);

        private void Claim()
        {
            int coins = DailyRewards.Claim(config);
            Refresh();
            RefreshBadge();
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
                days[i].Set(i, config.CoinsFor(i), state, i - today);
            }
            claimButton.interactable = canClaim;
            claimLabel.text = canClaim ? "CLAIM" : "CLAIMED";
            RefreshTimer();
        }

        private void RefreshTimer()
        {
            if (timerText != null)
                timerText.text = DailyRewards.CanClaim ? "Log in every day. Missing a day restarts at day 1."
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
