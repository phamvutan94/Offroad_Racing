using Core.Services.Google;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaceUI
{
    /// <summary>
    /// The game's Firebase events, sent through Core's analytics (GoogleServicesManager). Safe to call when Firebase
    /// is not ready: the call is then dropped. Event and parameter names follow Firebase rules (a-z, 0-9, _; max 40).
    /// </summary>
    public static class GameAnalytics
    {
        // Editor / development builds print every event as "[Firebase event] ..." (FirebaseAnalyticsService.SendEvent)
        private static void Log(string name, params AnalyticsParam[] parameters) =>
            GoogleServicesManager.Instance?.Analytics?.LogEvent(name, parameters);

        // ---- race ----

        /// "tutorial", "time_attack", "event" (weekend event race) or "career".
        public static string RaceMode =>
            RaceTutorial.Running ? "tutorial" : TimeAttack.Active ? "time_attack" : WeekendEvent.RacePending ? "event" : "career";

        /// Track number from the race scene name (Race_Track_12 -> 12); 0 outside a race scene.
        public static int TrackNumber
        {
            get
            {
                string scene = SceneManager.GetActiveScene().name;
                int cut = scene.LastIndexOf('_');
                return scene.StartsWith("Race_Track_") && int.TryParse(scene.Substring(cut + 1), out int n) ? n : 0;
            }
        }

        public static void RaceStart(int laps)
        {
            int track = TrackNumber;
            Log("race_start", new AnalyticsParam("track", track), new AnalyticsParam("mode", RaceMode),
                new AnalyticsParam("car", GameSave.SelectedCar), new AnalyticsParam("laps", laps));
            // one row per track in the Events report (17 tracks x 2 events)
            if (track > 0) Log("track_" + track + "_start", new AnalyticsParam("mode", RaceMode));
        }

        /// place is 1-based (0 for a solo time attack run); seconds is the race time.
        public static void RaceFinish(int place, float seconds, int coins, int newStars, int crashes)
        {
            int track = TrackNumber;
            Log("race_finish", new AnalyticsParam("track", track), new AnalyticsParam("mode", RaceMode),
                new AnalyticsParam("car", GameSave.SelectedCar), new AnalyticsParam("place", place),
                new AnalyticsParam("race_time", Mathf.RoundToInt(seconds)), new AnalyticsParam("coins", coins),
                new AnalyticsParam("new_stars", newStars), new AnalyticsParam("crashes", crashes));
            if (track > 0) Log("track_" + track + "_finish", new AnalyticsParam("place", place), new AnalyticsParam("race_time", Mathf.RoundToInt(seconds)));
            if (coins > 0) EarnCoins(coins, "race");
        }

        /// The player left a race before the finish (pause menu): "quit" back to the garage or "restart".
        public static void RaceLeft(bool restart, int progressPercent, float seconds)
        {
            Log(restart ? "race_restart" : "race_quit", new AnalyticsParam("track", TrackNumber), new AnalyticsParam("mode", RaceMode),
                new AnalyticsParam("car", GameSave.SelectedCar), new AnalyticsParam("progress", progressPercent),
                new AnalyticsParam("race_time", Mathf.RoundToInt(seconds)));
        }

        // ---- tutorial ----

        /// stage "race" or "garage"; step counts from 1 inside the stage.
        public static void TutorialStep(string stage, int step, string name) =>
            Log("tutorial_step", new AnalyticsParam("stage", stage), new AnalyticsParam("step", step), new AnalyticsParam("step_name", name));

        public static void TutorialComplete() => Log("tutorial_complete");

        public static void TutorialSkip(string stage, int step) =>
            Log("tutorial_skip", new AnalyticsParam("stage", stage), new AnalyticsParam("step", step));

        // ---- economy ----

        /// currency: "coins" (garage) or "gems" (shop rare cars).
        public static void CarBuy(int car, int price, string currency = "coins")
        {
            Log("car_buy", new AnalyticsParam("car", car), new AnalyticsParam("price", price), new AnalyticsParam("currency", currency));
            if (currency == "gems") SpendGems(price, "car_" + car);
            else SpendCoins(price, "car_" + car);
        }

        public static void CarUpgrade(int car, string part, int level, int price)
        {
            Log("car_upgrade", new AnalyticsParam("car", car), new AnalyticsParam("part", part),
                new AnalyticsParam("level", level), new AnalyticsParam("price", price));
            SpendCoins(price, "upgrade_" + part);
        }

        public static void TrackUnlock(int track, int price)
        {
            Log("track_unlock", new AnalyticsParam("track", track), new AnalyticsParam("price", price));
            SpendCoins(price, "track_" + track);
        }

        // Firebase recommended events for currencies
        public static void EarnCoins(int amount, string source) =>
            Log("earn_virtual_currency", new AnalyticsParam("virtual_currency_name", "coins"),
                new AnalyticsParam("value", amount), new AnalyticsParam("source", source));

        public static void SpendCoins(int amount, string item) =>
            Log("spend_virtual_currency", new AnalyticsParam("virtual_currency_name", "coins"),
                new AnalyticsParam("value", amount), new AnalyticsParam("item_name", item));

        public static void EarnGems(int amount, string source) =>
            Log("earn_virtual_currency", new AnalyticsParam("virtual_currency_name", "gems"),
                new AnalyticsParam("value", amount), new AnalyticsParam("source", source));

        public static void SpendGems(int amount, string item) =>
            Log("spend_virtual_currency", new AnalyticsParam("virtual_currency_name", "gems"),
                new AnalyticsParam("value", amount), new AnalyticsParam("item_name", item));

        /// A real-money purchase completed (test purchases too, marked test=1).
        public static void Purchase(string productId, string price, bool test) =>
            Log("shop_purchase", new AnalyticsParam("product", productId), new AnalyticsParam("price", price),
                new AnalyticsParam("test", test ? 1 : 0));

        /// The store's purchase API was called (system purchase sheet); store_ready = products were fetched first.
        public static void PurchaseStart(string productId, bool storeReady) =>
            Log("shop_purchase_start", new AnalyticsParam("product", productId), new AnalyticsParam("store_ready", storeReady ? 1 : 0));

        public static void PurchaseFailed(string productId, string reason) =>
            Log("shop_purchase_failed", new AnalyticsParam("product", productId), new AnalyticsParam("reason", reason));

        // ---- rewarded ads ----

        /// The player tapped a "watch an ad" button; ready = an ad was loaded (else the button just shakes).
        public static void AdRewardClick(string placement, bool ready) =>
            Log("ad_reward_click", new AnalyticsParam("placement", placement), new AnalyticsParam("ready", ready ? 1 : 0));

        /// The ad closed; watched = played to the reward.
        public static void AdRewardResult(string placement, bool watched) =>
            Log("ad_reward_result", new AnalyticsParam("placement", placement), new AnalyticsParam("watched", watched ? 1 : 0));

        // ---- menus ----

        /// A garage screen or popup was opened: open_(feature) plus feature_open with the name as a parameter.
        public static void FeatureOpen(string feature)
        {
            string name = EventName(feature);
            Log(EventName("open_" + name));
            Log("feature_open", new AnalyticsParam("feature", name));
        }

        /// Letters, digits and '_' only, lower case, at most 40 characters (screen names are passed as they are).
        private static string EventName(string name)
        {
            var sb = new System.Text.StringBuilder(name.Length);
            foreach (char c in name.ToLowerInvariant()) sb.Append(c < 128 && char.IsLetterOrDigit(c) ? c : '_');
            return sb.Length > 40 ? sb.ToString(0, 40) : sb.ToString();
        }
    }
}
