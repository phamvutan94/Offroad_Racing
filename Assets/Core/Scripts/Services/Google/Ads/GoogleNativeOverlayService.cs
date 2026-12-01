namespace Core.Services.Google.Ads
{
    using GoogleMobileAds.Api;
    using System;
    using UnityEngine;

    public sealed class GoogleNativeOverlayService
    {
        public static bool CanShowNativeBanner;

        private readonly GoogleAdsService owner;

        public GoogleNativeOverlayService(GoogleAdsService owner)
        {
            this.owner = owner;
        }

        private NativeOverlayAd _nativeOverlayAdBanner;

        private NativeOverlayAd _preloadedNativeOverlayAd;
        // Mark before calling the SDK: Android creates its view asynchronously.
        // All scene and popup placements must share this one render request.
        private NativeOverlayAd _renderedBannerAd;
        private bool _isAdLoaded = false;
        private bool _isAdLoading = false;
        private bool _isPreloadingAd = false;
        private bool _renderWhenPreloadCompletes = false;
        private bool _isAutoReloadActive = false;
        private Action _renderAfterReload;
        private Action _onAdLoaded;

        private int _loadVersion;
        private int _requestSequence;
        private float _nextAutoReloadAt;
        private float _nextPreloadRetryAt;
        private bool _desiredVisible;
        private string _activePlacement = "native_fake_banner";

        public bool IsLoaded =>
            _isAdLoaded && _nativeOverlayAdBanner != null;

        public bool IsLoading =>
            _isAdLoading || _isPreloadingAd;

        public Action onFakeBannerDisplayed;

        internal void Preload()
        {
            float now = Time.realtimeSinceStartup;

            if (_isAutoReloadActive)
            {
                if (_preloadedNativeOverlayAd == null &&
                    !_isPreloadingAd &&
                    now >= _nextPreloadRetryAt)
                {
                    PreloadNextAd();
                }

                if (now >= _nextAutoReloadAt)
                    RenderPreloadedAd();
            }

            if (!_isAdLoaded &&
                !_isAdLoading &&
                now >= _nextPreloadRetryAt)
            {
                LoadAd();
            }
        }

        /// <summary>
        /// Hàm Tải Quảng Cáo
        /// </summary>
        public void LoadAd(Action onAdLoaded = null)
        {
            if (!owner.IsEnabled(GoogleAdFormat.Native))
                return;

            if (onAdLoaded != null)
                _onAdLoaded += onAdLoaded;

            if (_isAdLoaded)
            {
                InvokeLoadedCallbacks();
                return;
            }

            if (_isAdLoading)
                return;

            if (!owner.IsInitialized)
            {
                int initializeVersion = ++_loadVersion;
                _isAdLoading = true;

                owner.EnsureInitialized(success =>
                {
                    if (initializeVersion != _loadVersion)
                        return;

                    _isAdLoading = false;

                    if (success)
                    {
                        LoadAd();
                    }
                    else
                    {
                        _nextPreloadRetryAt =
                            Time.realtimeSinceStartup + 15f;
                    }
                });

                return;
            }

            _isAdLoading = true;
            int version = ++_loadVersion;

            AdRequest adRequest = new AdRequest();
            NativeAdOptions options = new NativeAdOptions
            {
                AdChoicesPlacement = AdChoicesPlacement.TopRightCorner,
                MediaAspectRatio = MediaAspectRatio.Any
            };

            Debug.Log("Đang tải Native Overlay Ad...");

            string adUnitId = owner.GetAdUnitId(GoogleAdFormat.Native);
            int requestId = ++_requestSequence;
            LogRequest(requestId, "initial", "started");
            float requestedAt = owner.NoteLoadStarted(GoogleAdFormat.Native);
            NativeOverlayAd.Load(adUnitId, adRequest, options, (NativeOverlayAd ad, LoadAdError error) =>
            {
                // QUAN TRỌNG: Callback này ban đầu chạy ở Background Thread.
                // Bọc nó trong ExecuteInUpdate để đưa về Main Thread của Unity.
                owner.RunOnMainThread(() =>
                {
                    if (version != _loadVersion)
                    {
                        ad?.Destroy();
                        LogRequest(requestId, "initial", "discarded (stale callback)");
                        return;
                    }

                    _isAdLoading = false;

                    if (error != null)
                    {
                        ad?.Destroy();
                        LogRequest(requestId, "initial", "failed: " + error.GetMessage());
                        Debug.LogWarning("Tải Native Overlay Ad thất bại: " + error.GetMessage());
                        owner.LogLoadFailed(GoogleAdFormat.Native, error, requestedAt);
                        _nextPreloadRetryAt = Time.realtimeSinceStartup + 15f;
                        return;
                    }
                    if (ad == null)
                    {
                        LogRequest(requestId, "initial", "failed: returned null ad");
                        owner.LogLoadFailed(GoogleAdFormat.Native, null, requestedAt);
                        _nextPreloadRetryAt = Time.realtimeSinceStartup + 15f;
                        return;
                    }

                    _nativeOverlayAdBanner = ad;
                    _isAdLoaded = true;
                    RegisterEvents(ad);
                    LogRequest(requestId, "initial", "succeeded");
                    owner.LogLoadSuccess(GoogleAdFormat.Native, requestedAt, ad.GetResponseInfo());
                    Debug.Log("Tải Native Overlay Ad thành công!");

                    if (_desiredVisible && CanShowNativeBanner)
                        RenderAdsNativeBanner();

                    // Nếu có truyền vào hàm RenderAds ngay sau khi Load, 
                    // thì nó cũng sẽ được chạy an toàn trên Main Thread.
                    InvokeLoadedCallbacks();
                });
            });
        }

        private void InvokeLoadedCallbacks()
        {
            Action callbacks = _onAdLoaded;
            _onAdLoaded = null;
            callbacks?.Invoke();
        }

        private void StartAutoReloadCycleBanner()
        {
            _isAutoReloadActive = true;
            _renderWhenPreloadCompletes = false;
            _nextAutoReloadAt =
                Time.realtimeSinceStartup +
                owner.Settings.NativeOverlayAutoReloadIntervalSeconds;
            PreloadNextAd();
        }

        private void PreloadNextAd()
        {
            if (_isPreloadingAd || _preloadedNativeOverlayAd != null) return;

            _isPreloadingAd = true;

            AdRequest adRequest = new AdRequest();
            NativeAdOptions options = new NativeAdOptions
            {
                AdChoicesPlacement = AdChoicesPlacement.TopRightCorner,
                MediaAspectRatio = MediaAspectRatio.Any
            };
            int version = _loadVersion;
            string adUnitId = owner.GetAdUnitId(GoogleAdFormat.Native);
            int requestId = ++_requestSequence;
            LogRequest(requestId, "preload", "started");
            float requestedAt = owner.NoteLoadStarted(GoogleAdFormat.Native);
            NativeOverlayAd.Load(adUnitId, adRequest, options, (NativeOverlayAd ad, LoadAdError error) =>
            {
                owner.RunOnMainThread(() =>
                {
                    if (version != _loadVersion)
                    {
                        ad?.Destroy();
                        LogRequest(requestId, "preload", "discarded (stale callback)");
                        return;
                    }

                    _isPreloadingAd = false;

                    if (!_isAutoReloadActive)
                    {
                        ad?.Destroy();
                        LogRequest(requestId, "preload", "discarded (auto reload stopped)");
                        return;
                    }

                    if (error != null)
                    {
                        ad?.Destroy();
                        LogRequest(requestId, "preload", "failed: " + error.GetMessage());
                        Debug.LogWarning("Preload Native Overlay Ad thất bại: " + error.GetMessage());
                        owner.LogLoadFailed(GoogleAdFormat.Native, error, requestedAt);
                        owner.LogShowFailed(GoogleAdFormat.Native, "preload", "load_failed", error);
                        _nextPreloadRetryAt =
                            Time.realtimeSinceStartup + 15f;
                        return;
                    }

                    if (ad == null)
                    {
                        LogRequest(requestId, "preload", "failed: returned null ad");
                        owner.LogLoadFailed(GoogleAdFormat.Native, null, requestedAt);
                        _nextPreloadRetryAt = Time.realtimeSinceStartup + 15f;
                        owner.LogShowFailed(GoogleAdFormat.Native, "preload", "load_failed");
                        return;
                    }

                    _preloadedNativeOverlayAd = ad;
                    RegisterEvents(ad);
                    LogRequest(requestId, "preload", "succeeded");
                    owner.LogLoadSuccess(GoogleAdFormat.Native, requestedAt, ad.GetResponseInfo());
                    Debug.Log("Preload Native Overlay Ad thành công!");

                    if (_renderWhenPreloadCompletes)
                    {
                        RenderPreloadedAd();
                    }
                });
            });
        }
        private void RenderPreloadedAd()
        {
            if (_renderAfterReload == null) return;

            if (_preloadedNativeOverlayAd == null)
            {
                _renderWhenPreloadCompletes = true;

                float now = Time.realtimeSinceStartup;
                if (now < _nextPreloadRetryAt)
                {
                    _nextAutoReloadAt = _nextPreloadRetryAt;
                    return;
                }

                PreloadNextAd();
                _nextAutoReloadAt =
                    now + 1f;
                return;
            }

            _renderWhenPreloadCompletes = false;

            // Remove the old view before submitting the replacement to the SDK.
            // Do not leave a second visible ad waiting on a delayed tween.
            NativeOverlayAd previousAd = _nativeOverlayAdBanner;
            _renderedBannerAd = null;
            if (previousAd != null)
                HideAndDestroyAd(previousAd);
            _nativeOverlayAdBanner = _preloadedNativeOverlayAd;
            _preloadedNativeOverlayAd = null;
            _isAdLoaded = true;

            _nextAutoReloadAt =
                Time.realtimeSinceStartup +
                owner.Settings.NativeOverlayAutoReloadIntervalSeconds;

            _renderAfterReload.Invoke();
        }

        private static void HideAndDestroyAd(NativeOverlayAd ad)
        {
            try
            {
                ad.Hide();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GoogleAds] Failed to hide previous native ad:\n" + e);
            }
            finally
            {
                try
                {
                    ad.Destroy();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[GoogleAds] Failed to destroy previous native ad:\n" + e);
                }
            }
        }
        public static readonly int baseHeight = 68;

        /// Offroad Racing: height of the native banner on screen in pixels, 0 when none is shown.
        /// The race HUD keeps this much room at the bottom so the banner never covers the driving controls.
        public float BannerHeightPixels
        {
            get
            {
                if (!_desiredVisible || _renderedBannerAd == null) return 0f;
                try { return _renderedBannerAd.GetTemplateHeightInPixels(); }
                catch (Exception) { return 0f; }
            }
        }

        public void RenderAdsNativeBanner(Action onDisplayed = null)
        {
            if (!CanShowNativeBanner)
                return;

            _desiredVisible = true;
            _activePlacement = "native_fake_banner";

            if (!_isAdLoaded || _nativeOverlayAdBanner == null)
            {
                Debug.LogWarning("Quảng cáo banner chưa sẵn sàng. Đang tiến hành tải...");
                LoadAd(() =>
                {
                    if (!CanShowNativeBanner || !_desiredVisible)
                    {
                        return;
                    }

                    RenderAdsNativeBanner(onDisplayed);
                });
                return;
            }

            if (ReferenceEquals(_renderedBannerAd, _nativeOverlayAdBanner))
            {
                // A new popup only needs its padding callback. Re-rendering the
                // same ad can create an orphan Android view and resets refresh.
                onDisplayed?.Invoke();
                return;
            }
            int adWidthDp = Display.main.systemWidth;
            int sysHeight = Display.main.systemHeight;
            float ratioY = sysHeight / Screen.height;
            float scale = MobileAds.Utils.GetDeviceScale();
            if (scale <= 0) scale = 1f;
            Debug.Log(scale);
            
            int adHeightDp = Mathf.RoundToInt(baseHeight * scale);
            if (!owner.Settings.NativeBannerPortrait)
            {
                adWidthDp = Display.main.systemHeight;
            }
            AdSize dynamicAdSize = new AdSize(adWidthDp, adHeightDp);


            NativeTemplateStyle style = new NativeTemplateStyle()
            {
                TemplateId = NativeTemplateId.Small,
                MainBackgroundColor = Color.white
            };
            
            if (!_desiredVisible ||
                !CanShowNativeBanner ||
                _nativeOverlayAdBanner == null) return;

            try
            {
                _renderedBannerAd = _nativeOverlayAdBanner;
                _nativeOverlayAdBanner.RenderTemplate(
                    style,
                    dynamicAdSize,
                    AdPosition.Bottom
                );

                _nativeOverlayAdBanner.Show();
            }
            catch (Exception e)
            {
                // The SDK may already have queued a view. Retire this ad instead
                // of rendering it again, then retry with a fresh load.
                Destroy();
                _desiredVisible = CanShowNativeBanner;
                _nextPreloadRetryAt = Time.realtimeSinceStartup + 15f;
                Debug.LogWarning(
                    "[GoogleAds] Native fake banner render failed:\n" + e
                );
                owner.LogShowFailed(
                      GoogleAdFormat.Native, _activePlacement, "Native fake banner render failed");
                return;
            }
            _renderAfterReload = () => RenderAdsNativeBanner();
            StartAutoReloadCycleBanner();
            onDisplayed?.Invoke();
            onFakeBannerDisplayed?.Invoke();

        }

        private void LogRequest(int requestId, string requestType, string status)
        {
            Debug.Log(
                $"[GoogleAds][NativeOverlay][Request #{requestId}] " +
                $"type={requestType}, status={status}, " +
                $"time={Time.realtimeSinceStartup:F1}s, " +
                $"loadVersion={_loadVersion}, visible={_desiredVisible}, " +
                $"autoReload={_isAutoReloadActive}"
            );
        }

        public void HideBannerAd()
        {
            Destroy();
            Debug.Log("[ADS] Destroy banner Native");
        }

        public void DestroyAd()
        {
            Destroy();
        }

        public void Destroy()
        {
            ++_loadVersion;
            _desiredVisible = false;
            _isAutoReloadActive = false;
            _isAdLoading = false;
            _isPreloadingAd = false;
            _renderWhenPreloadCompletes = false;
            _renderAfterReload = null;
            _onAdLoaded = null;
            var currentAd = _nativeOverlayAdBanner;
            var preloadedAd = _preloadedNativeOverlayAd;
            _nativeOverlayAdBanner = null;
            _preloadedNativeOverlayAd = null;
            _renderedBannerAd = null;
            _isAdLoaded = false;

            if (currentAd != null) HideAndDestroyAd(currentAd);
            if (preloadedAd != null && !ReferenceEquals(preloadedAd, currentAd))
                HideAndDestroyAd(preloadedAd);
        }

        /// <summary>
        /// Render NativeOverlayAd tại đúng vị trí + kích thước của rectTransform truyền vào.
        /// </summary>
        /// <param name="ad">NativeOverlayAd đã load xong (khác null).</param>
        /// <param name="rectTransform">RectTransform xác định vùng hiển thị mong muốn.</param>
        /// <param name="style">Style dùng để render template (màu nền, font, CTA...).</param>
        public bool RenderAds(NativeOverlayAd ad, RectTransform rectTransform, NativeTemplateStyle style, float scaleAd = 1)
        {
            if (ad == null)
            {
                Debug.LogWarning("RenderAds: NativeOverlayAd đang null (chưa load xong?).");
                return false;
            }

            if (rectTransform == null)
            {
                Debug.LogWarning("RenderAds: rectTransform truyền vào đang null.");
                return false;
            }
            if (style == null)
                return false;

            try
            {
                var pos = CalculatePositonRelativeToScreen(rectTransform);
                AdSize adSize = CalculateSizeRelativeToScreen(
                    rectTransform,
                    scaleAd
                );

                ad.RenderTemplate(style, adSize, pos.x, pos.y);
                ad.Show();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    "[GoogleAds] Native rect render failed:\n" + e
                );
                return false;
            }
        }

        private void RegisterEvents(NativeOverlayAd target)
        {
            target.OnAdImpressionRecorded += () =>
            {
                owner.RunOnMainThread(() => owner.LogShowSuccess(
                    GoogleAdFormat.Native,
                    _activePlacement,
                    target.GetResponseInfo()
                ));
            };

            target.OnAdPaid += value =>
            {
                owner.RunOnMainThread(() => owner.RaisePaid(
                    GoogleAdFormat.Native,
                    value,
                    target.GetResponseInfo()
                ));
            };
        }

        private AdSize CalculateSizeRelativeToScreen(
            RectTransform targetRect,
            float scaleAd = 1f)
        {
            Canvas canvas = targetRect.GetComponentInParent<Canvas>();
            float scaleFactor = canvas != null ? canvas.scaleFactor : 1f;
            float deviceScale = MobileAds.Utils.GetDeviceScale();

            if (deviceScale <= 0f)
                deviceScale = 1f;

            float safeAdScale = Mathf.Max(0.01f, scaleAd);

            int widthDp = Mathf.Max(1, Mathf.RoundToInt(
                targetRect.rect.width * scaleFactor * safeAdScale /
                deviceScale));

            int heightDp = Mathf.Max(1, Mathf.RoundToInt(
                targetRect.rect.height * scaleFactor * safeAdScale /
                deviceScale));

            return new AdSize(widthDp, heightDp);
        }
        private (int x, int y) CalculatePositonRelativeToScreen(RectTransform rectTransform)
        {
            // 1) Lấy 4 góc của RectTransform trong world space.
            // corners[0] = dưới-trái, [1] = trên-trái, [2] = trên-phải, [3] = dưới-phải
            Vector3[] corners = new Vector3[4];
            rectTransform.GetWorldCorners(corners);

            // Camera dùng để quy đổi world -> screen, tuỳ Render Mode của Canvas cha
            Canvas canvas = rectTransform.GetComponentInParent<Canvas>();
            Camera cam = null;
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                cam = canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
            }

            // 2) Quy đổi sang toạ độ màn hình Unity (đơn vị pixel thật, gốc DƯỚI-TRÁI)
            Vector2 screenTopLeft = RectTransformUtility.WorldToScreenPoint(cam, corners[1]);
            // Native ad dùng gốc TRÊN-TRÁI -> đảo trục Y
            float xPixels = screenTopLeft.x;
            float yPixels = Screen.height - screenTopLeft.y;

            // 3) Quy đổi pixel thật -> density-independent pixel (dp) mà AdMob SDK yêu cầu
            float scale = MobileAds.Utils.GetDeviceScale();
            if (scale <= 0f) scale = 1f;

            int x = Mathf.RoundToInt(xPixels / scale);
            int y = Mathf.RoundToInt(yPixels / scale);
            return (x, y);
        }
    }
}
