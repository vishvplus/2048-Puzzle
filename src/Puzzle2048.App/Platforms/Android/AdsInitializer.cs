using Android.Content;
using Google.Android.Gms.Ads;

// The AdMob binding marks these long-standing calls as deprecated, but they are still the documented way
// to configure child-directed ads and adaptive banners.
#pragma warning disable CS0618

namespace Puzzle2048.App;

/// <summary>
/// Starts the AdMob SDK. The game is for everyone, children included, and never asks for an age, so every player gets
/// the strictest treatment: ad requests are tagged child-directed and capped at the G rating (Google Play Families
/// policy). Ads are non-personalized, and the manifest drops the advertising id permissions the ads library adds.
/// </summary>
internal static class AdsInitializer
{
    private static bool _started;

    public static void Start(Context context)
    {
        if (_started)
            return;
        _started = true;

        // Must be set before the SDK starts and before any ad is requested
        MobileAds.RequestConfiguration = new RequestConfiguration.Builder()
            .SetTagForChildDirectedTreatment(RequestConfiguration.TagForChildDirectedTreatmentTrue)
            .SetTagForUnderAgeOfConsent(RequestConfiguration.TagForUnderAgeOfConsentTrue)
            .SetMaxAdContentRating(RequestConfiguration.MaxAdContentRatingG)
            .Build();

        MobileAds.Initialize(context);
    }
}
