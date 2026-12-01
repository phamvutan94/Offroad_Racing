using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>One achievement in the list: icon, title, description, progress, reward, claim button / done mark.</summary>
    public sealed class AchievementRowView : MonoBehaviour
    {
        [SerializeField] private Image background;
        [SerializeField] private Image icon;
        [SerializeField] private Text title;
        [SerializeField] private Text description;
        [SerializeField] private Slider progress;
        [SerializeField] private Text progressText;
        [SerializeField] private Text reward;
        [SerializeField] private Button claimButton;
        [SerializeField] private GameObject claimedMark;
        [SerializeField] private Color normalColor = new Color32(0x0E, 0x17, 0x26, 0xFF);
        [SerializeField] private Color readyColor = new Color(0.12f, 0.35f, 0.22f, 1f);
        [SerializeField] private Color claimedColor = new Color32(0x16, 0x22, 0x36, 0xFF);

        public Button ClaimButton => claimButton;

        public void Set(Sprite iconSprite, string heading, string text, int value, int target, int coins, bool claimed)
        {
            bool done = value >= target;
            icon.sprite = iconSprite;
            title.text = heading;
            description.text = text;
            progress.value = target > 0 ? Mathf.Clamp01(value / (float)target) : 0f;
            progressText.text = Mathf.Min(value, target).ToString("N0") + " / " + target.ToString("N0");
            reward.text = coins.ToString("N0");
            claimButton.gameObject.SetActive(done && !claimed);
            claimedMark.SetActive(claimed);
            background.color = claimed ? claimedColor : done ? readyColor : normalColor;
            Color c = icon.color; c.a = claimed ? 0.5f : 1f; icon.color = c;
        }
    }
}
