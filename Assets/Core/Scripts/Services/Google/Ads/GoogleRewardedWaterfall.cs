using GoogleMobileAds.Api;

namespace Core.Services.Google.Ads
{
    public sealed class GoogleRewardedWaterfall
    {
        internal GoogleWaterfallController Controller { get; }

        internal GoogleRewardedWaterfall(GoogleAdsService owner)
        {
            Controller = new GoogleWaterfallController(owner, GoogleAdFormat.RW, (id, completed) =>
                RewardedAd.Load(id, new AdRequest(), (ad, error) =>
                {
                    if (ad == null || error != null) { ad?.Destroy(); completed(null, error); return; }
                    var handle = new WaterfallAd
                    {
                        CanShow = ad.CanShowAd, Destroy = ad.Destroy,
                        Response = ad.GetResponseInfo(), Show = ad.Show,
                        SetVerification = data => ad.SetServerSideVerificationOptions(
                            new ServerSideVerificationOptions { CustomData = data })
                    };
                    ad.OnAdPaid += value => handle.Paid?.Invoke(value);
                    ad.OnAdImpressionRecorded += () => handle.Impression?.Invoke();
                    ad.OnAdFullScreenContentOpened += () => handle.Opened?.Invoke();
                    ad.OnAdFullScreenContentClosed += () => handle.Closed?.Invoke();
                    ad.OnAdFullScreenContentFailed += value => handle.Failed?.Invoke(value);
                    completed(handle, null);
                }));
        }
    }
}
