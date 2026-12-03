using System;
using System.Collections.Generic;
using System.Globalization;
using Core.Services.Google;
using Core.Services.Google.Ads;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// The game's ad calls on top of Core's GoogleAdsService (ported from Ant Colony). Lives in the Boot scene and
    /// stays for the whole session; the static methods are what the game calls. Placements name each spot in the
    /// analytics events Core sends (adShowSuccess_rewarded_race_x2 ...).
    /// Ads are requested only after the consent step (UMP). No ads at all during the tutorial.
    /// </summary>
    public sealed class GameAds : MonoBehaviour
    {
        // rewarded placements
        public const string RewardRaceX2 = "race_x2", RewardChestSkip = "chest_skip", RewardDailyX2 = "daily_x2", RewardShopGems = "shop_free_gems";
        // interstitial placements
        public const string InterRaceEnd = "race_end", InterRaceRestart = "race_restart";

        [SerializeField] private GoogleAdsSettings settings;

        [Header("Interstitial defaults (overridden by Remote Config 'Remote_config')")]
        [Tooltip("Races the player must have finished before the first interstitial")]
        [SerializeField] private int interStartRace = 1;
        [Tooltip("An interstitial that never opens stops blocking the game after this many seconds")]
        [SerializeField] private float interOpenTimeout = 5f;

        private const string InterStartKey = "inter_start_race", InterOnPlayKey = "inter_on_play";

        private static GameAds instance;
        private GoogleAdsService ads;
        private volatile bool consentAnswered; // set by consent callbacks, which may run off the main thread
        private Action<bool> rewardDone;
        private bool rewardEarned, rewardOpened;
        private string rewardPlacement;
        private Action interDone;
        private bool interOpened;
        private float interAskedAt, interTimeScale = 1f;
        private bool bannerShown;
        private string bannerScene;

        /// Editor test only: pretend a banner of this many pixels is on screen (native ads do not load in the Editor).
        public static float DebugFakeBannerPixels;

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);

            ads = new GoogleAdsService(settings, GoogleServicesManager.Instance?.Analytics);
            ads.Rewarded.OnOpened += () => rewardOpened = true;
            ads.Rewarded.OnClosed += FinishReward;
            ads.Rewarded.OnShowFailed += error => FinishReward();
            ads.Interstitial.OnOpened += () => interOpened = true;
            ads.Interstitial.OnClosed += FinishInter;
            ads.Interstitial.OnShowFailed += error => FinishInter();
            // the banner belongs to the race it was shown in: any other scene hides it
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (bannerScene != null && scene.name != bannerScene) HideBanner();
            };

            ConsentInformation.Update(new ConsentRequestParameters(), updateError =>
            {
                if (updateError != null) Debug.LogWarning("[GameAds] Consent update failed: " + updateError.Message);
                // consent already allows ads: no need to wait for the form (it never calls back in the editor)
                if (ConsentInformation.CanRequestAds()) consentAnswered = true;
                ConsentForm.LoadAndShowConsentFormIfRequired(formError =>
                {
                    if (formError != null) Debug.LogWarning("[GameAds] Consent form failed: " + formError.Message);
                    consentAnswered = true;
                });
            });
        }

        private void Update()
        {
            if (consentAnswered)
            {
                consentAnswered = false;
                ads.Initialize();
            }
            ads.Tick(); // Core's ad service has no update of its own
            CheckInterTimeout();
        }

        // ---- rewarded ----

        public static bool RewardedReady => instance != null && instance.ads.Rewarded.IsReady;

        /// Plays a rewarded ad; done(true) only when it was watched to the reward. done(false) at once when no ad.
        public static void ShowRewarded(string placement, Action<bool> done)
        {
            if (instance == null) { ShowNoAd(placement); done(false); return; }
            if (instance.rewardDone != null) { done(false); return; } // already showing one: this tap is ignored
            instance.rewardDone = done;
            instance.rewardPlacement = placement;
            instance.rewardEarned = instance.rewardOpened = false;
            if (!instance.ads.Rewarded.Show(reward => instance.rewardEarned = true, placement)) instance.FinishReward();
        }

        private void FinishReward()
        {
            Action<bool> done = rewardDone;
            rewardDone = null;
            // never opened (none loaded, or the SDK refused it): the player is told, not left with a dead button
            if (done != null && !rewardOpened && !rewardEarned) ShowNoAd(rewardPlacement);
            done?.Invoke(rewardEarned);
        }

        /// The "No ad available" message, for a rewarded ad that cannot open. Logs what Android says about the app,
        /// which tells why the SDK refused one that was loaded.
        public static void ShowNoAd(string placement)
        {
            Debug.LogWarning($"[GameAds] Rewarded did not open | placement={placement} | {AppForeground.Describe()}");
            AdToast.Show(instance != null && instance.settings != null ? instance.settings.NoAdToast : null);
        }

        // ---- interstitial ----

        /// Shows an interstitial when one is due, then calls then (at once when none is shown).
        public static void ShowInterstitial(string placement, Action then)
        {
            GameAds a = instance;
            if (a == null || !a.InterDue()) { then(); return; }
            a.interDone = then;
            a.interOpened = false;
            a.interAskedAt = Time.realtimeSinceStartup;
            a.interTimeScale = Time.timeScale;
            // the cooldown (after an interstitial or a rewarded ad) is Core's: Show refuses while it runs
            if (!a.ads.Interstitial.Show(placement)) a.FinishInter();
        }

        /// The interstitial when the player taps PLAY to start a race. Off unless Remote Config "inter_on_play" is
        /// true (default false); with it off, then runs at once.
        public static void ShowInterstitialOnPlay(Action then)
        {
            if (ConfigBool(InterOnPlayKey, false)) ShowInterstitial("race_play", then);
            else then();
        }

        private bool InterDue() =>
            interDone == null && Tutorial.IsDone
            && GameSave.RacesPlayed >= (int)ConfigNumber(InterStartKey, interStartRace);

        private void CheckInterTimeout()
        {
            // the editor's placeholder may never report closing, so there the wait always ends
            if (interDone == null || (interOpened && !Application.isEditor)) return;
            if (Time.realtimeSinceStartup - interAskedAt < interOpenTimeout) return;
            ads.ReleaseFullScreen();
            if (Application.isEditor) Time.timeScale = interTimeScale;
            FinishInter();
        }

        private void FinishInter()
        {
            Action done = interDone;
            interDone = null;
            done?.Invoke();
        }

        // ---- banner (Core's native overlay at the bottom of the screen, races only) ----

        /// Shows the native banner for the current race. Not in the guided first race.
        public static void ShowBanner()
        {
            GameAds a = instance;
            if (a == null || !Tutorial.IsDone || RaceTutorial.Running) return;
            a.bannerScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            GoogleNativeOverlayService.CanShowNativeBanner = true;
            a.ads.NativeOverlay.RenderAdsNativeBanner(() => a.bannerShown = true);
        }

        public static void HideBanner()
        {
            GameAds a = instance;
            GoogleNativeOverlayService.CanShowNativeBanner = false;
            if (a == null) return;
            a.bannerShown = false;
            a.bannerScene = null;
            a.ads.NativeOverlay.HideBannerAd();
        }

        /// Screen pixels the banner covers at the bottom right now (0 when none is shown).
        public static float BannerPixels
        {
            get
            {
                if (instance == null || instance.bannerScene == null) return 0f;
                if (Application.isEditor && DebugFakeBannerPixels > 0f) return DebugFakeBannerPixels;
                return instance.bannerShown ? instance.ads.NativeOverlay.BannerHeightPixels : 0f;
            }
        }

        // ---- remote config ----

        /// A true/false inside the JSON parameter "Remote_config" (a JSON boolean; "true"/"false" text also works).
        private static bool ConfigBool(string key, bool fallback)
        {
            var values = GoogleServicesManager.Instance?.RemoteConfig?.GetJson<Dictionary<string, object>>("Remote_config");
            if (values == null || !values.TryGetValue(key, out object value) || value == null) return fallback;
            return bool.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out bool flag) ? flag : fallback;
        }

        /// A number inside the JSON parameter "Remote_config" (same layout as Ant Colony).
        private static double ConfigNumber(string key, double fallback)
        {
            var values = GoogleServicesManager.Instance?.RemoteConfig?.GetJson<Dictionary<string, object>>("Remote_config");
            return values != null && values.TryGetValue(key, out object value) && value != null
                && double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                ? number
                : fallback;
        }
    }
}
