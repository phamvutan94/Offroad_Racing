namespace Core.Services.Google.Ads
{
    using Core.Services.Google;
    using System;
    using System.Collections.Generic;
    using GoogleMobileAds.Api;
    using GoogleMobileAds.Common;
    using GoogleMobileAds.Ump.Api;
    using UnityEngine;

    public sealed class GoogleAdsService
    {
        public GoogleAdsSettings Settings { get; }

        public bool IsInitialized { get; private set; }
        public bool IsInitializing { get; private set; }
        public bool IsFullScreenShowing { get; private set; }

        public bool AreEnabledAdsReady
        {
            get
            {
                if (Settings == null || !Settings.AnyFormatEnabled) return true;
                if (!IsInitialized) return false;
                return (!IsEnabled(GoogleAdFormat.Banner) || Banner.IsLoaded) &&
                    (!IsEnabled(GoogleAdFormat.Inter) || Interstitial.IsReady) &&
                    (!IsEnabled(GoogleAdFormat.RW) || Rewarded.IsReady) &&
                    (!IsEnabled(GoogleAdFormat.AOA) || AppOpen.IsReady) &&
                    (!IsEnabled(GoogleAdFormat.Native) || NativeOverlay.IsLoaded);
            }
        }

        // All formats are equal children of GoogleAdsService.
        public GoogleBannerService Banner { get; }
        public GoogleInterstitialService Interstitial { get; }
        public GoogleRewardedService Rewarded { get; }
        public GoogleAppOpenService AppOpen { get; }
        public GoogleNativeOverlayService NativeOverlay { get; }

        private readonly List<Action<bool>> initializeCallbacks =
            new List<Action<bool>>();

        private static readonly List<string> TestDeviceIds =
            new List<string>
            {
                "5f596387-b4c7-4221-90d6-3cd8b745d1c1",
                "62aa5a99-3e3b-4e55-b8fb-c09d3e9b3876",
                "caf2f1ea-37ab-4343-ae31-d52ece588a15"
            };

        private readonly FirebaseAnalyticsService analytics;

        private float nextPreloadCheckAt;
        private bool invalidWaterfallReported;
        private string lastWaterfallSelection;

        public event Action<
            GoogleAdFormat,
            AdValue,
            string> OnAdPaid;

        public GoogleAdsService(
            GoogleAdsSettings settings,
            FirebaseAnalyticsService analytics = null)
        {
            Settings =
                settings ?? GoogleAdsSettings.CreateRuntimeDisabled();

            this.analytics = analytics;

            Banner =
                new GoogleBannerService(this);

            Interstitial =
                new GoogleInterstitialService(this);

            Rewarded =
                new GoogleRewardedService(this);

            // a rewarded ad counts for the interstitial cooldown too
            Rewarded.OnClosed += Interstitial.StartCooldown;

            AppOpen =
                new GoogleAppOpenService(this);

            NativeOverlay =
                new GoogleNativeOverlayService(this);
        }

        public void Initialize(
            Action<bool> callback = null)
        {
            if (!ConsentInformation.CanRequestAds())
            {
                Debug.LogWarning(
                    "[GoogleAds] Initialization blocked until UMP consent allows ad requests.");
                callback?.Invoke(false);
                return;
            }

            if (!Settings.AnyFormatEnabled)
            {
                callback?.Invoke(false);
                return;
            }

            if (IsInitialized)
            {
                callback?.Invoke(true);
                return;
            }

            if (callback != null)
                initializeCallbacks.Add(callback);

            if (IsInitializing)
                return;

            IsInitializing = true;

            MobileAds.SetRequestConfiguration(
                new RequestConfiguration
                {
                    TestDeviceIds = TestDeviceIds
                });

            GoogleMobileAds.Api.MobileAds.Initialize(
                (GoogleMobileAds.Api.InitializationStatus status) =>
            {
                RunOnMainThread(() =>
                {
                    IsInitializing = false;
                    IsInitialized = status != null;

                    Debug.Log(
                        IsInitialized
                            ? "[GoogleAds] SDK initialized."
                            : "[GoogleAds] SDK initialization failed.");

                    if (IsInitialized)
                    {
                        PreloadEnabledAds();
                        nextPreloadCheckAt = Time.realtimeSinceStartup + 1f;
                    }

                    FlushInitializeCallbacks(
                        IsInitialized);
                });
            });
        }

        public void Tick()
        {
            if (!IsInitialized ||
                Time.realtimeSinceStartup < nextPreloadCheckAt)
            {
                return;
            }

            nextPreloadCheckAt = Time.realtimeSinceStartup + 1f;
            PreloadEnabledAds();
        }

        private void PreloadEnabledAds()
        {
            RefreshWaterfallConfig();
            if (IsEnabled(GoogleAdFormat.Banner))
                Banner.Preload();

            if (IsEnabled(GoogleAdFormat.Inter))
                Interstitial.Preload();

            if (IsEnabled(GoogleAdFormat.RW))
                Rewarded.Preload();

            if (IsEnabled(GoogleAdFormat.Native))
                NativeOverlay.Preload();
        }


        internal void EnsureInitialized(
            Action<bool> callback)
        {
            if (IsInitialized)
            {
                callback?.Invoke(true);
                return;
            }

            Initialize(callback);
        }

        public bool IsEnabled(
            GoogleAdFormat format)
        {
            if (Settings == null)
                return false;

            switch (format)
            {
                case GoogleAdFormat.Banner:
                    return Settings.EnableBanner;

                case GoogleAdFormat.Inter:
                    return Settings.EnableInterstitial;

                case GoogleAdFormat.RW:
                    return Settings.EnableRewarded;

                case GoogleAdFormat.AOA:
                    return Settings.EnableAppOpen;

                case GoogleAdFormat.Native:
                    return Settings.EnableNativeOverlay;

                default:
                    return false;
            }
        }

        // =========================================================
        // AD UNIT ID
        // =========================================================

        internal string GetAdUnitId(
            GoogleAdFormat format,
            bool adaptiveBanner = false)
        {
            string adUnitId =
                Settings.GetAdUnitId(
                    format,
                    adaptiveBanner
                );

            if (string.IsNullOrWhiteSpace(adUnitId))
            {
                Debug.LogError(
                    $"[GoogleAds] Missing Ad Unit ID for {format}. " +
                    "Set it in GoogleAdsSettings or enable Use Test Ads."
                );

                return string.Empty;
            }

            return adUnitId;
        }


        internal bool TryReserveFullScreen()
        {
            if (IsFullScreenShowing)
                return false;

            IsFullScreenShowing = true;
            return true;
        }

        internal void ReleaseFullScreen()
        {
            IsFullScreenShowing = false;
            SetGameAudioPaused(false);
        }

        /// <summary>
        /// Gọi khi quảng cáo toàn màn hình (inter, rewarded, app open) đã mở.
        /// Một số mạng quảng cáo/thiết bị không pause Unity nên phải tự tắt âm thanh game.
        /// </summary>
        internal void OnFullScreenOpened()
        {
            SetGameAudioPaused(true);
        }

        private static void SetGameAudioPaused(bool paused)
        {
            // Pause (không chỉnh volume): nhạc nền phát tiếp từ chỗ dừng khi đóng quảng cáo.
            AudioListener.pause = paused;
        }

        internal void RaisePaid(
            GoogleAdFormat format,
            AdValue value,
            ResponseInfo responseInfo)
        {
            string responseId =
                responseInfo?.GetResponseId();

            // Kept on Unity main thread by callers in these services.
            OnAdPaid?.Invoke(
                format,
                value,
                responseId);
        }

        // =========================================================
        // FIREBASE ANALYTICS - AD SHOW RESULT
        // =========================================================

        internal void LogShowSuccess(
            GoogleAdFormat format,
            string placement,
            ResponseInfo responseInfo = null)
        {
            if (analytics == null)
                return;

            analytics.LogEvent(
                BuildAnalyticsEventName(
                    "adShowSuccess",
                    format,
                    placement
                ),

                new AnalyticsParam(
                    "ad_source",
                    "admob"
                )
            );
        }

        private void RefreshWaterfallConfig()
        {
            // Keep the current backend alive until its full-screen callbacks finish.
            if (IsFullScreenShowing) return;
            var remote = GoogleServicesManager.Instance?.RemoteConfig;
            GoogleWaterfallConfig inter = null, reward = null;
            bool requested = GoogleWaterfallConfig.IsEnabled(remote);
            if (requested)
            {
                inter = GoogleWaterfallConfig.Read(remote, Settings, GoogleAdFormat.Inter);
                reward = GoogleWaterfallConfig.Read(remote, Settings, GoogleAdFormat.RW);
                if ((Settings.EnableInterstitial && !inter.IsValid(Settings.UseTestAds)) ||
                    (Settings.EnableRewarded && !reward.IsValid(Settings.UseTestAds)))
                {
                    inter = reward = null;
                    if (!invalidWaterfallReported)
                        Debug.LogWarning("[GoogleAds] Waterfall requires four distinct valid unit IDs per enabled format. Keeping Normal ads.");
                    invalidWaterfallReported = true;
                }
                else invalidWaterfallReported = false;
            }
            else invalidWaterfallReported = false;
            string selection = remote == null ? "Normal: Remote Config unavailable."
                : !requested ? "Normal: Remote_config.ads_waterfall_enabled=false or missing."
                : inter == null ? "Normal: Waterfall unit IDs are invalid for the current platform."
                : "Waterfall: Remote_config.ads_waterfall_enabled=true; unit IDs validated.";
            if (selection != lastWaterfallSelection)
            {
                lastWaterfallSelection = selection;
                Debug.Log("[GoogleAds][Waterfall] Backend selection | " + selection);
            }
            Interstitial.ConfigureWaterfall(inter);
            Rewarded.ConfigureWaterfall(reward);
        }

        internal void LogWaterfallEvent(string name, params AnalyticsParam[] parameters)
        {
            string details = parameters == null || parameters.Length == 0
                ? string.Empty
                : " | " + string.Join(", ", Array.ConvertAll(parameters,
                    parameter => parameter.Name + "=" + parameter.Value));
            Debug.Log("[GoogleAds][Waterfall] Event: " + name + details);
            analytics?.LogEvent(name, parameters);
        }

        internal void LogShowFailed(
            GoogleAdFormat format,
            string placement,
            string reason,
            AdError error = null)
        {
            if (analytics == null)
                return;

            string eventName =
                BuildAnalyticsEventName(
                    "adShowFailed",
                    format,
                    placement
                );

            // Why no ad was there: the network now and how the last load went.
            var load = LoadTrackOf(format);
            var context = new[]
            {
                new AnalyticsParam("net", NetworkState()),
                new AnalyticsParam("load_state", LoadState(format)),
                new AnalyticsParam("last_error_code", load.LastErrorCode),
                new AnalyticsParam("ms_since_request", load.RequestedAt < 0f ? -1L : MillisecondsSince(load.RequestedAt))
            };

            if (error != null)
            {
                analytics.LogEvent(
                    eventName,
                    Concat(
                        new[]
                        {
                            new AnalyticsParam("ad_source", "admob"),
                            new AnalyticsParam("reason", string.IsNullOrEmpty(reason) ? "sdk_err" : reason),
                            new AnalyticsParam("err_code", error.GetCode()),
                            new AnalyticsParam("err_domain", error.GetDomain() ?? string.Empty)
                        },
                        context)
                );

                // A LoadAdError here is a load that failed (the native overlay's preload), already sent as
                // ad_load_failed; only an ad that loaded and then failed to show is an ad_show_error.
                if (!(error is LoadAdError))
                {
                    analytics.LogEvent(
                        "ad_show_error",
                        new AnalyticsParam("ad_format", ToAnalyticsFormat(format)),
                        new AnalyticsParam("error_code", error.GetCode()),
                        new AnalyticsParam("error_msg", Cut(error.GetMessage()))
                    );
                }

                return;
            }

            analytics.LogEvent(
                eventName,
                Concat(
                    new[]
                    {
                        new AnalyticsParam("ad_source", "admob"),
                        new AnalyticsParam("reason", string.IsNullOrEmpty(reason) ? "unknown" : reason)
                    },
                    context)
            );
        }

        // =========================================================
        // FIREBASE ANALYTICS - AD LOAD RESULT
        // =========================================================

        // Per format: when the last load was asked for, and how the loads since the last success went.
        private sealed class LoadTrack
        {
            internal float RequestedAt = -1f;
            internal int LastErrorCode = -1;
            internal bool LastFailed;
            internal int FailuresSinceSuccess;
        }

        private readonly Dictionary<GoogleAdFormat, LoadTrack> loadTracks =
            new Dictionary<GoogleAdFormat, LoadTrack>();

        // Error code sent when a load reported neither an ad nor an error.
        private const int NoAdNoErrorCode = -2;

        private LoadTrack LoadTrackOf(GoogleAdFormat format)
        {
            if (!loadTracks.TryGetValue(format, out var track))
            {
                track = new LoadTrack();
                loadTracks[format] = track;
            }

            return track;
        }

        /// <summary>
        /// Call right before an ad request goes out. Returns the time to hand back to
        /// <see cref="LogLoadFailed"/> or <see cref="LogLoadSuccess"/>, so concurrent requests
        /// (waterfall tiers) each measure their own load time.
        /// </summary>
        internal float NoteLoadStarted(
            GoogleAdFormat format)
        {
            float now = Time.realtimeSinceStartup;
            LoadTrackOf(format).RequestedAt = now;
            return now;
        }

        internal void LogLoadFailed(
            GoogleAdFormat format,
            LoadAdError error,
            float requestedAt,
            int tier = 0)
        {
            var track = LoadTrackOf(format);
            int retry = track.FailuresSinceSuccess;
            track.FailuresSinceSuccess++;
            track.LastFailed = true;
            track.LastErrorCode = error != null ? error.GetCode() : NoAdNoErrorCode;

            analytics?.LogEvent(
                "ad_load_failed",
                new AnalyticsParam("ad_format", ToAnalyticsFormat(format)),
                new AnalyticsParam("error_code", track.LastErrorCode),
                new AnalyticsParam("error_msg", Cut(error?.GetMessage())),
                new AnalyticsParam("net", NetworkState()),
                new AnalyticsParam("load_ms", MillisecondsSince(requestedAt)),
                new AnalyticsParam("retry", retry),
                new AnalyticsParam("tier", tier)
            );
        }

        internal void LogLoadSuccess(
            GoogleAdFormat format,
            float requestedAt,
            ResponseInfo responseInfo,
            int tier = 0)
        {
            var track = LoadTrackOf(format);
            int retry = track.FailuresSinceSuccess;
            track.FailuresSinceSuccess = 0;
            track.LastFailed = false;

            analytics?.LogEvent(
                "ad_load_success",
                new AnalyticsParam("ad_format", ToAnalyticsFormat(format)),
                new AnalyticsParam("load_ms", MillisecondsSince(requestedAt)),
                new AnalyticsParam("retry", retry),
                new AnalyticsParam("ad_network", Cut(ReadAdNetwork(responseInfo))),
                new AnalyticsParam("tier", tier)
            );
        }

        private string LoadState(
            GoogleAdFormat format)
        {
            if (IsLoading(format))
                return "loading";

            return LoadTrackOf(format).LastFailed ? "failed" : "idle";
        }

        private bool IsLoading(
            GoogleAdFormat format)
        {
            switch (format)
            {
                case GoogleAdFormat.Banner:
                    return Banner.IsLoading;

                case GoogleAdFormat.Inter:
                    return Interstitial.IsLoading;

                case GoogleAdFormat.RW:
                    return Rewarded.IsLoading;

                case GoogleAdFormat.AOA:
                    return AppOpen.IsLoading;

                case GoogleAdFormat.Native:
                    return NativeOverlay.IsLoading;

                default:
                    return false;
            }
        }

        private static string NetworkState()
        {
            switch (Application.internetReachability)
            {
                case NetworkReachability.NotReachable:
                    return "none";

                case NetworkReachability.ReachableViaLocalAreaNetwork:
                    return "wifi";

                default:
                    return "cell";
            }
        }

        private static long MillisecondsSince(
            float time)
        {
            return (long)Math.Max(0d, (Time.realtimeSinceStartup - time) * 1000d);
        }

        private const int MaxFirebaseParamValueLength = 100;

        private static string Cut(
            string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            return value.Length > MaxFirebaseParamValueLength
                ? value.Substring(0, MaxFirebaseParamValueLength)
                : value;
        }

        private static AnalyticsParam[] Concat(
            AnalyticsParam[] first,
            AnalyticsParam[] second)
        {
            var all = new AnalyticsParam[first.Length + second.Length];
            first.CopyTo(all, 0);
            second.CopyTo(all, first.Length);
            return all;
        }

        // Like the response id, the adapter info may throw on the GMA Android Next-Gen SDK; the network name
        // is only detail and must not cost the load event.
        private static string ReadAdNetwork(
            ResponseInfo responseInfo)
        {
            if (responseInfo == null)
                return "unknown";

            try
            {
                string name = responseInfo.GetLoadedAdapterResponseInfo()?.AdSourceName;
                return string.IsNullOrEmpty(name) ? "unknown" : name;
            }
            catch (Exception e)
            {
                if (!adNetworkWarningLogged)
                {
                    adNetworkWarningLogged = true;
                    Debug.LogWarning("[GoogleAds] Ad network name unavailable: " + e.Message);
                }

                return "unknown";
            }
        }

        private static bool adNetworkWarningLogged;

        private const int MaxFirebaseEventNameLength = 40;

        private static string BuildAnalyticsEventName(
            string baseEventName,
            GoogleAdFormat format,
            string placement)
        {
            string eventName =
                NormalizeEventNamePart(baseEventName) +
                "_" +
                NormalizeEventNamePart(ToAnalyticsFormat(format)) +
                "_" +
                NormalizeEventNamePart(NormalizePlacement(placement));

            if (eventName.Length <= MaxFirebaseEventNameLength)
                return eventName;

            // Firebase event names are limited to 40 characters. Keep a stable
            // hash suffix so different long format/placement pairs stay distinct.
            string hashSuffix =
                "_" + ComputeStableHash(eventName).ToString("x6");

            return eventName.Substring(
                       0,
                       MaxFirebaseEventNameLength - hashSuffix.Length
                   ) +
                   hashSuffix;
        }

        private static string NormalizeEventNamePart(
            string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "unknown";

            char[] normalized =
                value.Trim().ToLowerInvariant().ToCharArray();

            for (int i = 0; i < normalized.Length; i++)
            {
                char character = normalized[i];
                if ((character < 'a' || character > 'z') &&
                    (character < '0' || character > '9') &&
                    character != '_')
                {
                    normalized[i] = '_';
                }
            }

            return new string(normalized);
        }

        private static uint ComputeStableHash(
            string value)
        {
            unchecked
            {
                uint hash = 2166136261;

                for (int i = 0; i < value.Length; i++)
                {
                    hash ^= value[i];
                    hash *= 16777619;
                }

                return hash & 0x00ffffff;
            }
        }

        private static string NormalizePlacement(
            string placement)
        {
            return string.IsNullOrWhiteSpace(placement)
                ? "unknown"
                : placement.Trim();
        }

        private static string ToAnalyticsFormat(
            GoogleAdFormat format)
        {
            switch (format)
            {
                case GoogleAdFormat.Banner:
                    return "banner";

                case GoogleAdFormat.Inter:
                    return "interstitial";

                case GoogleAdFormat.RW:
                    return "rewarded";

                case GoogleAdFormat.AOA:
                    return "app_open";

                case GoogleAdFormat.Native:
                    return "native_overlay";

                default:
                    return "unknown";
            }
        }

        internal void RunOnMainThread(
            Action action)
        {
            if (action == null)
                return;

            MobileAdsEventExecutor
                .ExecuteInUpdate(action);
        }

        private void FlushInitializeCallbacks(
            bool success)
        {
            var callbacks =
                initializeCallbacks.ToArray();

            initializeCallbacks.Clear();

            foreach (var callback in callbacks)
            {
                try
                {
                    callback?.Invoke(success);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        public void DestroyAll()
        {
            Banner.Destroy();
            Interstitial.Destroy();
            Rewarded.Destroy();
            AppOpen.Destroy();
            NativeOverlay.Destroy();

            IsFullScreenShowing = false;
            SetGameAudioPaused(false);
        }
    }

    public enum GoogleAdFormat
    {
        Banner,
        Inter,
        RW,
        AOA,
        Native
    }
}
