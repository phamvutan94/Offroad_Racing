using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>One achievement card: icon, title, description, progress pill / claim button (with reward) / done mark.</summary>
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
        [Tooltip("Pill with the progress text, shown while the achievement is not done")]
        [SerializeField] private GameObject progressPill;
        [Tooltip("Pink frame shown while the reward is ready to claim")]
        [SerializeField] private GameObject readyFrame;
        [SerializeField] private Color normalColor = new Color32(0xF2, 0xF5, 0xFA, 0xFF);
        [SerializeField] private Color claimedColor = new Color32(0xD9, 0xDF, 0xE8, 0xFF);

        public Button ClaimButton => claimButton;

        public void Set(Sprite iconSprite, string heading, string text, int value, int target, int coins, bool claimed)
        {
            bool done = value >= target;
            icon.sprite = iconSprite;
            title.text = heading;
            description.text = text;
            if (progress != null) progress.value = target > 0 ? Mathf.Clamp01(value / (float)target) : 0f;
            progressText.text = Mathf.Min(value, target).ToString("N0") + " / " + target.ToString("N0");
            reward.text = coins.ToString("N0");
            claimButton.gameObject.SetActive(done && !claimed);
            claimedMark.SetActive(claimed);
            if (progressPill != null) progressPill.SetActive(!done && !claimed);
            if (readyFrame != null) readyFrame.SetActive(done && !claimed);
            background.color = claimed ? claimedColor : normalColor;
            Color c = icon.color; c.a = claimed ? 0.5f : 1f; icon.color = c;
        }
    }
}
