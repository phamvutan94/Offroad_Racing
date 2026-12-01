using System;
using System.Collections.Generic;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace Core.Services.Google.Ads
{
    // SDK adapters own their event closures so a late paid/reward callback still
    // belongs to the ad that was shown, even after a config change or new load.
    internal sealed class WaterfallAd
    {
        internal Func<bool> CanShow;
        internal Action Destroy;
        internal Action<Action<Reward>> Show;
        internal Action<string> SetVerification;
        internal ResponseInfo Response;
        internal Action Opened, Closed, Impression;
        internal Action<AdError> Failed;
        internal Action<AdValue> Paid;
    }

    internal sealed class GoogleWaterfallController
    {
        private enum State { Empty, Loading, Ready, NoFill, Error }
        private enum RequestReason { Initial, Retry, Tier1Filled, Tier1Expired, LowerExpired, AfterDeferredRefresh, ShowRequest }
        private sealed class PendingShow
        {
            internal string Placement, Verification;
            internal Action<Reward> Reward;
        }
        private sealed class Slot
        {
            internal State State;
            internal WaterfallAd Ad;
            internal float LoadedAt;
            internal int Version;
            internal int RequestCount;
            internal bool RefreshPending;
        }

        private readonly GoogleAdsService owner;
        private readonly GoogleAdFormat format;
        private readonly string prefix;
        private readonly Action<string, Action<WaterfallAd, LoadAdError>> load;
        private readonly Slot[] slots = { new Slot(), new Slot(), new Slot(), new Slot() };
        private readonly List<Action<bool>> callbacks = new List<Action<bool>>();
        private GoogleWaterfallConfig config;
        private bool started, exhausted, showing, refreshLowerPending;
        private int retryCount, cycle, dispatchDepth;
        private float nextRetryAt, cycleStartedAt;
        private string verification;
        private ResponseInfo shownResponse;
        private Action cancelShow;
        private PendingShow pendingShow;

        internal event Action Loaded, Opened, Closed;
        internal event Action<LoadAdError> LoadFailed;
        internal event Action<AdError> ShowFailed;
        internal bool Enabled => config != null;
        internal bool IsLoading => Array.Exists(slots, slot => slot.State == State.Loading);
        internal bool IsReady => ReadyIndex() >= 0;
        internal ResponseInfo Response
        {
            get { int index = ReadyIndex(); return showing ? shownResponse : index >= 0 ? slots[index].Ad.Response : null; }
        }

        internal GoogleWaterfallController(GoogleAdsService owner, GoogleAdFormat format,
            Action<string, Action<WaterfallAd, LoadAdError>> load)
        {
            this.owner = owner; this.format = format; this.load = load;
            prefix = format == GoogleAdFormat.Inter ? "inter" : "reward";
            Debug.Log($"[GoogleAds][Waterfall][{prefix}] Created; waiting for configuration.");
        }

        internal bool Matches(GoogleWaterfallConfig value) => config == null ? value == null : config.SameAs(value);
        internal void Configure(GoogleWaterfallConfig value)
        {
            Destroy();
            config = value;
            if (config == null)
            {
                Debug.Log($"[GoogleAds][Waterfall][{prefix}] Disabled; using Normal ads.");
                return;
            }
            Debug.Log($"[GoogleAds][Waterfall][{prefix}] Initialized | config_version={config.Version}" +
                $" | retry_interval={config.RetryInterval}s | max_retries={config.MaxRetries}" +
                $" | units_1_to_4={string.Join(", ", config.Units)}");
        }

        private bool Ready(int i) => slots[i].State == State.Ready && slots[i].Ad != null &&
            Time.realtimeSinceStartup - slots[i].LoadedAt < 55f * 60f && slots[i].Ad.CanShow();

        private int ReadyIndex()
        {
            if (!Enabled || showing || pendingShow != null) return -1;
            for (int i = 0; i < 4; i++) if (Ready(i)) return i;
            return -1;
        }

        internal void Tick()
        {
            if (!Enabled || showing || !owner.IsEnabled(format) || !owner.IsInitialized ||
                !Application.isFocused || Application.internetReachability == NetworkReachability.NotReachable ||
                !ConsentInformation.CanRequestAds()) return;
            if (pendingShow != null)
            {
                TryShowPending();
                if (pendingShow != null && slots[3].State != State.Loading && !Ready(3)) ReloadMissingSlots();
                return;
            }
            if (!started)
            {
                started = true;
                BeginCycle();
                Debug.Log($"[GoogleAds][Waterfall][{prefix}] Initial preload started for all 4 tiers.");
                Dispatch(() => { for (int i = 0; i < 4; i++) LoadSlot(i, RequestReason.Initial); });
                return;
            }
            for (int i = 1; i < 4; i++)
            {
                if (slots[i].State != State.Ready || Ready(i)) continue;
                slots[i].Ad?.Destroy(); slots[i].Ad = null; slots[i].State = State.Empty;
                if (Ready(0)) LoadSlot(i, RequestReason.LowerExpired);
            }
            if (slots[0].State == State.Ready && !Ready(0))
            {
                BeginCycle();
                LoadSlot(0, RequestReason.Tier1Expired);
                return;
            }
            if (Ready(0))
            {
                return;
            }
            if (slots[0].State == State.Loading || exhausted || Time.realtimeSinceStartup < nextRetryAt) return;
            if (retryCount >= config.MaxRetries)
            {
                exhausted = true;
                Log("tier1_exhausted");
                return;
            }
            retryCount++;
            nextRetryAt = float.PositiveInfinity;
            Dispatch(() =>
            {
                // One round/counter/timer, controlled exclusively by tier 1.
                for (int i = 0; i < 4; i++)
                    if (slots[i].State == State.NoFill || slots[i].State == State.Empty || slots[i].State == State.Error)
                        LoadSlot(i, RequestReason.Retry);
            });
        }

        private void BeginCycle()
        {
            cycle++; retryCount = 0; exhausted = false;
            cycleStartedAt = Time.realtimeSinceStartup;
            nextRetryAt = float.PositiveInfinity;
        }

        internal void Load(Action<bool> callback)
        {
            if (!Enabled || !owner.IsEnabled(format)) { callback?.Invoke(false); return; }
            if (IsReady) { callback?.Invoke(true); return; }
            if (exhausted) { callback?.Invoke(false); return; }
            if (callback != null) callbacks.Add(callback);
            owner.EnsureInitialized(ok => { if (ok) Tick(); else Flush(false); });
        }

        private void Dispatch(Action action)
        {
            dispatchDepth++;
            try { action(); }
            finally
            {
                dispatchDepth--;
                if (dispatchDepth == 0 && refreshLowerPending)
                {
                    refreshLowerPending = false;
                    for (int i = 1; i < 4; i++) LoadSlot(i, RequestReason.Tier1Filled);
                }
            }
        }

        private void LoadSlot(int index, RequestReason reason)
        {
            var slot = slots[index];
            if (slot.State == State.Loading) { slot.RefreshPending = true; return; }
            slot.Ad?.Destroy(); slot.Ad = null;
            slot.State = State.Loading;
            int version = ++slot.Version;
            int requestNumber = ++slot.RequestCount;
            Debug.Log($"[GoogleAds][Waterfall][{prefix}] Load request | tier={index + 1} | load_count={requestNumber}");
            owner.LogWaterfallEvent($"{prefix}_tier_{index + 1}_load");
            float requestedAt = owner.NoteLoadStarted(format);
            try
            {
                load(config.Units[index], (ad, error) => owner.RunOnMainThread(() =>
                {
                    if (!Enabled || slot.Version != version) { ad?.Destroy(); return; }
                    if (slot.RefreshPending)
                    {
                        // This request predates tier 1's success. Refresh it once,
                        // without advertising its obsolete result as ready.
                        slot.RefreshPending = false; slot.State = State.Empty;
                        ad?.Destroy(); LoadSlot(index, RequestReason.AfterDeferredRefresh); return;
                    }
                    if (ad == null || error != null)
                    {
                        ad?.Destroy();
                        slot.State = IsNoFill(error) ? State.NoFill : State.Error;
                        Log("tier_load_failed", index, error);
                        owner.LogLoadFailed(format, error, requestedAt, index + 1);
                        if (index == 0) nextRetryAt = Time.realtimeSinceStartup + config.RetryInterval;
                    }
                    else
                    {
                        slot.Ad = ad; slot.State = State.Ready; slot.LoadedAt = Time.realtimeSinceStartup;
                        Debug.Log($"[GoogleAds][Waterfall][{prefix}] Load succeeded | tier={index + 1}");
                        owner.LogWaterfallEvent($"{prefix}_tier_{index + 1}_loaded");
                        owner.LogLoadSuccess(format, requestedAt, ad.Response, index + 1);
                        if (index == 0)
                        {
                            nextRetryAt = float.PositiveInfinity;
                            Log("tier1_filled");
                            // No parameters: retry count is encoded in the event name.
                            owner.LogWaterfallEvent(prefix + "_tier1_filled_retry_" + retryCount);
                            if (reason != RequestReason.Initial && reason != RequestReason.ShowRequest && pendingShow == null)
                                refreshLowerPending = true;
                        }
                        if (index == 3) TryShowPending();
                        Loaded?.Invoke();
                        Flush(true);
                    }
                    if (!Enabled || slot.Version != version) return;
                    if (index == 3 && pendingShow != null && slot.State != State.Ready)
                        FailPendingShow("tier4_load_failed", error);
                    Dispatch(() => { });
                    if (!showing && pendingShow == null && !IsLoading && !IsReady) { LoadFailed?.Invoke(error); Flush(false); }
                }));
            }
            catch (Exception exception)
            {
                slot.State = State.Error;
                if (index == 0) nextRetryAt = Time.realtimeSinceStartup + config.RetryInterval;
                Debug.LogException(exception);
                if (index == 3) FailPendingShow("tier4_load_exception");
                if (!showing && pendingShow == null && !IsLoading && !IsReady) Flush(false);
            }
        }

        private static bool IsNoFill(LoadAdError error)
        {
            if (error == null) return false;
            return (error.GetDomain() == "com.google.android.gms.ads" && error.GetCode() == 3) ||
                (error.GetDomain() == "com.google.admob" && error.GetCode() == 1);
        }

        internal bool SetVerification(string data) { verification = data; return IsReady; }

        internal bool Show(string placement, Action<Reward> reward = null)
        {
            if (!Enabled || !owner.IsEnabled(format))
            {
                owner.LogShowFailed(format, placement, "disabled"); return false;
            }
            if (showing || pendingShow != null)
            {
                owner.LogShowFailed(format, placement, "fullscreen_busy"); return false;
            }
            int index = ReadyIndex();
            if (index < 0 && (!Application.isFocused ||
                Application.internetReachability == NetworkReachability.NotReachable || !ConsentInformation.CanRequestAds()))
            {
                owner.LogShowFailed(format, placement, "cannot_request_ads"); return false;
            }
            if (!owner.TryReserveFullScreen()) { owner.LogShowFailed(format, placement, "fullscreen_busy"); return false; }
            if (index >= 0) return ShowSlot(index, placement, reward);

            var request = new PendingShow { Placement = placement, Reward = reward, Verification = verification };
            verification = null;
            pendingShow = request;
            Debug.Log($"[GoogleAds][Waterfall][{prefix}] Show waiting for tier 4 | placement={placement}");
            owner.EnsureInitialized(ok =>
            {
                if (!ReferenceEquals(pendingShow, request)) return;
                if (!ok) { FailPendingShow("initialization_failed"); return; }
                ReloadMissingSlots();
            });
            // True means the show request was accepted; completion is reported by events.
            return true;
        }

        private void ReloadMissingSlots()
        {
            if (!Enabled || !owner.IsEnabled(format) || !owner.IsInitialized ||
                !Application.isFocused || Application.internetReachability == NetworkReachability.NotReachable ||
                !ConsentInformation.CanRequestAds()) return;
            started = true;
            if (!Ready(0) && slots[0].State != State.Loading) BeginCycle();
            Dispatch(() =>
            {
                for (int i = 0; i < 4 && Enabled; i++)
                    if (slots[i].State != State.Loading && !Ready(i))
                        LoadSlot(i, RequestReason.ShowRequest);
            });
        }

        private void TryShowPending()
        {
            if (pendingShow == null || !Ready(3) || !Application.isFocused) return;
            var request = pendingShow;
            pendingShow = null;
            verification = request.Verification;
            if (!owner.IsEnabled(format) || !ConsentInformation.CanRequestAds())
            {
                verification = null;
                owner.ReleaseFullScreen();
                owner.LogShowFailed(format, request.Placement, "show_cancelled");
                ShowFailed?.Invoke(null);
                return;
            }
            if (!ShowSlot(3, request.Placement, request.Reward, false)) ShowFailed?.Invoke(null);
        }

        private void FailPendingShow(string reason, AdError error = null)
        {
            if (pendingShow == null) return;
            var request = pendingShow;
            pendingShow = null;
            owner.ReleaseFullScreen();
            owner.LogShowFailed(format, request.Placement, reason, error);
            ShowFailed?.Invoke(error);
        }

        private bool ShowSlot(int index, string placement, Action<Reward> reward, bool reloadMissing = true)
        {
            var slot = slots[index];
            var ad = slot.Ad;
            slot.Ad = null; slot.State = State.Empty;
            showing = true; shownResponse = ad.Response;
            string unit = config.Units[index], configVersion = config.Version;
            bool finished = false, impressionLogged = false, rewarded = false;
            cancelShow = () => { finished = true; showing = false; ad.Destroy(); owner.ReleaseFullScreen(); };
            // Capture metadata, never look up mutable current config in ad callbacks.
            ad.Paid = value => owner.RunOnMainThread(() => owner.RaisePaid(format, value, ad.Response));
            ad.Impression = () => owner.RunOnMainThread(() =>
            {
                if (impressionLogged) return;
                impressionLogged = true;
                owner.LogWaterfallEvent(prefix + "_tier_impression_" + (index + 1),
                    new AnalyticsParam("tier", index + 1), new AnalyticsParam("placement", placement),
                    new AnalyticsParam("ad_unit_id", unit), new AnalyticsParam("config_version", configVersion));
            });
            ad.Opened = () => owner.RunOnMainThread(() =>
            {
                owner.OnFullScreenOpened(); owner.LogShowSuccess(format, placement, ad.Response); Opened?.Invoke();
            });
            Action<AdError> finish = error => owner.RunOnMainThread(() =>
            {
                if (finished) return;
                finished = true; showing = false; cancelShow = null;
                owner.ReleaseFullScreen();
                try
                {
                    if (error == null) Closed?.Invoke();
                    else { owner.LogShowFailed(format, placement, "sdk_failed_to_open", error); ShowFailed?.Invoke(error); }
                }
                finally
                {
                    ad.Destroy();
                    ReloadMissingSlots();
                }
            });
            ad.Closed = () => finish(null);
            ad.Failed = error => finish(error);
            try
            {
                if (verification != null) ad.SetVerification?.Invoke(verification);
                verification = null;
                ad.Show(value => owner.RunOnMainThread(() =>
                {
                    if (rewarded) return;
                    rewarded = true;
                    reward?.Invoke(value); // Do not gate on closed/config: rewards may arrive after close.
                }));
                if (reloadMissing) ReloadMissingSlots();
                return true;
            }
            catch (Exception exception)
            {
                finished = true; showing = false; cancelShow = null;
                owner.ReleaseFullScreen(); ad.Destroy();
                owner.LogShowFailed(format, placement, "exception");
                Debug.LogException(exception);
                ReloadMissingSlots();
                return false;
            }
        }

        private void Log(string name, int index = 0, LoadAdError error = null)
        {
            owner.LogWaterfallEvent(prefix + "_" + name + "_" + (index + 1),
                new AnalyticsParam("tier", index + 1), new AnalyticsParam("retry_count", retryCount),
                new AnalyticsParam("cycle_id", cycle), new AnalyticsParam("config_version", config.Version),
                new AnalyticsParam("elapsed_ms", (int)((Time.realtimeSinceStartup - cycleStartedAt) * 1000)),
                new AnalyticsParam("reason", error == null ? "" : IsNoFill(error) ? "no_fill" : "load_error"),
                new AnalyticsParam("error_code", error?.GetCode() ?? 0),
                new AnalyticsParam("error_domain", error?.GetDomain() ?? ""));
        }

        private void Flush(bool success)
        {
            var pending = callbacks.ToArray(); callbacks.Clear();
            foreach (var callback in pending) callback(success);
        }

        internal void Destroy()
        {
            cancelShow?.Invoke(); cancelShow = null;
            config = null; started = false; exhausted = false; refreshLowerPending = false;
            foreach (var slot in slots)
            {
                slot.Version++; slot.RefreshPending = false;
                slot.Ad?.Destroy(); slot.Ad = null; slot.State = State.Empty;
            }
            verification = null;
            FailPendingShow("cancelled");
            Flush(false);
        }
    }
}
