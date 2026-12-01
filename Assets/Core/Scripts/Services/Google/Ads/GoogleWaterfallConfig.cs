using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Core.Services.Google.Ads
{
    internal sealed class GoogleWaterfallConfig
    {
        internal readonly string[] Units = new string[4];
        internal float RetryInterval;
        internal int MaxRetries;
        internal string Version;

        // Remote_config is one JSON parameter, not a set of top-level Firebase
        // keys. RemoteConfigService already substitutes Remote_config_dev here.
        private static Dictionary<string, object> Values(RemoteConfigService remote) =>
            remote?.GetJson<Dictionary<string, object>>("Remote_config");

        private static string Text(Dictionary<string, object> values, string key, string fallback = "") =>
            values != null && values.TryGetValue(key, out var value) && value != null
                ? Convert.ToString(value, CultureInfo.InvariantCulture) : fallback;

        internal static bool IsEnabled(RemoteConfigService remote)
        {
            string value = Text(Values(remote), "ads_waterfall_enabled", "false");
            return value == "1" || (bool.TryParse(value, out bool enabled) && enabled);
        }

        internal static GoogleWaterfallConfig Read(RemoteConfigService remote, GoogleAdsSettings settings, GoogleAdFormat format)
        {
            string prefix = format == GoogleAdFormat.Inter ? "inter" : "reward";
            var values = Values(remote);
            float interval = float.TryParse(Text(values, prefix + "_waterfall_retry_interval"),
                NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) ? seconds : 30f;
            int retries = int.TryParse(Text(values, prefix + "_waterfall_max_retries"),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) ? count : 3;
#if UNITY_IOS
            const string platform = "ios";
#else
            const string platform = "android";
#endif
            var config = new GoogleWaterfallConfig
            {
                RetryInterval = Mathf.Clamp(interval, 5f, 300f),
                MaxRetries = Mathf.Clamp(retries, 0, 20),
                Version = Text(values, "ads_waterfall_config_version", "1")
            };
            if (float.IsNaN(config.RetryInterval) || float.IsInfinity(config.RetryInterval)) config.RetryInterval = 30f;
            for (int i = 0; i < 4; i++)
            {
                string key = prefix + "_waterfall_" + platform + "_unit_" + (i + 1);
                config.Units[i] = settings.UseTestAds ? settings.GetAdUnitId(format) : Text(values, key).Trim();
            }
            return config;
        }

        internal bool IsValid(bool testAds)
        {
            for (int i = 0; i < Units.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(Units[i])) return false;
                if (testAds) continue;
                if (!System.Text.RegularExpressions.Regex.IsMatch(Units[i], @"^ca-app-pub-\d{16}/\d{10}$")) return false;
                for (int j = 0; j < i; j++) if (Units[j] == Units[i]) return false;
            }
            return true;
        }

        internal bool SameAs(GoogleWaterfallConfig other)
        {
            if (other == null || RetryInterval != other.RetryInterval || MaxRetries != other.MaxRetries || Version != other.Version) return false;
            for (int i = 0; i < 4; i++) if (Units[i] != other.Units[i]) return false;
            return true;
        }
    }
}
