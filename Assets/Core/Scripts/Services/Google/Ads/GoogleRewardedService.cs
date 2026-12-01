namespace Core.Services.Google.Ads
{
using Core.Services.Google;
using System;
using GoogleMobileAds.Api;
using UnityEngine;

public sealed class GoogleRewardedService
{
    private static readonly TimeSpan MAX_AGE =
        TimeSpan.FromMinutes(55);

    private readonly GoogleAdsService owner;
    private readonly GoogleRewardedWaterfall waterfall;

    private RewardedAd ad;

    private DateTime loadedAtUtc;
    private int loadVersion;
    private int retryAttempt;
    private float nextRetryAt;

    private string activePlacement =
        string.Empty;

    public bool IsLoading
    {
        get => waterfall.Controller.Enabled ? waterfall.Controller.IsLoading : normalIsLoading;
        private set => normalIsLoading = value;
    }
    private bool normalIsLoading;

    public event Action OnLoaded;
    public event Action<LoadAdError> OnLoadFailed;
    public event Action OnOpened;
    public event Action OnClosed;
    public event Action<AdError> OnShowFailed;

    public GoogleRewardedService(
        GoogleAdsService owner)
    {
        this.owner =
            owner;
        waterfall = new GoogleRewardedWaterfall(owner);
        waterfall.Controller.Loaded += () => OnLoaded?.Invoke();
        waterfall.Controller.LoadFailed += error => OnLoadFailed?.Invoke(error);
        waterfall.Controller.Opened += () => OnOpened?.Invoke();
        waterfall.Controller.Closed += () => OnClosed?.Invoke();
        waterfall.Controller.ShowFailed += error => OnShowFailed?.Invoke(error);
    }

    internal void ConfigureWaterfall(GoogleWaterfallConfig config)
    {
        if (waterfall.Controller.Matches(config)) return;
        Destroy();
        ResetRetry();
        waterfall.Controller.Configure(config);
    }


    public bool IsReady
    {
        get
        {
            if (waterfall.Controller.Enabled) return waterfall.Controller.IsReady;
            if (ad == null)
                return false;

            if (DateTime.UtcNow -
                loadedAtUtc >= MAX_AGE)
            {
                return false;
            }

            return ad.CanShowAd();
        }
    }

    internal void Preload()
    {
        if (waterfall.Controller.Enabled) { waterfall.Controller.Tick(); return; }
        if (IsReady ||
            IsLoading ||
            Time.realtimeSinceStartup < nextRetryAt)
        {
            return;
        }

        Load();
    }


    // =========================================================
    // LOAD
    // =========================================================

    public void Load(
        Action<bool> callback = null)
    {
        if (waterfall.Controller.Enabled) { waterfall.Controller.Load(callback); return; }
        if (!owner.IsEnabled(
                GoogleAdFormat.RW))
        {
            callback?.Invoke(false);
            return;
        }

        if (IsLoading)
        {
            callback?.Invoke(false);
            return;
        }

        if (IsReady)
        {
            callback?.Invoke(true);
            return;
        }

        string adUnitId =
            owner.GetAdUnitId(
                GoogleAdFormat.RW
            );

        if (string.IsNullOrWhiteSpace(
                adUnitId))
        {
            callback?.Invoke(false);
            return;
        }

        int version =
            ++loadVersion;

        IsLoading =
            true;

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
                    IsLoading =
                        false;

                    ScheduleRetry();

                    callback?.Invoke(false);
                    return;
                }

                float requestedAt =
                    owner.NoteLoadStarted(GoogleAdFormat.RW);

                RewardedAd.Load(
                    adUnitId,
                    new AdRequest(),

                    (loadedAd, error) =>
                    {
                        owner.RunOnMainThread(() =>
                        {
                            HandleLoaded(
                                loadedAd,
                                error,
                                version,
                                requestedAt,
                                callback
                            );
                        });
                    });
            });
    }


    private void HandleLoaded(
        RewardedAd loadedAd,
        LoadAdError error,
        int version,
        float requestedAt,
        Action<bool> callback)
    {
        if (version !=
            loadVersion)
        {
            loadedAd?.Destroy();

            callback?.Invoke(false);

            return;
        }

        IsLoading =
            false;

        if (error != null ||
            loadedAd == null)
        {
            owner.LogLoadFailed(GoogleAdFormat.RW, error, requestedAt);
            ScheduleRetry();
            OnLoadFailed?.Invoke(error);

            callback?.Invoke(false);

            return;
        }

        ad =
            loadedAd;

        loadedAtUtc =
            DateTime.UtcNow;

        ResetRetry();

        owner.LogLoadSuccess(GoogleAdFormat.RW, requestedAt, loadedAd.GetResponseInfo());

        RegisterEvents(
            loadedAd
        );

        OnLoaded?.Invoke();

        callback?.Invoke(true);
    }


    // =========================================================
    // SSV
    // =========================================================

    public bool SetServerSideVerification(
        string customData)
    {
        if (waterfall.Controller.Enabled) return waterfall.Controller.SetVerification(customData);
        if (ad == null)
            return false;

        try
        {
            var options =
                new ServerSideVerificationOptions
                {
                    CustomData =
                        customData
                };

            ad.SetServerSideVerificationOptions(
                options
            );

            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning(
                "[GoogleAds] Rewarded SSV failed:\n" +
                e
            );

            return false;
        }
    }


    // =========================================================
    // SHOW
    // =========================================================

    public bool Show(
        Action<Reward> onReward,
        string placement = "")
    {
        if (waterfall.Controller.Enabled) return waterfall.Controller.Show(placement, onReward);
        if (!owner.IsEnabled(
                GoogleAdFormat.RW))
        {
            owner.LogShowFailed(
                GoogleAdFormat.RW,
                placement,
                "disabled"
            );

            return false;
        }

        if (!IsReady)
        {
            owner.LogShowFailed(
                GoogleAdFormat.RW,
                placement,
                "not_ready"
            );

            if (!IsLoading)
                Preload();

            return false;
        }

        if (!owner.TryReserveFullScreen())
        {
            owner.LogShowFailed(
                GoogleAdFormat.RW,
                placement,
                "fullscreen_busy"
            );

            return false;
        }

        activePlacement =
            placement;

        try
        {
            ad.Show(
                reward =>
                {
                    owner.RunOnMainThread(() =>
                    {
                        onReward?.Invoke(
                            reward
                        );
                    });
                });

            return true;
        }
        catch (Exception e)
        {
            owner.ReleaseFullScreen();

            owner.LogShowFailed(
                GoogleAdFormat.RW,
                activePlacement,
                "exception"
            );

            Debug.LogWarning(
                "[GoogleAds] Rewarded Show failed:\n" +
                e
            );

            FinishAndReload(ad);

            return false;
        }
    }


    // =========================================================
    // EVENTS
    // =========================================================

    private void RegisterEvents(
        RewardedAd target)
    {
        target.OnAdPaid += value =>
        {
            owner.RunOnMainThread(() =>
            {
                owner.RaisePaid(
                    GoogleAdFormat.RW,
                    value,
                    target.GetResponseInfo()
                );
            });
        };

        target.OnAdFullScreenContentOpened += () =>
        {
            owner.RunOnMainThread(() =>
            {
                owner.OnFullScreenOpened();
                owner.LogShowSuccess(
                    GoogleAdFormat.RW,
                    activePlacement,
                    target.GetResponseInfo()
                );

                OnOpened?.Invoke();
            });
        };

        target.OnAdFullScreenContentClosed += () =>
        {
            owner.RunOnMainThread(() =>
            {
                owner.ReleaseFullScreen();

                OnClosed?.Invoke();

                FinishAndReload(
                    target
                );
            });
        };

        target.OnAdFullScreenContentFailed += error =>
        {
            owner.RunOnMainThread(() =>
            {
                owner.ReleaseFullScreen();

                owner.LogShowFailed(
                    GoogleAdFormat.RW,
                    activePlacement,
                    "sdk_failed_to_open",
                    error
                );

                OnShowFailed?.Invoke(error);

                FinishAndReload(
                    target
                );
            });
        };
    }


    private void FinishAndReload(
        RewardedAd target)
    {
        if (ad == target)
        {
            DestroyCurrent();
        }
        else
        {
            target.Destroy();
        }

        if (owner.IsEnabled(
                GoogleAdFormat.RW))
        {
            ResetRetry();
            Load();
        }
    }

    private void ScheduleRetry()
    {
        float delay = Mathf.Min(
            300f,
            15f * Mathf.Pow(2f, retryAttempt)
        );

        retryAttempt = Mathf.Min(retryAttempt + 1, 5);
        nextRetryAt = Time.realtimeSinceStartup + delay;
    }

    private void ResetRetry()
    {
        retryAttempt = 0;
        nextRetryAt = 0f;
    }


    public ResponseInfo GetResponseInfo()
    {
        if (waterfall.Controller.Enabled) return waterfall.Controller.Response;
        return ad
            ?.GetResponseInfo();
    }


    // =========================================================
    // DESTROY
    // =========================================================

    public void Destroy()
    {
        waterfall.Controller.Destroy();
        ++loadVersion;

        IsLoading =
            false;

        DestroyCurrent();
    }


    private void DestroyCurrent()
    {
        if (ad == null)
            return;

        try
        {
            ad.Destroy();
        }
        catch
        {
            // ignored
        }

        ad =
            null;
    }
}
}
