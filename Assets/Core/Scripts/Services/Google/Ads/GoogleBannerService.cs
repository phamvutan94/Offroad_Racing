namespace Core.Services.Google.Ads
{
using Core.Services.Google;
using System;
using GoogleMobileAds.Api;
using UnityEngine;

public sealed class GoogleBannerService
{
    private readonly GoogleAdsService owner;

    private BannerView bannerView;

    private int loadVersion;
    private bool desiredVisible;
    private bool isLoaded;
    private int retryAttempt;
    private float nextRetryAt;
    private float nextAutoPreloadAt;

    public bool IsLoading { get; private set; }

    private string desiredPlacement = string.Empty;
    private string activePlacement = string.Empty;

    public bool IsLoaded =>
        bannerView != null &&
        isLoaded;

    public bool IsVisible =>
        IsLoaded &&
        desiredVisible;

    public event Action OnLoaded;
    public event Action<LoadAdError> OnLoadFailed;
    public event Action OnClicked;
    public event Action OnImpression;

    public GoogleBannerService(
        GoogleAdsService owner)
    {
        this.owner = owner;
    }

    internal void Preload()
    {
        float now = Time.realtimeSinceStartup;

        if (now < nextAutoPreloadAt)
            return;

        nextAutoPreloadAt =
            now + owner.Settings.BannerAutoPreloadIntervalSeconds;

        if (IsLoading ||
            now < nextRetryAt)
            return;

        if (IsLoaded)
        {
            if (desiredVisible)
                RefreshVisibleBanner();

            return;
        }

        LoadAdaptive(
            AdPosition.Bottom,
            showWhenLoaded: false
        );
    }

    private void RefreshVisibleBanner()
    {
        if (bannerView == null ||
            !isLoaded ||
            !desiredVisible ||
            IsLoading)
        {
            return;
        }

        IsLoading = true;

        try
        {
            bannerView.LoadAd(
                new AdRequest()
            );
        }
        catch (Exception e)
        {
            IsLoading = false;
            ScheduleRetry();

            Debug.LogWarning(
                "[GoogleAds] Banner refresh failed:\n" +
                e
            );
        }
    }


    // =========================================================
    // STANDARD BANNER
    // =========================================================

    public void Load(
        AdSize size,
        AdPosition position,
        bool showWhenLoaded = false,
        Action<bool> callback = null,
        string placement = "")
    {
        string adUnitId =
            owner.GetAdUnitId(
                GoogleAdFormat.Banner,
                adaptiveBanner: false
            );

        LoadInternal(
            adUnitId,
            size,
            position,
            showWhenLoaded,
            callback,
            placement
        );
    }


    // =========================================================
    // ADAPTIVE BANNER
    // =========================================================

    public void LoadAdaptive(
        AdPosition position = AdPosition.Bottom,
        bool showWhenLoaded = false,
        Action<bool> callback = null,
        string placement = "")
    {
        if (!owner.IsEnabled(
                GoogleAdFormat.Banner))
        {
            callback?.Invoke(false);
            return;
        }

        int safeWidth =
            MobileAds.Utils
                .GetDeviceSafeWidth();

        AdSize adaptiveSize =
            AdSize
                .GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(
                    safeWidth
                );

        string adUnitId =
            owner.GetAdUnitId(
                GoogleAdFormat.Banner,
                adaptiveBanner: true
            );

        LoadInternal(
            adUnitId,
            adaptiveSize,
            position,
            showWhenLoaded,
            callback,
            placement
        );
    }


    private void LoadInternal(
        string adUnitId,
        AdSize size,
        AdPosition position,
        bool showWhenLoaded,
        Action<bool> callback,
        string placement)
    {
        if (!owner.IsEnabled(
                GoogleAdFormat.Banner))
        {
            callback?.Invoke(false);
            return;
        }

        if (string.IsNullOrWhiteSpace(adUnitId) ||
            size == null)
        {
            callback?.Invoke(false);
            return;
        }

        int version =
            ++loadVersion;

        IsLoading = true;

        nextAutoPreloadAt =
            Time.realtimeSinceStartup +
            owner.Settings.BannerAutoPreloadIntervalSeconds;

        // A newly loaded banner always remains hidden until Show() is called.
        desiredVisible = false;
        _ = showWhenLoaded;

        desiredPlacement =
            placement;

        DestroyCurrent();

        owner.EnsureInitialized(
            success =>
            {
                if (version !=
                    loadVersion)
                {
                    callback?.Invoke(false);
                    return;
                }

                if (!success)
                {
                    IsLoading = false;
                    ScheduleRetry();
                    callback?.Invoke(false);
                    return;
                }

                CreateBanner(
                    adUnitId,
                    size,
                    position,
                    version,
                    callback
                );
            });
    }


    private void CreateBanner(
        string adUnitId,
        AdSize size,
        AdPosition position,
        int version,
        Action<bool> callback)
    {
        var view =
            new BannerView(
                adUnitId,
                size,
                position
            );

        bannerView =
            view;

        view.Hide();

        bool hasCompletedInitialLoad = false;

        view.OnBannerAdLoaded += () =>
        {
            owner.RunOnMainThread(() =>
            {
                if (version !=
                        loadVersion ||
                    bannerView != view)
                {
                    view.Destroy();
                    return;
                }

                isLoaded =
                    true;
                IsLoading = false;
                bool isInitialLoad =
                    !hasCompletedInitialLoad;

                hasCompletedInitialLoad = true;

                bool keepVisible =
                    !isInitialLoad &&
                    desiredVisible;

                ResetRetry();

                if (keepVisible)
                {
                    view.Show();
                }
                else
                {
                    desiredVisible = false;
                    view.Hide();
                }

                OnLoaded?.Invoke();

                if (isInitialLoad)
                    callback?.Invoke(true);
            });
        };

        view.OnBannerAdLoadFailed += error =>
        {
            owner.RunOnMainThread(() =>
            {
                if (version !=
                        loadVersion ||
                    bannerView != view)
                {
                    return;
                }

                isLoaded =
                    false;
                IsLoading = false;
                bool refreshFailed =
                    hasCompletedInitialLoad;

                ScheduleRetry();

                if (refreshFailed)
                {
                    // Keep the current visible BannerView and retry its content.
                    isLoaded = true;
                    OnLoadFailed?.Invoke(error);
                    return;
                }

                view.Destroy();

                bannerView =
                    null;

                if (desiredVisible)
                {
                    owner.LogShowFailed(
                        GoogleAdFormat.Banner,
                        desiredPlacement,
                        "load_failed",
                        error
                    );
                }

                OnLoadFailed?.Invoke(error);

                callback?.Invoke(false);
            });
        };

        view.OnAdClicked += () =>
        {
            owner.RunOnMainThread(
                () => OnClicked?.Invoke()
            );
        };

        view.OnAdImpressionRecorded += () =>
        {
            owner.RunOnMainThread(() =>
            {
                owner.LogShowSuccess(
                    GoogleAdFormat.Banner,
                    activePlacement,
                    view.GetResponseInfo()
                );

                OnImpression?.Invoke();
            });
        };

        view.OnAdPaid += value =>
        {
            owner.RunOnMainThread(() =>
            {
                owner.RaisePaid(
                    GoogleAdFormat.Banner,
                    value,
                    view.GetResponseInfo()
                );
            });
        };

        view.LoadAd(
            new AdRequest()
        );
    }

    private void ScheduleRetry()
    {
        float delay = Mathf.Min(
            300f,
            15f * Mathf.Pow(2f, retryAttempt)
        );

        retryAttempt = Mathf.Min(retryAttempt + 1, 5);
        nextRetryAt = Time.realtimeSinceStartup + delay;
        nextAutoPreloadAt = nextRetryAt;
    }

    private void ResetRetry()
    {
        retryAttempt = 0;
        nextRetryAt = 0f;
        nextAutoPreloadAt =
            Time.realtimeSinceStartup +
            owner.Settings.BannerAutoPreloadIntervalSeconds;
    }


    // =========================================================
    // SHOW / HIDE
    // =========================================================

    public bool Show(
        string placement = null)
    {
        if (!owner.IsEnabled(
                GoogleAdFormat.Banner))
        {
            owner.LogShowFailed(
                GoogleAdFormat.Banner,
                placement,
                "disabled"
            );

            return false;
        }

        desiredVisible =
            true;

        if (!string.IsNullOrWhiteSpace(
                placement))
        {
            desiredPlacement =
                placement;
        }

        if (!IsLoaded)
        {
            owner.LogShowFailed(
                GoogleAdFormat.Banner,
                desiredPlacement,
                "not_ready"
            );

            return false;
        }

        activePlacement =
            desiredPlacement;

        try
        {
            bannerView.Show();
            nextAutoPreloadAt =
                Time.realtimeSinceStartup +
                owner.Settings.BannerAutoPreloadIntervalSeconds;

            return true;
        }
        catch (Exception e)
        {
            desiredVisible = false;

            owner.LogShowFailed(
                GoogleAdFormat.Banner,
                activePlacement,
                "exception"
            );

            Debug.LogWarning(
                "[GoogleAds] Banner Show failed:\n" +
                e
            );

            return false;
        }
    }


    public void Hide()
    {
        desiredVisible =
            false;

        if (bannerView == null)
            return;

        try
        {
            bannerView.Hide();
        }
        catch (Exception e)
        {
            Debug.LogWarning(
                "[GoogleAds] Banner Hide failed:\n" +
                e
            );
        }
    }


    // =========================================================
    // POSITION / INFO
    // =========================================================

    public void SetPosition(
        AdPosition position)
    {
        bannerView
            ?.SetPosition(position);
    }


    public void SetPosition(
        int x,
        int y)
    {
        bannerView
            ?.SetPosition(x, y);
    }


    public float GetWidthPixels()
    {
        return bannerView
                   ?.GetWidthInPixels()
               ?? 0f;
    }


    public float GetHeightPixels()
    {
        return bannerView
                   ?.GetHeightInPixels()
               ?? 0f;
    }


    public ResponseInfo GetResponseInfo()
    {
        return bannerView
            ?.GetResponseInfo();
    }


    // =========================================================
    // DESTROY
    // =========================================================

    public void Destroy()
    {
        ++loadVersion;

        desiredVisible =
            false;

        IsLoading = false;

        nextAutoPreloadAt =
            Time.realtimeSinceStartup +
            owner.Settings.BannerAutoPreloadIntervalSeconds;

        DestroyCurrent();
    }


    private void DestroyCurrent()
    {
        isLoaded =
            false;

        if (bannerView == null)
            return;

        try
        {
            bannerView.Destroy();
        }
        catch
        {
            // ignored
        }

        bannerView =
            null;
    }
}
}
