namespace Core.Services.Google.Ads
{
using Core.Services.Google;
using System;
using GoogleMobileAds.Api;
using UnityEngine;

public sealed class GoogleAppOpenService
{
    private static readonly TimeSpan MAX_AGE =
        TimeSpan.FromHours(4);

    private readonly GoogleAdsService owner;

    private AppOpenAd ad;

    private DateTime loadedAtUtc;
    private int loadVersion;

    private string activePlacement =
        string.Empty;

    public bool IsLoading
    {
        get;
        private set;
    }

    public bool AutoReload
    {
        get;
        set;
    } = true;

    public event Action OnLoaded;
    public event Action<LoadAdError> OnLoadFailed;
    public event Action OnOpened;
    public event Action OnClosed;
    public event Action<AdError> OnShowFailed;

    public GoogleAppOpenService(
        GoogleAdsService owner)
    {
        this.owner =
            owner;
    }


    public bool IsReady
    {
        get
        {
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


    // =========================================================
    // LOAD
    // =========================================================

    public void Load(
        Action<bool> callback = null)
    {
        if (!owner.IsEnabled(
                GoogleAdFormat.AOA))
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
                GoogleAdFormat.AOA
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

                    callback?.Invoke(false);
                    return;
                }

                float requestedAt =
                    owner.NoteLoadStarted(GoogleAdFormat.AOA);

                AppOpenAd.Load(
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
        AppOpenAd loadedAd,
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
            owner.LogLoadFailed(GoogleAdFormat.AOA, error, requestedAt);
            OnLoadFailed?.Invoke(error);

            callback?.Invoke(false);

            return;
        }

        ad =
            loadedAd;

        loadedAtUtc =
            DateTime.UtcNow;

        owner.LogLoadSuccess(GoogleAdFormat.AOA, requestedAt, loadedAd.GetResponseInfo());

        RegisterEvents(
            loadedAd
        );

        OnLoaded?.Invoke();

        callback?.Invoke(true);
    }


    // =========================================================
    // SHOW
    // =========================================================

    public bool Show(
        string placement = "")
    {
        if (!owner.IsEnabled(
                GoogleAdFormat.AOA))
        {
            owner.LogShowFailed(
                GoogleAdFormat.AOA,
                placement,
                "disabled"
            );

            return false;
        }

        if (!IsReady)
        {
            owner.LogShowFailed(
                GoogleAdFormat.AOA,
                placement,
                "not_ready"
            );

            if (!IsLoading)
                Load();

            return false;
        }

        if (!owner.TryReserveFullScreen())
        {
            owner.LogShowFailed(
                GoogleAdFormat.AOA,
                placement,
                "fullscreen_busy"
            );

            return false;
        }

        activePlacement =
            placement;

        try
        {
            ad.Show();

            return true;
        }
        catch (Exception e)
        {
            owner.ReleaseFullScreen();

            owner.LogShowFailed(
                GoogleAdFormat.AOA,
                activePlacement,
                "exception"
            );

            Debug.LogWarning(
                "[GoogleAds] AppOpen Show failed:\n" +
                e
            );

            return false;
        }
    }


    // =========================================================
    // EVENTS
    // =========================================================

    private void RegisterEvents(
        AppOpenAd target)
    {
        target.OnAdPaid += value =>
        {
            owner.RunOnMainThread(() =>
            {
                owner.RaisePaid(
                    GoogleAdFormat.AOA,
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
                    GoogleAdFormat.AOA,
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
                    GoogleAdFormat.AOA,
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
        AppOpenAd target)
    {
        if (ad == target)
        {
            DestroyCurrent();
        }
        else
        {
            target.Destroy();
        }

        if (AutoReload &&
            owner.IsEnabled(
                GoogleAdFormat.AOA))
        {
            Load();
        }
    }


    public ResponseInfo GetResponseInfo()
    {
        return ad
            ?.GetResponseInfo();
    }


    // =========================================================
    // DESTROY
    // =========================================================

    public void Destroy()
    {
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
