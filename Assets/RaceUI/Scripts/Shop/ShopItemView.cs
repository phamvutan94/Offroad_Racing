using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    public enum ShopPriceKind { Money, Gems, Free, Owned }

    /// <summary>
    /// One shop card (light card like the mission cards): art, optional name, amount with a currency icon, a small
    /// line, an optional bonus tag and corner ribbon, and the price button (green money, violet gems, cyan free,
    /// grey owned / claimed).
    /// </summary>
    public sealed class ShopItemView : MonoBehaviour
    {
        [SerializeField] private Image art;
        [SerializeField] private Text title;
        [SerializeField] private GameObject amountRow;
        [SerializeField] private Image amountIcon;
        [SerializeField] private Text amount;
        [SerializeField] private Text subtitle;
        [SerializeField] private GameObject bonusTag;
        [SerializeField] private Text bonusText;
        [SerializeField] private GameObject ribbon;
        [SerializeField] private Image ribbonImage;
        [SerializeField] private Text ribbonText;

        [Header("Price button")]
        [SerializeField] private Button priceButton;
        [SerializeField] private Image priceBackground;
        [SerializeField] private Image priceIcon;
        [SerializeField] private Text priceText;
        [SerializeField] private Color moneyColor = new Color32(0x1F, 0xD1, 0x5A, 0xFF);
        [SerializeField] private Color gemsColor = new Color32(0x8B, 0x5C, 0xF6, 0xFF);
        [SerializeField] private Color freeColor = new Color32(0x1E, 0xB4, 0xE6, 0xFF);
        [SerializeField] private Color ownedColor = new Color32(0x9A, 0xA4, 0xB4, 0xFF);
        [SerializeField] private Sprite gemSprite;

        public Button Button => priceButton;

        public void SetArt(Sprite sprite) { art.sprite = sprite; art.enabled = sprite != null; }

        /// name: null hides the name line (packs show the amount instead).
        public void SetText(string name, Sprite currencyIcon, string amountValue, string line)
        {
            title.gameObject.SetActive(!string.IsNullOrEmpty(name));
            if (!string.IsNullOrEmpty(name)) title.text = name;
            amountRow.SetActive(!string.IsNullOrEmpty(amountValue));
            amount.text = amountValue ?? "";
            amountIcon.sprite = currencyIcon;
            amountIcon.gameObject.SetActive(currencyIcon != null);
            subtitle.text = line ?? "";
        }

        public void SetTags(string bonus, string ribbonLabel, Color ribbonColor)
        {
            bonusTag.SetActive(!string.IsNullOrEmpty(bonus));
            if (!string.IsNullOrEmpty(bonus)) bonusText.text = bonus;
            ribbon.SetActive(!string.IsNullOrEmpty(ribbonLabel));
            if (!string.IsNullOrEmpty(ribbonLabel)) { ribbonText.text = ribbonLabel; ribbonImage.color = ribbonColor; }
        }

        public void SetPrice(ShopPriceKind kind, string label)
        {
            priceText.text = label;
            priceIcon.gameObject.SetActive(kind == ShopPriceKind.Gems);
            if (kind == ShopPriceKind.Gems) priceIcon.sprite = gemSprite;
            priceBackground.color = kind == ShopPriceKind.Money ? moneyColor : kind == ShopPriceKind.Gems ? gemsColor
                                  : kind == ShopPriceKind.Free ? freeColor : ownedColor;
            priceButton.interactable = kind != ShopPriceKind.Owned;
        }
    }
}
