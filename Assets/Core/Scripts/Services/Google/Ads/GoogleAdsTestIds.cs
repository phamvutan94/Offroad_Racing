namespace Core.Services.Google.Ads
{
using Core.Services.Google;

/// <summary>
/// Google's official test Ad Unit IDs.
/// Gameplay should not access this class directly.
/// GoogleAdsSettings chooses these IDs automatically when UseTestAds is enabled.
/// </summary>
internal static class GoogleAdsTestIds
{
    public static string Banner
    {
        get
        {
#if UNITY_ANDROID
            return "ca-app-pub-3940256099942544/6300978111";
#elif UNITY_IOS
            return "ca-app-pub-3940256099942544/2934735716";
#else
            return "unused";
#endif
        }
    }

    public static string AdaptiveBanner
    {
        get
        {
#if UNITY_ANDROID
            return "ca-app-pub-3940256099942544/9214589741";
#elif UNITY_IOS
            return "ca-app-pub-3940256099942544/2435281174";
#else
            return "unused";
#endif
        }
    }

    public static string Interstitial
    {
        get
        {
#if UNITY_ANDROID
            return "ca-app-pub-3940256099942544/1033173712";
#elif UNITY_IOS
            return "ca-app-pub-3940256099942544/4411468910";
#else
            return "unused";
#endif
        }
    }

    public static string Rewarded
    {
        get
        {
#if UNITY_ANDROID
            return "ca-app-pub-3940256099942544/5224354917";
#elif UNITY_IOS
            return "ca-app-pub-3940256099942544/1712485313";
#else
            return "unused";
#endif
        }
    }

    public static string AppOpen
    {
        get
        {
#if UNITY_ANDROID
            return "ca-app-pub-3940256099942544/9257395921";
#elif UNITY_IOS
            return "ca-app-pub-3940256099942544/5575463023";
#else
            return "unused";
#endif
        }
    }

    public static string NativeOverlay
    {
        get
        {
#if UNITY_ANDROID
            return "ca-app-pub-3940256099942544/2247696110";
#elif UNITY_IOS
            return "ca-app-pub-3940256099942544/3986624511";
#else
            return "unused";
#endif
        }
    }
}
}
