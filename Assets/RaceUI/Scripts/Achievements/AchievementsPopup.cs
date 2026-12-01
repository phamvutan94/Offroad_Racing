using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Achievement list (opened from the profile). Lives on an always-active object in the garage overlay; the Root
    /// child is toggled. One pre-built row per config entry; ready-to-claim rows are listed first. Keeps the red
    /// badges (profile tile, player card) up to date.
    /// </summary>
    public sealed class AchievementsPopup : MonoBehaviour
    {
        [SerializeField] private AchievementConfig config;
        [SerializeField] private GameObject root;
        [SerializeField] private RectTransform panel;
        [SerializeField] private AchievementRowView[] rows;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private Text countText;
        [SerializeField] private Button closeButton;
        [Tooltip("Red dots shown while an achievement is ready to claim")]
        [SerializeField] private GameObject[] badges;
        [SerializeField] private UIPopup rewardPopup;

        private int[] order;
        private bool listening;
        private float nextTick;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i].ClaimButton.onClick.AddListener(() => Claim(row));
            }
            closeButton.onClick.AddListener(Close);
        }

        private void OnEnable() { Achievements.Changed += OnChanged; PlayerStats.Changed += OnChanged; }
        private void OnDisable() { Achievements.Changed -= OnChanged; PlayerStats.Changed -= OnChanged; }

        private void Start() => RefreshBadges();

        private void Update()
        {
            // cars / tracks bought or stars earned elsewhere: check now and then
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            RefreshBadges();
        }

        private void OnChanged()
        {
            RefreshBadges();
            if (root.activeSelf) Refresh(false);
        }

        public void Open()
        {
            GameAnalytics.FeatureOpen("achievements");
            Listen();
            Refresh(true);
            root.SetActive(true);
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
            StopAllCoroutines();
            StartCoroutine(Pop());
        }

        public void Close() => root.SetActive(false);

        private void Claim(int row)
        {
            if (order == null || row >= order.Length) return;
            AchievementDef a = config.achievements[order[row]];
            int coins = Achievements.Claim(config, a);
            if (coins > 0 && rewardPopup != null) rewardPopup.ShowCoinsReceived(coins, "Achievement unlocked: " + a.title);
        }

        /// Fills the rows: ready to claim first, then in progress, then claimed (keeps the config order inside a group).
        private void Refresh(bool reorder)
        {
            var list = config.achievements;
            if (reorder || order == null || order.Length != list.Length)
            {
                order = new int[list.Length];
                int k = 0;
                for (int pass = 0; pass < 3; pass++)
                    for (int i = 0; i < list.Length; i++)
                    {
                        bool claimed = Achievements.IsClaimed(list[i]), ready = !claimed && Achievements.IsDone(config, list[i]);
                        int group = ready ? 0 : claimed ? 2 : 1;
                        if (group == pass) order[k++] = i;
                    }
            }
            for (int r = 0; r < rows.Length; r++)
            {
                bool used = r < order.Length;
                rows[r].gameObject.SetActive(used);
                if (!used) continue;
                AchievementDef a = list[order[r]];
                rows[r].Set(a.icon, a.title, a.Describe(), Achievements.Value(config, a.stat), a.target, a.reward, Achievements.IsClaimed(a));
            }
            if (countText != null) countText.text = Achievements.ClaimedCount(config) + " / " + list.Length + " unlocked. Complete them to claim rewards.";
        }

        private void RefreshBadges()
        {
            bool on = Achievements.ClaimableCount(config) > 0;
            if (badges == null) return;
            foreach (var b in badges) if (b != null && b.activeSelf != on) b.SetActive(on);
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
