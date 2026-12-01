using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Paint bar over the garage (the showroom car stays visible): swatches for the original colours and every
    /// paint; locked paints show the season tier that gives them. Choosing a swatch repaints the shown car at once.
    /// </summary>
    public sealed class PaintPopup : MonoBehaviour
    {
        [SerializeField] private PaintConfig paints;
        [SerializeField] private SeasonConfig season;
        [SerializeField] private GarageCarSelector cars;
        [SerializeField] private GameObject root;
        [SerializeField] private Text carName;
        [SerializeField] private Text hintText;
        [SerializeField] private Button doneButton;
        [Tooltip("Swatch 0 = original colours, then one per paint")]
        [SerializeField] private Button[] swatches;
        [SerializeField] private Image[] swatchColors;
        [SerializeField] private GameObject[] swatchLocks;
        [SerializeField] private GameObject[] swatchSelected;

        private bool listening;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            doneButton.onClick.AddListener(Close);
            for (int i = 0; i < swatches.Length; i++)
            {
                int paint = i - 1;
                swatches[i].onClick.AddListener(() => Pick(paint));
            }
        }

        public void Open()
        {
            Listen();
            Refresh(null);
            root.SetActive(true);
        }

        public void Close() => root.SetActive(false);

        private void Refresh(string hint)
        {
            int car = cars != null ? cars.Index : 0;
            int current = CarPaint.Get(car);
            if (carName != null) carName.text = cars != null ? cars.NameAt(car) : "";
            for (int i = 0; i < swatches.Length; i++)
            {
                int paint = i - 1;
                PaintConfig.Paint p = paints.At(paint);
                bool used = paint < 0 || p != null;
                swatches[i].gameObject.SetActive(used);
                if (!used) continue;
                if (p != null) swatchColors[i].color = p.color;
                swatchLocks[i].SetActive(paint >= 0 && !CarPaint.IsUnlocked(paint));
                swatchSelected[i].SetActive(paint == current);
            }
            if (hintText != null) hintText.text = hint ?? "Unlock more paints in the season pass.";
        }

        private void Pick(int paint)
        {
            if (paint >= 0 && !CarPaint.IsUnlocked(paint))
            {
                int tier = TierOf(paint);
                Refresh(paints.At(paint).name + " unlocks at season tier " + (tier >= 0 ? (tier + 1).ToString() : "?") + ".");
                return;
            }
            int car = cars != null ? cars.Index : 0;
            CarPaint.Set(car, paint);
            if (cars != null) CarPaint.ApplySaved(cars.SpawnedCar, car, paints);
            Refresh(paint < 0 ? "Original colours." : paints.At(paint).name + " applied.");
        }

        private int TierOf(int paint)
        {
            if (season == null) return -1;
            for (int i = 0; i < season.tiers.Length; i++)
                if (season.tiers[i].type == SeasonRewardType.Paint && season.tiers[i].amount == paint) return i;
            return -1;
        }
    }
}
