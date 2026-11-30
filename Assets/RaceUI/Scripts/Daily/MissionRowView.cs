using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>One daily mission: icon, text, progress bar, reward and the claim button / done mark.</summary>
    public sealed class MissionRowView : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private Text description;
        [SerializeField] private Slider progress;
        [SerializeField] private Text progressText;
        [SerializeField] private Text reward;
        [SerializeField] private Button claimButton;
        [SerializeField] private GameObject claimedMark;
        [SerializeField] private Image background;
        [SerializeField] private Color normalColor = RaceUITheme.Mid;
        [SerializeField] private Color readyColor = new Color(0.12f, 0.35f, 0.22f, 1f);

        public Button ClaimButton => claimButton;

        public void Set(Sprite iconSprite, string text, int value, int target, int coins, bool done, bool claimed)
        {
            icon.sprite = iconSprite;
            description.text = text;
            progress.value = target > 0 ? Mathf.Clamp01(value / (float)target) : 0f;
            progressText.text = value.ToString("N0") + " / " + target.ToString("N0");
            reward.text = coins.ToString("N0");
            claimButton.gameObject.SetActive(done && !claimed);
            claimedMark.SetActive(claimed);
            if (background != null) background.color = done && !claimed ? readyColor : normalColor;
        }
    }
}
