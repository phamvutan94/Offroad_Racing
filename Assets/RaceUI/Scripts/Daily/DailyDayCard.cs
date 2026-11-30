using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>One day of the 7-day login reward: claimed (check), today (highlighted) or upcoming.</summary>
    public sealed class DailyDayCard : MonoBehaviour
    {
        public enum State { Upcoming, Today, Claimed }

        [SerializeField] private Image background;
        [SerializeField] private Text dayLabel;
        [SerializeField] private Image icon;
        [SerializeField] private Text amount;
        [SerializeField] private GameObject claimedMark;
        [SerializeField] private GameObject todayFrame;

        [Header("Looks")]
        [SerializeField] private Color upcomingColor = RaceUITheme.Mid;
        [SerializeField] private Color todayColor = RaceUITheme.Accent;
        [SerializeField] private Color claimedColor = new Color(0.12f, 0.35f, 0.22f, 1f);

        public void Set(int day, int coins, State state)
        {
            dayLabel.text = "DAY " + (day + 1);
            amount.text = coins.ToString("N0");
            background.color = state == State.Today ? todayColor : state == State.Claimed ? claimedColor : upcomingColor;
            claimedMark.SetActive(state == State.Claimed);
            if (todayFrame != null) todayFrame.SetActive(state == State.Today);
            Color iconTint = icon.color; iconTint.a = state == State.Claimed ? 0.45f : 1f; icon.color = iconTint;
        }
    }
}
