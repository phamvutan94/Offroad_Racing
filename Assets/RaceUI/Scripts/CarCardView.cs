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
        [Tooltip("Puzzle icon shown on the ribbon of a rare car (shards instead of a price)")]
        [SerializeField] private GameObject ribbonShard;
        [SerializeField] private GameObject selectedFrame;

        [Header("Looks")]
        [Tooltip("Badge colour per class: C, B, A")]
        [SerializeField] private Color[] classColors = { RaceUITheme.ClassC, RaceUITheme.ClassB, RaceUITheme.ClassA };
        [SerializeField] private Color priceRibbon = RaceUITheme.Accent;
        [SerializeField] private Color ownedRibbon = RaceUITheme.Green;
        [SerializeField] private Color shardRibbon = RaceUITheme.ClassA;

        public Button Button => button;

        public static Color ClassColor(Color[] colors, CarClass cls) =>
            colors != null && colors.Length > 0 ? colors[Mathf.Clamp((int)cls, 0, colors.Length - 1)] : Color.white;

        public void Set(string carName, CarClass cls, Sprite art, int price, bool owned, bool selected) =>
            Set(carName, cls, art, price, owned, selected, 0, 0);

        /// shardsNeeded > 0: rare car, the ribbon shows the shards instead of the price.
        public void Set(string carName, CarClass cls, Sprite art, int price, bool owned, bool selected, int shards, int shardsNeeded)
        {
            bool rare = shardsNeeded > 0 && !owned;
            nameText.text = carName;
            classLetter.text = cls.ToString();
            classBadge.color = ClassColor(classColors, cls);
            thumb.sprite = art;
            thumb.enabled = art != null;
            ribbon.color = owned ? ownedRibbon : rare ? shardRibbon : priceRibbon;
            ribbonText.text = owned ? "OWNED" : rare ? shards + " / " + shardsNeeded : price.ToString("N0");
            if (ribbonCoin != null) ribbonCoin.SetActive(!owned && !rare);
            if (ribbonShard != null) ribbonShard.SetActive(rare);
            if (selectedFrame != null) selectedFrame.SetActive(selected);
        }

        private void Reset() => button = GetComponent<Button>();
    }
}
