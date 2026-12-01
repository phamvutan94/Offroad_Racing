using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>One weekend event goal card: text, progress, reward (coins + shards) and progress / claim / done.</summary>
    public sealed class EventGoalView : MonoBehaviour
    {
        [SerializeField] private Image background;
        [SerializeField] private Text title;
        [SerializeField] private Slider progress;
        [SerializeField] private Text coinsText;
        [SerializeField] private GameObject shardsGroup;
        [SerializeField] private Text shardsText;
        [SerializeField] private GameObject progressPill;
        [SerializeField] private Text progressText;
        [SerializeField] private Button claimButton;
        [SerializeField] private GameObject doneMark;
        [SerializeField] private GameObject readyFrame;
        [SerializeField] private Color normalColor = new Color32(0xF2, 0xF5, 0xFA, 0xFF);
        [SerializeField] private Color claimedColor = new Color32(0xD9, 0xDF, 0xE8, 0xFF);

        public Button ClaimButton => claimButton;

        public void Set(EventConfig.EventGoal goal, int value, bool claimed)
        {
            bool done = value >= goal.target;
            title.text = goal.Describe();
            progress.value = Mathf.Clamp01(value / (float)goal.target);
            progressText.text = Mathf.Min(value, goal.target) + " / " + goal.target;
            coinsText.text = "+" + goal.coins.ToString("N0");
            shardsGroup.SetActive(goal.shards > 0);
            shardsText.text = "+" + goal.shards;
            progressPill.SetActive(!done && !claimed);
            claimButton.gameObject.SetActive(done && !claimed);
            doneMark.SetActive(claimed);
            readyFrame.SetActive(done && !claimed);
            background.color = claimed ? claimedColor : normalColor;
        }
    }
}
