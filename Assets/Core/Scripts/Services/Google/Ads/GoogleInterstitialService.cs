namespace Core.Services.Google.Ads
{
using Core.Services.Google;
using System;
using GoogleMobileAds.Api;
using UnityEngine;

public sealed class GoogleInterstitialService
{
    private static readonly TimeSpan MAX_AGE =
        TimeSpan.FromMinutes(55);

    private readonly GoogleAdsService owner;
    private readonly GoogleInterstitialWaterfall waterfall;
    private readonly InterstitialCooldown cooldown = new InterstitialCooldown();

    // IsReady describes loaded inventory; cooldown never prevents preloading.
    public double CooldownRemainingSeconds => cooldown.Remaining(
        Time.realtimeSinceStartupAsDouble,
        InterstitialCooldownSeconds());

    /// Starts the same cooldown as after an interstitial (Remote Config "interstitialCooldown"). GoogleAdsService
    /// calls it when a rewarded ad closes, so an interstitial never follows a rewarded ad straight away.
    public void StartCooldown()
    {
        cooldown.RecordDisplay(Time.realtimeSinceStartupAsDouble);
    }

    // A number from the JSON parameter "Remote_config" (Ant Colony layout), else the plain Remote Config key, else fallback.
    private static double RemoteNumber(string key, double fallback)
    {
        RemoteConfigService remoteConfig = GoogleServicesManager.Instance?.RemoteConfig;
        if (remoteConfig == null) return fallback;
        var json = remoteConfig.GetJson<System.Collections.Generic.Dictionary<string, object>>("Remote_config");
        if (json != null && json.TryGetValue(key, out object value) && value != null
            && double.TryParse(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double fromJson))
            return fromJson;
        return remoteConfig.GetDouble(key, fallback);
    }

    private double InterstitialCooldownSeconds()
    {
        double seconds = RemoteNumber("interstitialCooldown", owner.Settings.InterstitialCooldownSeconds);
        return !double.IsNaN(seconds) && !double.IsInfinity(seconds)
            ? Math.Max(0d, seconds)
            : owner.Settings.InterstitialCooldownSeconds;
    }

    private InterstitialAd ad;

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

    public GoogleInterstitialService(
        GoogleAdsService owner)
    {
        this.owner =
            owner;
        waterfall = new GoogleInterstitialWaterfall(owner);
        waterfall.Controller.Loaded += () => OnLoaded?.Invoke();
        waterfall.Controller.LoadFailed += error => OnLoadFailed?.Invoke(error);
        waterfall.Controller.Opened += () =>
        {
            RecordInterstitialDisplay();
            OnOpened?.Invoke();
        };
        waterfall.Controller.Closed += () =>
        {
            RecordInterstitialDisplay();
            OnClosed?.Invoke();
        };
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
                GoogleAdFormat.Inter))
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
                GoogleAdFormat.Inter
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
                    owner.NoteLoadStarted(GoogleAdFormat.Inter);

                InterstitialAd.Load(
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
        InterstitialAd loadedAd,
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
            owner.LogLoadFailed(GoogleAdFormat.Inter, error, requestedAt);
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

        owner.LogLoadSuccess(GoogleAdFormat.Inter, requestedAt, loadedAd.GetResponseInfo());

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
        if (CooldownRemainingSeconds > 0d)
        {
            owner.LogShowFailed(GoogleAdFormat.Inter, placement, "cooldown");
            return false;
        }

        if (waterfall.Controller.Enabled) return waterfall.Controller.Show(placement);

        if (!owner.IsEnabled(
                GoogleAdFormat.Inter))
        {
            owner.LogShowFailed(
                GoogleAdFormat.Inter,
                placement,
                "disabled"
            );

            return false;
        }

        if (!IsReady)
        {
            owner.LogShowFailed(
                GoogleAdFormat.Inter,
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
                GoogleAdFormat.Inter,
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
                GoogleAdFormat.Inter,
                activePlacement,
                "exception"
            );

            Debug.LogWarning(
                "[GoogleAds] Interstitial Show failed:\n" +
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
        InterstitialAd target)
    {
        target.OnAdPaid += value =>
        {
            owner.RunOnMainThread(() =>
            {
                owner.RaisePaid(
                    GoogleAdFormat.Inter,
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
                RecordInterstitialDisplay();
                owner.LogShowSuccess(
                    GoogleAdFormat.Inter,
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
                RecordInterstitialDisplay();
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
                    GoogleAdFormat.Inter,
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


    private void RecordInterstitialDisplay()
    {
        cooldown.RecordDisplay(Time.realtimeSinceStartupAsDouble);
    }

    private void FinishAndReload(
        InterstitialAd target)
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
                GoogleAdFormat.Inter))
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
