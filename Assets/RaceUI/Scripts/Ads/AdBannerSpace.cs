using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// On the race HUD: shows the "Banner ad" object (a placeholder area at the bottom) only while the native banner
    /// (GameAds) is on screen, and hides it when there is none. It does not move the rest of the UI.
    /// </summary>
    public sealed class AdBannerSpace : MonoBehaviour
    {
        [SerializeField] private GameObject bannerAd;

        private void Update()
        {
            bool shown = GameAds.BannerPixels > 0f;
            if (bannerAd.activeSelf != shown) bannerAd.SetActive(shown);
        }

        private void OnDisable()
        {
            if (bannerAd != null) bannerAd.SetActive(false);
        }
    }
}
