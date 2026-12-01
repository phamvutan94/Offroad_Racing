using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// On the race HUD: keeps room at the bottom for the native banner (GameAds) so it never covers the driving
    /// controls. The HUD's SafeArea gets the banner height as a bottom reserve, which pushes every control anchored
    /// to the bottom up; with no banner the HUD is back to normal. Same idea as Ant Colony's HUD/Banner space.
    /// </summary>
    public sealed class AdBannerSpace : MonoBehaviour
    {
        [SerializeField] private SafeArea safeArea;
        [Tooltip("Extra screen pixels between the banner and the controls")]
        [SerializeField] private float gapPixels = 8f;

        private void Update()
        {
            float banner = GameAds.BannerPixels;
            safeArea.BottomReservePixels = banner > 0f ? banner + gapPixels : 0f;
        }

        private void OnDisable()
        {
            if (safeArea != null) safeArea.BottomReservePixels = 0f;
        }
    }
}
