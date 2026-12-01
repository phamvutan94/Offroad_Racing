using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>One daily mission card: icon, text, reward, progress, and the progress pill / claim button / done mark.</summary>
    public sealed class MissionRowView : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private Text description;
        [SerializeField] private Slider progress;
        [SerializeField] private Text progressText;
        [SerializeField] private Text reward;
        [SerializeField] private Button claimButton;
        [SerializeField] private GameObject claimedMark;
        [Tooltip("Pill with the progress text, shown while the mission is not done")]
        [SerializeField] private GameObject progressPill;
        [Tooltip("Pink frame shown while the reward is ready to claim")]
        [SerializeField] private GameObject readyFrame;
        [SerializeField] private Image background;
        [SerializeField] private Color normalColor = new Color32(0xF2, 0xF5, 0xFA, 0xFF);
        [SerializeField] private Color claimedColor = new Color32(0xD9, 0xDF, 0xE8, 0xFF);
        [Tooltip("Tint of white glyph icons")]
        [SerializeField] private Color iconTint = new Color32(0x1B, 0x24, 0x40, 0xFF);
        [Tooltip("Icons drawn in full colour (not tinted), e.g. the coin")]
        [SerializeField] private Sprite[] fullColorIcons;

        public Button ClaimButton => claimButton;

        public void Set(Sprite iconSprite, string text, int value, int target, int coins, bool done, bool claimed)
        {
            icon.sprite = iconSprite;
            icon.color = System.Array.IndexOf(fullColorIcons ?? new Sprite[0], iconSprite) >= 0 ? Color.white : iconTint;
            description.text = text;
            progress.value = target > 0 ? Mathf.Clamp01(value / (float)target) : 0f;
            progressText.text = value.ToString("N0") + " / " + target.ToString("N0");
            reward.text = "+" + coins.ToString("N0");
            claimButton.gameObject.SetActive(done && !claimed);
            claimedMark.SetActive(claimed);
            if (progressPill != null) progressPill.SetActive(!done && !claimed);
            if (readyFrame != null) readyFrame.SetActive(done && !claimed);
            if (background != null) background.color = claimed ? claimedColor : normalColor;
        }
    }
}
