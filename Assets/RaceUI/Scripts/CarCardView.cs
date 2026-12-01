using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Car thumbnail card: light card with the car art, dark header (class badge + name), ribbon (price or OWNED)
    /// and a pink frame while selected.
    /// </summary>
    public sealed class CarCardView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image thumb;
        [SerializeField] private Text nameText;
        [SerializeField] private Image classBadge;
        [SerializeField] private Text classLetter;
        [SerializeField] private Image ribbon;
        [SerializeField] private Text ribbonText;
        [SerializeField] private GameObject ribbonCoin;
        [SerializeField] private GameObject selectedFrame;

        [Header("Looks")]
        [Tooltip("Badge colour per class: C, B, A")]
        [SerializeField] private Color[] classColors = { RaceUITheme.ClassC, RaceUITheme.ClassB, RaceUITheme.ClassA };
        [SerializeField] private Color priceRibbon = RaceUITheme.Accent;
        [SerializeField] private Color ownedRibbon = RaceUITheme.Green;

        public Button Button => button;

        public static Color ClassColor(Color[] colors, CarClass cls) =>
            colors != null && colors.Length > 0 ? colors[Mathf.Clamp((int)cls, 0, colors.Length - 1)] : Color.white;

        public void Set(string carName, CarClass cls, Sprite art, int price, bool owned, bool selected)
        {
            nameText.text = carName;
            classLetter.text = cls.ToString();
            classBadge.color = ClassColor(classColors, cls);
            thumb.sprite = art;
            thumb.enabled = art != null;
            ribbon.color = owned ? ownedRibbon : priceRibbon;
            ribbonText.text = owned ? "OWNED" : price.ToString("N0");
            if (ribbonCoin != null) ribbonCoin.SetActive(!owned);
            if (selectedFrame != null) selectedFrame.SetActive(selected);
        }

        private void Reset() => button = GetComponent<Button>();
    }
}
