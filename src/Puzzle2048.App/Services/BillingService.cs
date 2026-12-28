using Plugin.InAppBilling;
using Puzzle2048.Core;

namespace Puzzle2048.App.Services;

/// <summary>How a purchase or restore ended.</summary>
public enum StoreResult
{
    /// <summary>The player owns "Remove ads".</summary>
    AdsRemoved,
    /// <summary>Paid later, for example with cash at a shop.</summary>
    Pending,
    /// <summary>The player closed the purchase screen, or one is open already.</summary>
    Cancelled,
    /// <summary>Restore only: this Google account never bought it.</summary>
    NothingToRestore,
    /// <summary>No Play Store, no network, or the product is not on sale.</summary>
    Unavailable,
}

/// <summary>
/// The one-time "Remove ads" purchase through Google Play Billing. Google Play is the source of truth:
/// the phone only keeps a local copy so the ads stay off while offline.
/// </summary>
/// <remarks>
/// The store can fail in ways no list of exception types covers (the billing library throws an ArgumentException for a
/// product that does not exist, and Java exceptions come through as well). Nothing it throws may ever close the game,
/// so every call to it is caught here and becomes a <see cref="StoreResult"/>.
/// </remarks>
public sealed class BillingService
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(15);

    private readonly ProgressStore _progress;
    private readonly Func<IInAppBilling> _store;
    private readonly Action<Action> _onMainThread;
    // Connecting again cancels whatever the billing library is doing, so only one call runs at a time
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _initialized;
    private bool _buying;

    /// <param name="progress">Where the local copy of the purchase is kept.</param>
    /// <param name="store">Google Play Billing, or a stand-in for tests.</param>
    /// <param name="onMainThread">Runs an action on the main thread.</param>
    public BillingService(ProgressStore progress, Func<IInAppBilling> store, Action<Action> onMainThread)
    {
        _progress = progress;
        _store = store;
        _onMainThread = onMainThread;
    }

    /// <summary>Raised on the main thread whenever the ads setting changes.</summary>
    public event Action? AdsRemovedChanged;

    /// <summary>Localized price such as "$2.99", once the store has answered.</summary>
    public string? Price { get; private set; }

    public bool AdsRemoved => _progress.AdsRemoved;

    /// <summary>Connects to Google Play, reads the price and the player's purchases. Safe to call repeatedly.</summary>
    public async Task InitializeAsync()
    {
        if (_initialized)
            return;

        await UseStoreAsync(async billing =>
        {
            await RefreshPurchasesAsync(billing);
            await LoadPriceAsync(billing);
            _initialized = true;
            return StoreResult.Cancelled;
        });
    }

    /// <summary>Starts the Google Play purchase screen.</summary>
    public async Task<StoreResult> BuyAsync()
    {
        if (_buying)
            return StoreResult.Cancelled;

        _buying = true;
        try
        {
            return await UseStoreAsync(async billing =>
            {
                InAppBillingPurchase? purchase = await billing.PurchaseAsync(AppConstants.RemoveAdsProductId, ItemType.InAppPurchase);
                switch (purchase?.State)
                {
                    case PurchaseState.Purchased:
                        // The player has paid: ads go off first, whatever happens to the confirmation
                        SetAdsRemoved(true);
                        await AcknowledgeAsync(billing, purchase);
                        return StoreResult.AdsRemoved;

                    // Cash and some cards settle later: Google Play then delivers the purchase on a later start
                    case PurchaseState.PaymentPending:
                        return StoreResult.Pending;

                    default:
                        return StoreResult.Cancelled;
                }
            });
        }
        finally
        {
            _buying = false;
        }
    }

    /// <summary>Re-reads the purchases from Google Play.</summary>
    public Task<StoreResult> RestoreAsync() =>
        UseStoreAsync(async billing =>
        {
            await RefreshPurchasesAsync(billing);
            return AdsRemoved ? StoreResult.AdsRemoved : StoreResult.NothingToRestore;
        });

    private async Task<StoreResult> UseStoreAsync(Func<IInAppBilling, Task<StoreResult>> action)
    {
        await _gate.WaitAsync();
        try
        {
            IInAppBilling billing = _store();
            if (!await billing.ConnectAsync().WaitAsync(ConnectTimeout))
                return StoreResult.Unavailable;
            return await action(billing);
        }
        catch (InAppBillingPurchaseException ex) when (ex.PurchaseError == PurchaseError.AlreadyOwned)
        {
            SetAdsRemoved(true);
            return StoreResult.AdsRemoved;
        }
        catch (InAppBillingPurchaseException ex) when (ex.PurchaseError == PurchaseError.UserCancelled)
        {
            return StoreResult.Cancelled;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Store unavailable: {ex}");
            return StoreResult.Unavailable;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task LoadPriceAsync(IInAppBilling billing)
    {
        IEnumerable<InAppBillingProduct> products = await billing.GetProductInfoAsync(ItemType.InAppPurchase, [AppConstants.RemoveAdsProductId]);
        Price = products.FirstOrDefault()?.LocalizedPrice;
        _onMainThread(() => AdsRemovedChanged?.Invoke());
    }

    private async Task RefreshPurchasesAsync(IInAppBilling billing)
    {
        // Only trust a successful answer: a failed query must never take the purchase away
        IEnumerable<InAppBillingPurchase> purchases = await billing.GetPurchasesAsync(ItemType.InAppPurchase);
        InAppBillingPurchase? owned = purchases.FirstOrDefault(p =>
            p.ProductId == AppConstants.RemoveAdsProductId && p.State == PurchaseState.Purchased);

        SetAdsRemoved(owned is not null);
        if (owned is not null)
            await AcknowledgeAsync(billing, owned);
    }

    // Google refunds purchases that are not acknowledged within three days. A failure here is not the player's problem:
    // the purchase stays, and the next start of the game tries again.
    private static async Task AcknowledgeAsync(IInAppBilling billing, InAppBillingPurchase purchase)
    {
        if (purchase.IsAcknowledged == true)
            return;

        try
        {
            await billing.FinalizePurchaseAsync([purchase.PurchaseToken ?? purchase.TransactionIdentifier]);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Acknowledge failed: {ex}");
        }
    }

    private void SetAdsRemoved(bool removed)
    {
        if (_progress.AdsRemoved == removed)
            return;

        _progress.AdsRemoved = removed;
        _onMainThread(() => AdsRemovedChanged?.Invoke());
    }
}
