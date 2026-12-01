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
        [SerializeField] private Color shardColor = RaceUITheme.ClassA;
        [SerializeField] private Color normalColor = new Color32(0xF2, 0xF5, 0xFA, 0xFF);
        [SerializeField] private Color lockedColor = new Color32(0xD9, 0xDF, 0xE8, 0xFF);

        public Button ClaimButton => claimButton;

        public void Set(int tier, SeasonConfig.Tier reward, PaintConfig paints, bool reached, bool claimed)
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
                bool coins = reward.type == SeasonRewardType.Coins;
                icon.sprite = coins ? coinSprite : shardSprite;
                icon.color = coins ? Color.white : shardColor;
                amountText.text = (coins ? "" : "+") + reward.amount.ToString("N0");
                nameText.text = coins ? "COINS" : "RARE SHARDS";
            }
            lockMark.SetActive(!reached);
            claimButton.gameObject.SetActive(reached && !claimed);
            doneMark.SetActive(claimed);
            readyFrame.SetActive(reached && !claimed);
            background.color = reached ? normalColor : lockedColor;
        }
    }
}
