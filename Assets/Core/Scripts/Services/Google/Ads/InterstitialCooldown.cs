using System;

namespace Core.Services.Google.Ads
{
    internal sealed class InterstitialCooldown
    {
        private double? lastShownAt;

        internal void RecordDisplay(double now)
        {
            lastShownAt = now;
        }

        internal double Remaining(double now, double intervalSeconds)
        {
            if (!lastShownAt.HasValue) return 0d;
            if (double.IsNaN(intervalSeconds) || double.IsInfinity(intervalSeconds))
                intervalSeconds = 120d;

            intervalSeconds = Math.Max(0d, intervalSeconds);
            return Math.Max(0d, intervalSeconds - Math.Max(0d, now - lastShownAt.Value));
        }
    }
}
