using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    public enum Currency { Coins, Gems }

    /// <summary>Shows the player's coins (PlayerPrefs "TotalScores") or gems and updates when they change.</summary>
    public sealed class CoinPill : MonoBehaviour
    {
        [SerializeField] private Text amountText;
        [SerializeField] private Currency currency = Currency.Coins;
        [SerializeField] private bool bindToSave = true;
        [SerializeField] private int previewAmount = 385;

        private int Saved => currency == Currency.Gems ? GameSave.Gems : GameSave.Coins;

        private void OnEnable()
        {
            if (!bindToSave) { SetAmount(previewAmount); return; }
            if (currency == Currency.Gems) GameSave.GemsChanged += SetAmount;
            else GameSave.CoinsChanged += SetAmount;
            SetAmount(Saved);
        }

        // MainUtility.Awake may write the first-run coins after our OnEnable; re-read once everything is awake.
        private void Start()
        {
            if (bindToSave) SetAmount(Saved);
        }

        private void OnDisable()
        {
            if (!bindToSave) return;
            if (currency == Currency.Gems) GameSave.GemsChanged -= SetAmount;
            else GameSave.CoinsChanged -= SetAmount;
        }

        public void SetAmount(int value)
        {
            if (amountText != null) amountText.text = value.ToString("N0");
        }
    }
}
