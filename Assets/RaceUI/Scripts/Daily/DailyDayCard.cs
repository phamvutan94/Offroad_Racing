using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>One day of the 7-day login reward (white card): claimed (check), today (pink frame) or upcoming (lock).</summary>
    public sealed class DailyDayCard : MonoBehaviour
    {
        public enum State { Upcoming, Today, Claimed }

        [SerializeField] private Image background;
        [SerializeField] private Text dayLabel;
        [SerializeField] private Image icon;
        [SerializeField] private Text amount;
        [SerializeField] private GameObject claimedMark;
        [SerializeField] private GameObject todayFrame;
        [SerializeField] private GameObject lockIcon;
        [SerializeField] private Image footer;
        [SerializeField] private Text footerText;
        [Tooltip("Wide car art shown instead of the coin on the car day")]
        [SerializeField] private Image carImage;

        [Header("Looks")]
        [SerializeField] private Color cardColor = new Color32(0xF2, 0xF5, 0xFA, 0xFF);
        [SerializeField] private Color claimedCardColor = new Color32(0xD9, 0xDF, 0xE8, 0xFF);
        [SerializeField] private Color upcomingFooter = new Color32(0x1B, 0x24, 0x40, 0xFF);
        [SerializeField] private Color todayFooter = RaceUITheme.Accent;
        [SerializeField] private Color claimedFooter = RaceUITheme.Green;

        /// daysAhead: days until an upcoming card can be claimed (1 = tomorrow).
        public void Set(int day, int coins, State state, int daysAhead) => Set(day, coins, state, daysAhead, null, null);

        /// carArt / carName: the car given on this day (null = coins).
        public void Set(int day, int coins, State state, int daysAhead, Sprite carArt, string carName)
        {
            bool car = carArt != null;
            dayLabel.text = "DAY " + (day + 1);
            amount.text = car ? carName : coins.ToString("N0");
            icon.gameObject.SetActive(!car);
            if (carImage != null)
            {
                carImage.gameObject.SetActive(car);
                carImage.sprite = carArt;
                Color ct = carImage.color; ct.a = state == State.Claimed ? 0.6f : 1f; carImage.color = ct;
            }
            background.color = state == State.Claimed ? claimedCardColor : cardColor;
            claimedMark.SetActive(state == State.Claimed);
            if (todayFrame != null) todayFrame.SetActive(state == State.Today);
            if (lockIcon != null) lockIcon.SetActive(state == State.Upcoming);
            if (footer != null) footer.color = state == State.Today ? todayFooter : state == State.Claimed ? claimedFooter : upcomingFooter;
            if (footerText != null)
                footerText.text = state == State.Claimed ? "CLAIMED" : state == State.Today ? "TODAY"
                                : daysAhead <= 1 ? "TOMORROW" : "IN " + daysAhead + " DAYS";
            Color iconTint = icon.color; iconTint.a = state == State.Claimed ? 0.45f : 1f; icon.color = iconTint;
        }
    }
}
