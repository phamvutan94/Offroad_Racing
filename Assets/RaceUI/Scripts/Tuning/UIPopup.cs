using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Reward-style popup (big icon, title, message, optional coin amount, one or two buttons).
    /// Used for "upgrade complete", "not enough coins" and "coins received".
    /// </summary>
    public sealed class UIPopup : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private RectTransform panel;
        [SerializeField] private Image glow;
        [SerializeField] private Image icon;
        [SerializeField] private Text title;
        [SerializeField] private Text message;
        [SerializeField] private GameObject amountGroup;
        [SerializeField] private Text amount;
        [Tooltip("Currency icon next to the amount (coin by default, gem for gems)")]
        [SerializeField] private Image amountIcon;
        [SerializeField] private Button primaryButton;
        [SerializeField] private Text primaryLabel;
        [SerializeField] private Button secondaryButton;
        [SerializeField] private Text secondaryLabel;

        [Header("Looks")]
        [SerializeField] private Sprite coinSprite;
        [SerializeField] private Sprite gemSprite;
        [SerializeField] private Color gemColor = new Color32(0x8B, 0x5C, 0xF6, 0xFF);
        [SerializeField] private Color successColor = RaceUITheme.Green;
        [SerializeField] private Color warningColor = RaceUITheme.Accent;
        [SerializeField] private Color rewardColor = RaceUITheme.Gold;
        [Tooltip("Colour the title with the accent (off on the light card: the accent only tints the glow)")]
        [SerializeField] private bool tintTitle = true;

        private Action onPrimary, onSecondary;
        private bool listening;
        private Vector2 iconSize;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            primaryButton.onClick.AddListener(() => Close(onPrimary));
            secondaryButton.onClick.AddListener(() => Close(onSecondary));
        }

        public void ShowUpgradeSuccess(Sprite partSprite, string heading, string body) =>
            Show(partSprite, successColor, heading, body, null, "GREAT", null, null, null);

        public void ShowNotEnoughCoins(int missing, Action onGetCoins = null) =>
            Show(coinSprite, warningColor, "NOT ENOUGH COINS", "You need " + missing.ToString("N0") + " more coins.\nWin races to earn more.",
                 null, "OK", null, onGetCoins != null ? "RACE" : null, onGetCoins);

        public void ShowCoinsReceived(int coins, string body) =>
            Show(coinSprite, rewardColor, "COINS RECEIVED", body, "+" + coins.ToString("N0"), "COLLECT", null, null, null);

        public void ShowGemsReceived(int gems, string body, Sprite art = null) =>
            Show(art != null ? art : gemSprite, gemColor, "GEMS RECEIVED", body, "+" + gems.ToString("N0"), "COLLECT", null, null, null, gemSprite);

        /// amountSprite: icon next to the amount (null = coin).
        public void Show(Sprite iconSprite, Color accent, string heading, string body, string amountText,
                         string primaryText, Action primaryAction, string secondaryText, Action secondaryAction, Sprite amountSprite = null)
        {
            Listen();
            if (amountIcon != null) amountIcon.sprite = amountSprite != null ? amountSprite : coinSprite;
            icon.sprite = iconSprite; icon.enabled = iconSprite != null;
            // wide art (car pictures) gets a wider icon box, same height
            if (iconSize == Vector2.zero) iconSize = icon.rectTransform.sizeDelta;
            float aspect = iconSprite != null ? iconSprite.rect.width / iconSprite.rect.height : 1f;
            icon.rectTransform.sizeDelta = new Vector2(iconSize.y * Mathf.Max(1f, aspect), iconSize.y);
            if (glow != null) glow.color = new Color(accent.r, accent.g, accent.b, glow.color.a);
            title.text = heading;
            if (tintTitle) title.color = accent;
            message.text = body;
            amountGroup.SetActive(!string.IsNullOrEmpty(amountText));
            if (amountText != null) amount.text = amountText;
            primaryLabel.text = primaryText; onPrimary = primaryAction;
            ButtonRow.Arrange((RectTransform)primaryButton.transform, (RectTransform)secondaryButton.transform,
                              !string.IsNullOrEmpty(secondaryText), 36f);
            if (secondaryText != null) secondaryLabel.text = secondaryText;
            onSecondary = secondaryAction;
            root.SetActive(true);
            StopAllCoroutines();
            StartCoroutine(Pop());
        }

        private void Close(Action action)
        {
            root.SetActive(false);
            onPrimary = onSecondary = null;
            action?.Invoke();
        }

        private IEnumerator Pop()
        {
            for (float t = 0f; t < 0.22f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.22f;
                float s = 1f + 0.12f * Mathf.Sin(k * Mathf.PI) - 0.25f * (1f - k) * (1f - k);
                panel.localScale = Vector3.one * s;
                yield return null;
            }
            panel.localScale = Vector3.one;
        }
    }
}
