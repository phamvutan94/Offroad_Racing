using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Season pass page: season number and countdown, level and XP bar, the 30 tier cards (claim each or all) and a
    /// PAINT button. Keeps the garage SEASON button (tier, red dot) up to date. Lives on an always-active object in
    /// the garage overlay; the Root child is toggled.
    /// </summary>
    public sealed class SeasonPassPopup : MonoBehaviour
    {
        [SerializeField] private SeasonConfig config;
        [SerializeField] private GameObject root;
        [SerializeField] private RectTransform panel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text tipText;
        [SerializeField] private Text levelText;
        [SerializeField] private Text xpText;
        [SerializeField] private Slider xpBar;
        [SerializeField] private SeasonTierView[] tiers;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private Button claimAllButton;
        [SerializeField] private Button paintButton;
        [SerializeField] private PaintPopup paintPopup;
        [SerializeField] private UIPopup rewardPopup;
        [SerializeField] private GarageCarSelector cars;

        [Header("Premium pass")]
        [Tooltip("Premium reward card under each free tier card (same index)")]
        [SerializeField] private SeasonTierView[] premiumTiers;
        [SerializeField] private Button unlockButton;
        [SerializeField] private ShopConfig shop;
        [SerializeField] private ShopScreen shopScreen;
        [SerializeField] private UIDialog dialog;
        [SerializeField] private Sprite crownSprite;

        [Header("Garage button")]
        [SerializeField] private Text buttonLabel;
        [SerializeField] private GameObject badge;

        private bool listening;
        private float nextTick;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            closeButton.onClick.AddListener(Close);
            claimAllButton.onClick.AddListener(ClaimAll);
            if (paintButton != null && paintPopup != null) paintButton.onClick.AddListener(() => { Close(); paintPopup.Open(); });
            for (int i = 0; i < tiers.Length; i++)
            {
                int t = i;
                tiers[i].ClaimButton.onClick.AddListener(() => Claim(t));
            }
            for (int i = 0; i < premiumTiers.Length; i++)
            {
                int t = i;
                premiumTiers[i].ClaimButton.onClick.AddListener(() => ClaimPremium(t));
            }
            if (unlockButton != null) unlockButton.onClick.AddListener(Unlock);
        }

        private void OnEnable() => SeasonPass.Changed += OnChanged;
        private void OnDisable() => SeasonPass.Changed -= OnChanged;

        private void Start() => RefreshButton();

        private void Update()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            RefreshButton();
            if (root.activeSelf) RefreshTip();
        }

        private void OnChanged()
        {
            RefreshButton();
            if (root.activeSelf) Refresh();
        }

        public void Open()
        {
            GameAnalytics.FeatureOpen("season_pass");
            Listen();
            Refresh();
            root.SetActive(true);
            StopAllCoroutines();
            StartCoroutine(Pop());
            StartCoroutine(ScrollToCurrent());
        }

        public void Close() => root.SetActive(false);

        private void Refresh()
        {
            int reached = SeasonPass.TierReached(config), xp = SeasonPass.Xp;
            bool maxed = reached >= config.tiers.Length;
            levelText.text = reached.ToString();
            int into = xp - reached * config.xpPerTier;
            xpText.text = maxed ? "SEASON COMPLETE!" : into.ToString("N0") + " / " + config.xpPerTier.ToString("N0") + " XP TO TIER " + (reached + 1);
            xpBar.value = maxed ? 1f : into / (float)config.xpPerTier;
            for (int i = 0; i < tiers.Length; i++)
            {
                bool used = i < config.tiers.Length;
                tiers[i].gameObject.SetActive(used);
                if (used) tiers[i].Set(i, config.tiers[i], config.paints, i < reached, SeasonPass.IsClaimed(i));
            }
            bool premium = SeasonPass.IsPremium;
            for (int i = 0; i < premiumTiers.Length; i++)
            {
                bool used = i < config.premiumTiers.Length;
                premiumTiers[i].gameObject.SetActive(used);
                if (used) premiumTiers[i].Set(i, config.premiumTiers[i], config.paints, i < reached, SeasonPass.IsPremiumClaimed(i), premium);
            }
            if (unlockButton != null) unlockButton.gameObject.SetActive(!premium);
            claimAllButton.interactable = SeasonPass.ClaimableCount(config) > 0;
            RefreshTip();
        }

        private void RefreshTip()
        {
            tipText.text = "Season " + SeasonPass.DisplayNumber + " ends in " + SeasonPass.Countdown() + ". Race and finish missions to earn XP.";
        }

        private void RefreshButton()
        {
            int claimable = SeasonPass.ClaimableCount(config);
            if (badge != null && badge.activeSelf != claimable > 0) badge.SetActive(claimable > 0);
            if (buttonLabel != null) buttonLabel.text = "SEASON  T" + SeasonPass.TierReached(config);
        }

        private void Claim(int tier)
        {
            if (!SeasonPass.Claim(config, tier, out ShardGain shards)) return;
            ShowReward(config.tiers[tier], shards);
        }

        private void ClaimAll()
        {
            int coins = 0, count = 0, paintsGot = 0, gems = 0;
            int shardTotal = 0;
            for (int i = 0; i < config.tiers.Length; i++)
            {
                for (int row = 0; row < 2; row++)
                {
                    bool prem = row == 1;
                    if (prem ? !SeasonPass.CanClaimPremium(config, i) : !SeasonPass.CanClaim(config, i)) continue;
                    var t = prem ? config.premiumTiers[i] : config.tiers[i];
                    ShardGain s;
                    if (!(prem ? SeasonPass.ClaimPremium(config, i, out s) : SeasonPass.Claim(config, i, out s))) continue;
                    count++;
                    if (t.type == SeasonRewardType.Coins) coins += t.amount;
                    if (t.type == SeasonRewardType.Gems) gems += t.amount;
                    if (t.type == SeasonRewardType.Paint) paintsGot++;
                    if (s.car >= 0) shardTotal += s.added;
                }
            }
            if (count == 0 || rewardPopup == null) return;
            string text = count + " season rewards claimed!";
            if (gems > 0) text += "\n+" + gems.ToString("N0") + " gems";
            if (shardTotal > 0) text += "\n+" + shardTotal + " rare car shards";
            if (paintsGot > 0) text += "\n" + paintsGot + " new paint" + (paintsGot > 1 ? "s" : "") + " unlocked";
            if (coins > 0) rewardPopup.ShowCoinsReceived(coins, text);
            else rewardPopup.Show(null, RaceUITheme.Accent, "REWARDS CLAIMED", text, null, "GREAT", null, null, null);
        }

        private void ClaimPremium(int tier)
        {
            if (!SeasonPass.ClaimPremium(config, tier, out ShardGain shards)) return;
            ShowReward(config.premiumTiers[tier], shards);
        }

        /// UNLOCK PREMIUM: buy the premium pass with gems (or go to the gem packs when short).
        private void Unlock()
        {
            if (SeasonPass.IsPremium || shop == null) return;
            int price = shop.premiumPassGems;
            if (GameSave.Gems < price)
            {
                if (shopScreen != null) { Close(); shopScreen.NotEnoughGems(price, "the premium pass"); }
                return;
            }
            dialog.Show("PREMIUM PASS", "Unlock the season " + SeasonPass.DisplayNumber + " premium pass for " + price.ToString("N0") + " gems?", "UNLOCK", () =>
            {
                if (SeasonPass.BuyPremium(price) && rewardPopup != null)
                    rewardPopup.Show(crownSprite, RaceUITheme.Gold, "PREMIUM PASS", "Premium rewards are unlocked. Claim the ones you already reached!", null, "GREAT", null, null, null);
            });
        }

        private void ShowReward(SeasonConfig.Tier t, ShardGain shards)
        {
            if (rewardPopup == null) return;
            if (t.type == SeasonRewardType.Gems) { rewardPopup.ShowGemsReceived(t.amount, "Premium pass reward!"); return; }
            if (t.type == SeasonRewardType.Coins) { rewardPopup.ShowCoinsReceived(t.amount, "Season pass reward!"); return; }
            if (t.type == SeasonRewardType.Paint)
            {
                PaintConfig.Paint p = config.paints != null ? config.paints.At(t.amount) : null;
                rewardPopup.Show(null, p != null ? p.color : RaceUITheme.Accent, "NEW PAINT", (p != null ? p.name : "A new paint") + " unlocked. Paint your cars in the garage!",
                                 null, "PAINT NOW", () => { if (paintPopup != null) { Close(); paintPopup.Open(); } }, "LATER", null);
                return;
            }
            string text = shards.car >= 0 ? CarShards.Describe(shards, cars != null ? cars.NameAt(shards.car) : "Rare car") : "All rare cars are already yours!";
            rewardPopup.Show(null, RaceUITheme.ClassA, "RARE CAR SHARDS", text, null, "GREAT", null, null, null);
        }

        /// Scrolls the tier strip so the next tier to reach (or the first to claim) is in view.
        private IEnumerator ScrollToCurrent()
        {
            yield return null;
            if (scroll == null || tiers.Length == 0) yield break;
            int focus = SeasonPass.TierReached(config);
            for (int i = 0; i < config.tiers.Length; i++) if (SeasonPass.CanClaim(config, i)) { focus = i; break; }
            float k = config.tiers.Length > 1 ? Mathf.Clamp01((focus - 1) / (float)(config.tiers.Length - 1)) : 0f;
            scroll.horizontalNormalizedPosition = k;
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
