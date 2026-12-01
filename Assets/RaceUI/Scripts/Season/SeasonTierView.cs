using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>One season pass tier card: tier number, reward (coins / shards / paint swatch), locked / claim / done.</summary>
    public sealed class SeasonTierView : MonoBehaviour
    {
        [SerializeField] private Image background;
        [SerializeField] private Text tierText;
        [SerializeField] private Image icon;
        [SerializeField] private Image swatch;
        [SerializeField] private Text amountText;
        [SerializeField] private Text nameText;
        [SerializeField] private GameObject lockMark;
        [SerializeField] private Button claimButton;
        [SerializeField] private GameObject doneMark;
        [SerializeField] private GameObject readyFrame;
        [SerializeField] private Sprite coinSprite;
        [SerializeField] private Sprite shardSprite;
        [SerializeField] private Sprite gemSprite;
        [SerializeField] private Color shardColor = RaceUITheme.ClassA;
        [SerializeField] private Color normalColor = new Color32(0xF2, 0xF5, 0xFA, 0xFF);
        [SerializeField] private Color lockedColor = new Color32(0xD9, 0xDF, 0xE8, 0xFF);

        public Button ClaimButton => claimButton;

        /// unlocked: false on premium cards while the premium pass is not bought (shown locked even when reached).
        public void Set(int tier, SeasonConfig.Tier reward, PaintConfig paints, bool reached, bool claimed, bool unlocked = true)
        {
            tierText.text = "TIER " + (tier + 1);
            bool paint = reward.type == SeasonRewardType.Paint;
            icon.gameObject.SetActive(!paint);
            swatch.gameObject.SetActive(paint);
            if (paint)
            {
                PaintConfig.Paint p = paints != null ? paints.At(reward.amount) : null;
                swatch.color = p != null ? p.color : Color.white;
                amountText.text = "PAINT";
                nameText.text = p != null ? p.name : "";
            }
            else
            {
                bool coins = reward.type == SeasonRewardType.Coins, gems = reward.type == SeasonRewardType.Gems;
                icon.sprite = coins ? coinSprite : gems ? gemSprite : shardSprite;
                icon.color = coins || gems ? Color.white : shardColor;
                amountText.text = (coins || gems ? "" : "+") + reward.amount.ToString("N0");
                nameText.text = coins ? "COINS" : gems ? "GEMS" : "RARE SHARDS";
            }
            bool open = reached && unlocked;
            lockMark.SetActive(!open && !claimed);
            claimButton.gameObject.SetActive(open && !claimed);
            doneMark.SetActive(claimed);
            readyFrame.SetActive(open && !claimed);
            background.color = open ? normalColor : lockedColor;
        }
    }
}
