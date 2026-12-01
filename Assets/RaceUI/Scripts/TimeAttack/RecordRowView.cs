using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>One track in the time attack records: thumbnail, name, best time, car and runs, and a GO button.</summary>
    public sealed class RecordRowView : MonoBehaviour
    {
        [SerializeField] private Image background;
        [SerializeField] private Image thumbnail;
        [SerializeField] private Text title;
        [SerializeField] private Text subtitle;
        [SerializeField] private Text timeText;
        [SerializeField] private Text detailText;
        [SerializeField] private Button goButton;
        [SerializeField] private GameObject lockIcon;
        [SerializeField] private GameObject recordFrame;
        [SerializeField] private Color normalColor = new Color32(0xF2, 0xF5, 0xFA, 0xFF);
        [SerializeField] private Color lockedColor = new Color32(0xD9, 0xDF, 0xE8, 0xFF);
        [SerializeField] private Color timeColor = new Color32(0x1B, 0x24, 0x40, 0xFF);
        [SerializeField] private Color noTimeColor = new Color32(0x8C, 0x96, 0xA8, 0xFF);

        public Button GoButton => goButton;

        public void Set(Sprite thumb, string name, string sub, bool unlocked, float best, string carName, int runs, bool fastest)
        {
            thumbnail.sprite = thumb;
            thumbnail.color = unlocked ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            title.text = name;
            subtitle.text = sub;
            bool has = best > 0f;
            timeText.text = has ? RaceHUD.FormatTime(best) : "--:--:---";
            timeText.color = has ? timeColor : noTimeColor;
            detailText.text = !unlocked ? "LOCKED" : has ? carName : "NO RECORD YET";
            goButton.gameObject.SetActive(unlocked);
            lockIcon.SetActive(!unlocked);
            recordFrame.SetActive(fastest);
            background.color = unlocked ? normalColor : lockedColor;
        }
    }
}
