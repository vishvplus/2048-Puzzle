using Puzzle2048.App.Controls;

namespace Puzzle2048.App.Services;

/// <summary>What the player is told after a purchase or a restore, the same on every screen.</summary>
public static class StoreMessages
{
    public static Task ShowAsync(DialogHost dialog, StoreResult result, bool restoring = false) => result switch
    {
        StoreResult.AdsRemoved when restoring =>
            dialog.ShowAsync("Welcome back!", "Your purchase was restored. Ads are off.", "Great", tone: DialogTone.Gold),
        StoreResult.AdsRemoved =>
            dialog.ShowAsync("Thank you!", "Ads have been removed. Enjoy the game!", "Great", tone: DialogTone.Gold),
        StoreResult.Pending =>
            dialog.ShowAsync("Almost there", "Your payment is pending. Ads will be removed as soon as Google Play confirms it.", "OK", tone: DialogTone.Blue),
        StoreResult.NothingToRestore =>
            dialog.ShowAsync("Restore purchase", "No earlier purchase was found for this Google Play account.", "OK", tone: DialogTone.Blue),
        StoreResult.Unavailable =>
            dialog.ShowAsync("Store not available", "Google Play could not be reached right now. You have not been charged. Please try again later.", "OK", tone: DialogTone.Blue),
        // The player closed the purchase screen and knows it
        _ => Task.CompletedTask,
    };
}
