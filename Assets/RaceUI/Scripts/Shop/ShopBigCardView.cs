using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>Wide offer card (starter pack, premium pass): title, tagline, a corner chip, up to 3 items, art and a buy button.</summary>
    public sealed class ShopBigCardView : MonoBehaviour
    {
        [SerializeField] private Text title;
        [SerializeField] private Text tagline;
        [SerializeField] private Text chip;
        [SerializeField] private GameObject[] items;
        [SerializeField] private Image[] itemIcons;
        [SerializeField] private Text[] itemLabels;
        [SerializeField] private Image art;
        [SerializeField] private Text note;

        [Header("Buy button")]
        [SerializeField] private Button button;
        [SerializeField] private Image buttonBackground;
        [SerializeField] private Image buttonIcon;
        [SerializeField] private Text buttonLabel;

        public Button Button => button;

        public void Set(string heading, string line, string chipText, Sprite artSprite, string noteText)
        {
            title.text = heading;
            tagline.text = line;
            chip.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(chipText));
            chip.text = chipText ?? "";
            art.sprite = artSprite;
            note.text = noteText ?? "";
        }

        public void SetItem(int i, Sprite icon, string label)
        {
            if (i < 0 || i >= items.Length) return;
            items[i].SetActive(!string.IsNullOrEmpty(label));
            itemIcons[i].sprite = icon;
            itemLabels[i].text = label ?? "";
        }

        public void SetButton(Color color, Sprite icon, string label, bool interactable)
        {
            buttonBackground.color = color;
            buttonIcon.gameObject.SetActive(icon != null);
            buttonIcon.sprite = icon;
            buttonLabel.text = label;
            button.interactable = interactable;
        }
    }
}
