using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Car store strip: class tabs (C / B / A) and one card per car of the chosen class (cheapest first).
    /// Tapping a card shows that car in the showroom; switching cars with the arrows follows the car's class.
    /// </summary>
    public sealed class CarStoreList : MonoBehaviour
    {
        [SerializeField] private GarageCarSelector cars;
        [SerializeField] private CarCardView[] cards;

        [Header("Class tabs (C, B, A)")]
        [SerializeField] private Button[] classTabs;
        [SerializeField] private Image[] tabBackgrounds;
        [SerializeField] private Text[] tabLabels;
        [SerializeField] private Color tabOn = RaceUITheme.Accent;
        [SerializeField] private Color tabOff = new Color32(0x16, 0x20, 0x33, 0xFF);
        [SerializeField] private Color labelOn = Color.white;
        [SerializeField] private Color labelOff = RaceUITheme.Muted;

        private readonly List<int> shown = new List<int>();
        private bool listening;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            for (int i = 0; i < cards.Length; i++)
            {
                int slot = i;
                cards[i].Button.onClick.AddListener(() => Pick(slot));
            }
            for (int i = 0; i < classTabs.Length; i++)
            {
                CarClass cls = (CarClass)i;
                classTabs[i].onClick.AddListener(() => ShowClass(cls));
            }
        }

        private void OnEnable()
        {
            Listen();
            if (cars == null) return;
            cars.Changed += FollowCar;
            FollowCar();
        }

        private void OnDisable()
        {
            if (cars != null) cars.Changed -= FollowCar;
        }

        private void FollowCar()
        {
            if (cars.Tuning == null) return;
            ShowClass(cars.Tuning.ClassOf(cars.Index));
        }

        public void ShowClass(CarClass cls)
        {
            shown.Clear();
            for (int i = 0; i < cars.CarCount; i++)
                if (cars.Tuning.ClassOf(i) == cls) shown.Add(i);
            shown.Sort((a, b) => cars.PriceAt(a).CompareTo(cars.PriceAt(b)));

            for (int i = 0; i < cards.Length; i++)
            {
                bool used = i < shown.Count;
                cards[i].gameObject.SetActive(used);
                if (!used) continue;
                int car = shown[i];
                cards[i].Set(cars.NameAt(car), cls, cars.TitleAt(car), cars.PriceAt(car), GameSave.IsCarOwned(car), car == cars.Index,
                             CarShards.Get(car), cars.IsRareAt(car) ? cars.ShardsNeededAt(car) : 0);
            }
            for (int i = 0; i < classTabs.Length; i++)
            {
                bool on = i == (int)cls;
                if (i < tabBackgrounds.Length) tabBackgrounds[i].color = on ? tabOn : tabOff;
                if (i < tabLabels.Length) tabLabels[i].color = on ? labelOn : labelOff;
            }
        }

        private void Pick(int slot)
        {
            if (slot < shown.Count) cars.ShowCarAt(shown[slot]);
        }
    }
}
