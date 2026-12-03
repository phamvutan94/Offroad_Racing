namespace Core.Services.Google.Ads
{
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// The short "No ad available" message shown when a rewarded ad the player asked for could not open. A prefab
    /// with its own overlay canvas, set on <see cref="GoogleAdsSettings.NoAdToast"/>: the first <see cref="Show"/>
    /// makes one copy that stays for the whole session, so it needs nothing in any scene. Fill the label that the
    /// game's UI uses (TextMeshPro or the legacy Text); it never takes touches.
    /// </summary>
    public sealed class AdToast : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [Tooltip("The label, when the game's UI uses TextMeshPro.")]
        [SerializeField] private TMP_Text tmpLabel;
        [Tooltip("The label, when the game's UI uses the legacy Text.")]
        [SerializeField] private Text label;
        [SerializeField] private string message = "No ad available";
        [Tooltip("Seconds the message stays fully visible, fade included.")]
        [SerializeField, Min(0.1f)] private float seconds = 1.6f;
        [SerializeField, Min(0.01f)] private float fadeSeconds = 0.3f;

        private static AdToast shown;
        private float until;

        /// <summary>Shows the message of <paramref name="prefab"/>; a null prefab only logs.</summary>
        public static void Show(AdToast prefab)
        {
            if (shown == null)
            {
                if (prefab == null)
                {
                    Debug.LogWarning("[GoogleAds] No ad: no AdToast prefab set on GoogleAdsSettings.");
                    return;
                }

                shown = Instantiate(prefab);
                DontDestroyOnLoad(shown.gameObject);
            }

            shown.Play();
        }

        private void Play()
        {
            if (tmpLabel) tmpLabel.text = message;
            if (label) label.text = message;
            until = Time.unscaledTime + seconds;
            group.alpha = 1f;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            float alpha = Mathf.Clamp01((until - Time.unscaledTime) / fadeSeconds);
            group.alpha = alpha;
            if (alpha <= 0f) gameObject.SetActive(false);
        }

        private void Reset() => group = GetComponent<CanvasGroup>();
    }
}
