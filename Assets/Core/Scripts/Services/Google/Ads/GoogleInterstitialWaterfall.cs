using GoogleMobileAds.Api;

namespace Core.Services.Google.Ads
{
    public sealed class GoogleInterstitialWaterfall
    {
        internal GoogleWaterfallController Controller { get; }

        internal GoogleInterstitialWaterfall(GoogleAdsService owner)
        {
            Controller = new GoogleWaterfallController(owner, GoogleAdFormat.Inter, (id, completed) =>
                InterstitialAd.Load(id, new AdRequest(), (ad, error) =>
                {
                    if (ad == null || error != null) { ad?.Destroy(); completed(null, error); return; }
                    var handle = new WaterfallAd
                    {
                        CanShow = ad.CanShowAd, Destroy = ad.Destroy,
                        Response = ad.GetResponseInfo(), Show = reward => ad.Show()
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
