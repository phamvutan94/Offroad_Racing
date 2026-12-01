using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Shop screen: FEATURED (starter pack, daily free gems, premium pass), GEMS (real money), COINS (gems),
    /// CARS (rare cars for gems) and SEASON PASS (premium pass for gems). All references are set in the Inspector.
    /// </summary>
    public sealed class ShopScreen : MonoBehaviour
    {
        public const int TabFeatured = 0, TabGems = 1, TabCoins = 2, TabCars = 3, TabPass = 4;

        [SerializeField] private ShopConfig config;
        [SerializeField] private SeasonConfig season;
        [SerializeField] private UIScreenManager screens;
        [SerializeField] private UIScreen screen;
        [SerializeField] private UITabGroup tabs;
        [Tooltip("Tab buttons in tab order (each selects its page)")]
        [SerializeField] private Button[] tabButtons;
        [SerializeField] private Button backButton;
        [Tooltip("The gem pill on this screen opens the GEMS tab")]
        [SerializeField] private Button gemPillButton;
        [SerializeField] private GameObject featuredDot;

        [Header("Featured")]
        [SerializeField] private ShopBigCardView starterCard;
        [SerializeField] private ShopItemView dailyCard;
        [Tooltip("Rewarded ad button on the daily card, shown once the free gift is taken")]
        [SerializeField] private RewardedAdButton dailyAd;
        [SerializeField] private ShopItemView passShortcut;

        [Header("Pages")]
        [SerializeField] private ShopItemView[] gemCards;
        [SerializeField] private ShopItemView[] coinCards;
        [SerializeField] private ShopItemView[] carCards;
        [SerializeField] private ShopBigCardView passCard;

        [Header("Popups")]
        [SerializeField] private UIDialog dialog;
        [SerializeField] private UIPopup rewardPopup;
        [SerializeField] private SeasonPassPopup seasonPopup;
        [SerializeField] private GarageCarSelector cars;

        [Header("Looks")]
        [SerializeField] private Sprite gemSprite;
        [SerializeField] private Sprite coinSprite;
        [SerializeField] private Sprite shardSprite;
        [SerializeField] private Sprite crownSprite;
        [SerializeField] private Sprite paintSprite;
        [SerializeField] private Color moneyColor = new Color32(0x1F, 0xD1, 0x5A, 0xFF);
        [SerializeField] private Color gemsColor = new Color32(0x8B, 0x5C, 0xF6, 0xFF);
        [SerializeField] private Color ownedColor = new Color32(0x9A, 0xA4, 0xB4, 0xFF);
        [SerializeField] private Color popularColor = new Color32(0xFF, 0x2D, 0x6F, 0xFF);
        [SerializeField] private Color bestColor = new Color32(0xE8, 0xA8, 0x00, 0xFF);

        private bool listening;
        private float nextTick;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            for (int i = 0; i < tabButtons.Length; i++) { int k = i; tabButtons[i].onClick.AddListener(() => tabs.Select(k)); }
            backButton.onClick.AddListener(screens.Back);
            if (gemPillButton != null) gemPillButton.onClick.AddListener(() => tabs.Select(TabGems));
            starterCard.Button.onClick.AddListener(BuyStarter);
            dailyCard.Button.onClick.AddListener(ClaimDaily);
            if (dailyAd != null) dailyAd.Rewarded += () =>
            {
                Shop.GrantAdGems(config);
                rewardPopup.ShowGemsReceived(config.adGems, "Thanks for watching!");
            };
            passShortcut.Button.onClick.AddListener(() => tabs.Select(TabPass));
            passCard.Button.onClick.AddListener(BuyPass);
            for (int i = 0; i < gemCards.Length; i++) { int k = i; gemCards[i].Button.onClick.AddListener(() => BuyGems(k)); }
            for (int i = 0; i < coinCards.Length; i++) { int k = i; coinCards[i].Button.onClick.AddListener(() => BuyCoins(k)); }
            for (int i = 0; i < carCards.Length; i++) { int k = i; carCards[i].Button.onClick.AddListener(() => BuyCar(k)); }
        }

        private void OnEnable()
        {
            Shop.Changed += Refresh;
            SeasonPass.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            Shop.Changed -= Refresh;
            SeasonPass.Changed -= Refresh;
        }

        private void Start() => RefreshDots();

        private void Update()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            RefreshDots();
            if (screen.gameObject.activeInHierarchy) RefreshDaily();
        }

        // ---- opening (SHOP button, gem pill, "get gems") ----

        public void Open() => Open(TabFeatured);
        public void OpenGems() => Open(TabGems);

        public void Open(int tab)
        {
            screens.Show(screen);
            tabs.Select(tab);
        }

        // ---- view ----

        private void Refresh()
        {
            if (config == null) return;
            Listen();

            starterCard.Set("STARTER PACK", "Everything you need for your first A-class car", "ONE-TIME OFFER", config.starterArt, "x5 VALUE");
            starterCard.SetItem(0, gemSprite, config.starterGems.ToString("N0"));
            starterCard.SetItem(1, coinSprite, config.starterCoins.ToString("N0"));
            starterCard.SetItem(2, shardSprite, config.starterShards > 0 ? "+" + config.starterShards : null);
            starterCard.SetButton(Shop.StarterBought ? ownedColor : moneyColor, null, Shop.StarterBought ? "PURCHASED" : GameStore.Price(config.starterProductId, config.starterPrice), !Shop.StarterBought);

            RefreshDaily();

            bool premium = SeasonPass.IsPremium;
            passShortcut.SetArt(crownSprite);
            passShortcut.SetText("PREMIUM PASS", null, null, "Season " + SeasonPass.DisplayNumber + " · " + PremiumCount + " extra rewards");
            passShortcut.SetTags(null, null, Color.clear);
            passShortcut.SetPrice(premium ? ShopPriceKind.Free : ShopPriceKind.Gems, premium ? "ACTIVE" : config.premiumPassGems.ToString("N0"));

            for (int i = 0; i < gemCards.Length; i++)
            {
                bool used = i < config.gemPacks.Length;
                gemCards[i].gameObject.SetActive(used);
                if (!used) continue;
                var p = config.gemPacks[i];
                gemCards[i].SetArt(p.art);
                gemCards[i].SetText(null, gemSprite, p.gems.ToString("N0"), "GEMS");
                gemCards[i].SetTags(p.bonus, p.ribbon, RibbonColor(p.ribbon));
                gemCards[i].SetPrice(ShopPriceKind.Money, GameStore.Price(p.productId, p.price));
            }

            for (int i = 0; i < coinCards.Length; i++)
            {
                bool used = i < config.coinPacks.Length;
                coinCards[i].gameObject.SetActive(used);
                if (!used) continue;
                var p = config.coinPacks[i];
                coinCards[i].SetArt(p.art);
                coinCards[i].SetText(null, coinSprite, p.coins.ToString("N0"), "COINS");
                coinCards[i].SetTags(p.bonus, p.ribbon, RibbonColor(p.ribbon));
                coinCards[i].SetPrice(ShopPriceKind.Gems, p.gems.ToString("N0"));
            }

            for (int i = 0; i < carCards.Length; i++)
            {
                bool used = i < config.cars.Length;
                carCards[i].gameObject.SetActive(used);
                if (!used) continue;
                var c = config.cars[i];
                bool owned = GameSave.IsCarOwned(c.car);
                string shards = config.shardConfig != null ? CarShards.Get(c.car) + " / " + config.shardConfig.ShardsNeeded(c.car) + " SHARDS" : "";
                carCards[i].SetArt(c.art);
                carCards[i].SetText(cars != null ? cars.NameAt(c.car) : "CAR " + c.car, null, null, owned ? "IN YOUR GARAGE" : "RARE · " + shards);
                carCards[i].SetTags("A", null, Color.clear);
                carCards[i].SetPrice(owned ? ShopPriceKind.Owned : ShopPriceKind.Gems, owned ? "OWNED" : c.gems.ToString("N0"));
            }

            passCard.Set("SEASON " + SeasonPass.DisplayNumber + " PREMIUM PASS", "Ends in " + SeasonPass.Countdown() + " · rewards for tiers you already reached are yours at once",
                         premium ? "ACTIVE" : null, crownSprite, null);
            passCard.SetItem(0, crownSprite, "A premium reward on all " + PremiumCount + " tiers");
            passCard.SetItem(1, gemSprite, PremiumGems.ToString("N0") + " gems back during the season");
            passCard.SetItem(2, paintSprite, PremiumPaints + " exclusive paints");
            passCard.SetButton(premium ? moneyColor : gemsColor, premium ? null : gemSprite, premium ? "OPEN PASS" : config.premiumPassGems.ToString("N0"), true);

            RefreshDots();
        }

        private void RefreshDaily()
        {
            bool ready = Shop.DailyGemsReady;
            int adsLeft = Shop.AdGemsLeft(config);
            bool ad = !ready && adsLeft > 0 && dailyAd != null;
            dailyCard.SetArt(config.gemPacks.Length > 0 ? config.gemPacks[0].art : null);
            string line = ready ? "Free every day" : ad ? "Watch a video: " + adsLeft + " left today" : "Next gift in " + DailyClock.Countdown();
            dailyCard.SetText(ad ? "FREE GEMS" : "DAILY GIFT", gemSprite, (ad ? config.adGems : config.dailyFreeGems).ToString(), line);
            dailyCard.SetTags(null, ready || ad ? "FREE" : null, freeRibbon);
            dailyCard.SetPrice(ready ? ShopPriceKind.Free : ShopPriceKind.Owned, ready ? "CLAIM" : "CLAIMED");
            // after the free gift: the ad button takes the place of CLAIMED
            dailyCard.Button.gameObject.SetActive(!ad);
            if (dailyAd != null) { dailyAd.gameObject.SetActive(ad); dailyAd.Label = "+" + config.adGems; }
        }

        private static readonly Color freeRibbon = new Color32(0x1E, 0xB4, 0xE6, 0xFF);

        private Color RibbonColor(string label) => label == "BEST VALUE" ? bestColor : popularColor;

        private void RefreshDots()
        {
            bool gift = Shop.HasFreeGift;
            if (featuredDot != null && featuredDot.activeSelf != gift) featuredDot.SetActive(gift);
        }

        private int PremiumCount => season != null && season.premiumTiers != null ? season.premiumTiers.Length : 0;

        private int PremiumGems
        {
            get
            {
                int n = 0;
                if (season != null) foreach (var t in season.premiumTiers) if (t.type == SeasonRewardType.Gems) n += t.amount;
                return n;
            }
        }

        private int PremiumPaints
        {
            get
            {
                int n = 0;
                if (season != null) foreach (var t in season.premiumTiers) if (t.type == SeasonRewardType.Paint) n++;
                return n;
            }
        }

        // ---- buying ----

        private void BuyGems(int i)
        {
            var p = config.gemPacks[i];
            StorePurchase.Buy(dialog, p.productId, p.gems.ToString("N0") + " gems", GameStore.Price(p.productId, p.price), ok =>
            {
                if (!ok) return;
                Shop.GrantGems(p.gems, "shop_" + p.productId);
                rewardPopup.ShowGemsReceived(p.gems, p.gems.ToString("N0") + " gems added to your wallet.", p.art);
            });
        }

        private void BuyStarter()
        {
            if (Shop.StarterBought) return;
            StorePurchase.Buy(dialog, config.starterProductId, "Starter pack", GameStore.Price(config.starterProductId, config.starterPrice), ok =>
            {
                if (!ok) return;
                ShardGain shards = Shop.GrantStarter(config);
                string text = config.starterGems.ToString("N0") + " gems and " + config.starterCoins.ToString("N0") + " coins added.";
                if (shards.car >= 0) text += "\n" + CarShards.Describe(shards, cars != null ? cars.NameAt(shards.car) : "Rare car");
                rewardPopup.ShowGemsReceived(config.starterGems, text, config.starterArt);
            });
        }

        private void ClaimDaily()
        {
            if (!Shop.ClaimDailyGems(config)) return;
            RefreshDaily();
            rewardPopup.ShowGemsReceived(config.dailyFreeGems, "Your daily gift. Come back tomorrow for more!");
        }

        private void BuyCoins(int i)
        {
            var p = config.coinPacks[i];
            if (GameSave.Gems < p.gems) { NotEnoughGems(p.gems, p.coins.ToString("N0") + " coins"); return; }
            dialog.Show("BUY " + p.coins.ToString("N0") + " COINS", "Spend " + p.gems.ToString("N0") + " gems for " + p.coins.ToString("N0") + " coins?", "BUY", () =>
            {
                if (Shop.BuyCoins(p)) rewardPopup.ShowCoinsReceived(p.coins, p.coins.ToString("N0") + " coins added to your wallet.");
            });
        }

        private void BuyCar(int i)
        {
            var c = config.cars[i];
            if (GameSave.IsCarOwned(c.car)) return;
            string name = cars != null ? cars.NameAt(c.car) : "this car";
            if (GameSave.Gems < c.gems) { NotEnoughGems(c.gems, name); return; }
            dialog.Show("BUY " + name, "Unlock " + name + " for " + c.gems.ToString("N0") + " gems?", "BUY", () =>
            {
                if (!Shop.BuyCar(c)) return;
                rewardPopup.Show(c.art, RaceUITheme.ClassA, "NEW CAR", name + " is now in your garage!", null, "GREAT", null, null, null);
            });
        }

        private void BuyPass()
        {
            if (SeasonPass.IsPremium) { if (seasonPopup != null) seasonPopup.Open(); return; }
            if (GameSave.Gems < config.premiumPassGems) { NotEnoughGems(config.premiumPassGems, "the premium pass"); return; }
            dialog.Show("PREMIUM PASS", "Unlock the season " + SeasonPass.DisplayNumber + " premium pass for " + config.premiumPassGems.ToString("N0") + " gems?", "UNLOCK", () =>
            {
                if (!SeasonPass.BuyPremium(config.premiumPassGems)) return;
                rewardPopup.Show(crownSprite, RaceUITheme.Gold, "PREMIUM PASS", "Premium rewards are unlocked. Claim them in the season pass!",
                                 null, "OPEN PASS", () => { if (seasonPopup != null) seasonPopup.Open(); }, "LATER", null);
            });
        }

        /// Called from other screens too (season pass page): not enough gems, offer the gem packs.
        public void NotEnoughGems(int price, string what)
        {
            int missing = price - GameSave.Gems;
            rewardPopup.Show(gemSprite, gemsColor, "NOT ENOUGH GEMS", "You need " + missing.ToString("N0") + " more gems for " + what + ".",
                             null, "GET GEMS", () => Open(TabGems), "CLOSE", null);
        }
    }
}
