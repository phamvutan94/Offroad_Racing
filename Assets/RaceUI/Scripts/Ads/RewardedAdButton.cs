using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// A "watch an ad" button. Plays a rewarded ad for its placement and raises <see cref="Rewarded"/> only when the
    /// ad was watched to the reward. No ad ready: the button shakes, "No ad available" shows and nothing is given.
    /// </summary>
    public sealed class RewardedAdButton : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Text label;
        [Tooltip("Placement name in the analytics events (race_x2, chest_skip, daily_x2, shop_free_gems)")]
        [SerializeField] private string placement = "race_x2";

        public event Action Rewarded;

        private bool listening, waiting;

        public string Label { set { if (label != null) label.text = value; } }

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            button.onClick.AddListener(Watch);
        }

        private void OnEnable() => waiting = false;

        private void Watch()
        {
            Listen();
            if (waiting) return;
            bool ready = GameAds.RewardedReady;
            GameAnalytics.AdRewardClick(placement, ready);
            if (!ready) { StartCoroutine(Shake()); GameAds.ShowNoAd(placement); return; }
            waiting = true;
            GameAds.ShowRewarded(placement, watched =>
            {
                waiting = false;
                GameAnalytics.AdRewardResult(placement, watched);
                if (watched) Rewarded?.Invoke();
            });
        }

        private IEnumerator Shake()
        {
            var rt = (RectTransform)transform;
            Vector2 home = rt.anchoredPosition;
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                rt.anchoredPosition = home + new Vector2(Mathf.Sin(t * 70f) * 10f * (1f - t / 0.35f), 0f);
                yield return null;
            }
            rt.anchoredPosition = home;
        }
    }
}
