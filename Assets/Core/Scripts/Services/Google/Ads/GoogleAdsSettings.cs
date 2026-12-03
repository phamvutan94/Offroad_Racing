namespace Core.Services.Google.Ads
{
using Core.Services.Google;
using UnityEngine;

[CreateAssetMenu(
    fileName = "GoogleAdsSettings",
    menuName = "Google Services/Google Ads Settings")]
public sealed class GoogleAdsSettings : ScriptableObject
{
    // =========================================================
    // SDK
    // =========================================================

    [Header("SDK")]

    [Tooltip(
        "Automatically run the UMP consent flow, then initialize Mobile Ads when ad requests are allowed.")]
    [SerializeField]
    private bool autoInitializeSdkOnStart = true;


    [Tooltip(
        "Use Google's official test Ad Unit IDs. Keep this enabled while developing.")]
    [SerializeField]
    private bool useTestAds = true;

    [Tooltip(
        "Seconds between Banner auto-preload checks. A ready Banner is not requested again.")]
    [Min(1f)]
    [SerializeField]
    private float bannerAutoPreloadIntervalSeconds = 45f;

    [Tooltip("Seconds between Native Overlay fake-banner refreshes.")]
    [Min(1f)]
    [SerializeField]
    private float nativeOverlayAutoReloadIntervalSeconds = 45f;

    [Header("Interstitial Cooldown")]
    [Tooltip("Minimum seconds after closing an interstitial before showing another. Applies to Normal and Waterfall. Set to 0 to disable.")]
    [Min(0f)]
    [SerializeField]
    private float interstitialCooldownSeconds = 120f;


    // =========================================================
    // ENABLED FORMATS
    // =========================================================

    [Header("UI")]

    [Tooltip("Shown when a rewarded ad the player asked for could not open (an AdToast prefab).")]
    [SerializeField]
    private AdToast noAdToast;

    public AdToast NoAdToast =>
        noAdToast;

    [Header("Enabled Ad Formats")]

    [SerializeField]
    private bool enableBanner = true;

    [SerializeField]
    private bool enableInterstitial = true;

    [SerializeField]
    private bool enableRewarded = true;

    [SerializeField]
    private bool enableAppOpen = true;

    [SerializeField]
    private bool enableNativeOverlay = true;
    [SerializeField]
    private bool nativeBannerPortrait = true;


    // =========================================================
    // ANDROID IDs
    // =========================================================

    [Header("Android Ad Unit IDs")]

    [SerializeField]
    private string androidBannerAdUnitId = "";

    [SerializeField]
    private string androidInterstitialAdUnitId = "";

    [SerializeField]
    private string androidRewardedAdUnitId = "";

    [SerializeField]
    private string androidAppOpenAdUnitId = "";

    [SerializeField]
    private string androidNativeOverlayAdUnitId = "";


    // =========================================================
    // IOS IDs
    // =========================================================

    [Header("iOS Ad Unit IDs")]

    [SerializeField]
    private string iosBannerAdUnitId = "";

    [SerializeField]
    private string iosInterstitialAdUnitId = "";

    [SerializeField]
    private string iosRewardedAdUnitId = "";

    [SerializeField]
    private string iosAppOpenAdUnitId = "";

    [SerializeField]
    private string iosNativeOverlayAdUnitId = "";


    // =========================================================
    // PUBLIC SETTINGS
    // =========================================================

    public bool AutoInitializeSdkOnStart =>
        autoInitializeSdkOnStart;

    public bool UseTestAds =>
        useTestAds;

    public float BannerAutoPreloadIntervalSeconds =>
        Mathf.Max(1f, bannerAutoPreloadIntervalSeconds);

    public float NativeOverlayAutoReloadIntervalSeconds =>
        Mathf.Max(1f, nativeOverlayAutoReloadIntervalSeconds);

    public bool EnableBanner =>
        enableBanner;

    public float InterstitialCooldownSeconds =>
        float.IsNaN(interstitialCooldownSeconds) || float.IsInfinity(interstitialCooldownSeconds)
            ? 120f : Mathf.Max(0f, interstitialCooldownSeconds);

    public bool EnableInterstitial =>
        enableInterstitial;

    public bool EnableRewarded =>
        enableRewarded;

    public bool EnableAppOpen =>
        enableAppOpen;

    public bool EnableNativeOverlay =>
        enableNativeOverlay;
    public bool NativeBannerPortrait =>
        nativeBannerPortrait;

    public bool AnyFormatEnabled =>
        enableBanner ||
        enableInterstitial ||
        enableRewarded ||
        enableAppOpen ||
        enableNativeOverlay;


    // =========================================================
    // AD UNIT ID
    // =========================================================

    public string GetAdUnitId(
        GoogleAdFormat format,
        bool adaptiveBanner = false)
    {
        if (useTestAds)
        {
            return GetTestAdUnitId(
                format,
                adaptiveBanner
            );
        }

#if UNITY_ANDROID

        return GetAndroidAdUnitId(
            format
        );

#elif UNITY_IOS

        return GetIosAdUnitId(
            format
        );

#else

        // Editor/Desktop has no production mobile Ad Unit ID.
        return string.Empty;

#endif
    }


    private static string GetTestAdUnitId(
        GoogleAdFormat format,
        bool adaptiveBanner)
    {
        switch (format)
        {
            case GoogleAdFormat.Banner:

                return adaptiveBanner
                    ? GoogleAdsTestIds.AdaptiveBanner
                    : GoogleAdsTestIds.Banner;


            case GoogleAdFormat.Inter:

                return GoogleAdsTestIds.Interstitial;


            case GoogleAdFormat.RW:

                return GoogleAdsTestIds.Rewarded;


            case GoogleAdFormat.AOA:

                return GoogleAdsTestIds.AppOpen;


            case GoogleAdFormat.Native:

                return GoogleAdsTestIds.NativeOverlay;


            default:

                return string.Empty;
        }
    }


    private string GetAndroidAdUnitId(
        GoogleAdFormat format)
    {
        switch (format)
        {
            case GoogleAdFormat.Banner:
                return androidBannerAdUnitId;

            case GoogleAdFormat.Inter:
                return androidInterstitialAdUnitId;

            case GoogleAdFormat.RW:
                return androidRewardedAdUnitId;

            case GoogleAdFormat.AOA:
                return androidAppOpenAdUnitId;

            case GoogleAdFormat.Native:
                return androidNativeOverlayAdUnitId;

            default:
                return string.Empty;
        }
    }


    private string GetIosAdUnitId(
        GoogleAdFormat format)
    {
        switch (format)
        {
            case GoogleAdFormat.Banner:
                return iosBannerAdUnitId;

            case GoogleAdFormat.Inter:
                return iosInterstitialAdUnitId;

            case GoogleAdFormat.RW:
                return iosRewardedAdUnitId;

            case GoogleAdFormat.AOA:
                return iosAppOpenAdUnitId;

            case GoogleAdFormat.Native:
                return iosNativeOverlayAdUnitId;

            default:
                return string.Empty;
        }
    }


    // =========================================================
    // RUNTIME FALLBACK
    // =========================================================

    public static GoogleAdsSettings CreateRuntimeDisabled()
    {
        var settings =
            CreateInstance<GoogleAdsSettings>();

        settings.autoInitializeSdkOnStart = false;
        settings.useTestAds = false;

        settings.enableBanner = false;
        settings.enableInterstitial = false;
        settings.enableRewarded = false;
        settings.enableAppOpen = false;
        settings.enableNativeOverlay = false;

        return settings;
    }
}
}
