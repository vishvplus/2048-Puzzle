using Plugin.InAppBilling;
using Puzzle2048.App.Services;
using Puzzle2048.Core;

namespace Puzzle2048.Tests;

/// <summary>The "Remove ads" purchase against a pretend Google Play, including everything it can get wrong.</summary>
public class BillingTests
{
    private readonly FakeStore _store = new();
    private readonly ProgressStore _progress = new(new MemoryStorage());
    private readonly BillingService _billing;

    public BillingTests() => _billing = new BillingService(_progress, () => _store, action => action());

    private static InAppBillingPurchase Bought(PurchaseState state = PurchaseState.Purchased) =>
        new() { ProductId = AppConstants.RemoveAdsProductId, State = state, PurchaseToken = "token", IsAcknowledged = false };

    [Fact]
    public async Task AProductThatDoesNotExistYetDoesNotCrash()
    {
        // What the billing library really throws while remove_ads is missing in Play Console
        _store.Purchase = () => throw new ArgumentException("remove_ads does not exist");
        Assert.Equal(StoreResult.Unavailable, await _billing.BuyAsync());
        Assert.False(_billing.AdsRemoved);
    }

    [Theory]
    [InlineData(typeof(NullReferenceException))]
    [InlineData(typeof(TimeoutException))]
    [InlineData(typeof(Exception))]
    public async Task NothingTheStoreThrowsReachesTheGame(Type error)
    {
        Exception Make() => (Exception)Activator.CreateInstance(error)!;
        _store.Purchase = () => throw Make();
        _store.Owned = () => throw Make();
        await _billing.InitializeAsync();
        Assert.Equal(StoreResult.Unavailable, await _billing.BuyAsync());
        Assert.Equal(StoreResult.Unavailable, await _billing.RestoreAsync());

        _store.Connect = () => throw Make();
        Assert.Equal(StoreResult.Unavailable, await _billing.BuyAsync());
        _store.Connect = () => false;
        Assert.Equal(StoreResult.Unavailable, await _billing.BuyAsync());
    }

    [Fact]
    public async Task BuyingRemovesTheAdsAndConfirmsWithGoogle()
    {
        int changes = 0;
        _billing.AdsRemovedChanged += () => changes++;
        _store.Purchase = () => Bought();
        Assert.Equal(StoreResult.AdsRemoved, await _billing.BuyAsync());
        Assert.True(_progress.AdsRemoved);
        Assert.Equal(["token"], _store.Acknowledged);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task APaidPurchaseCountsEvenWhenTheConfirmationFails()
    {
        _store.Purchase = () => Bought();
        _store.Acknowledge = () => throw new InAppBillingPurchaseException(PurchaseError.NetworkError);
        Assert.Equal(StoreResult.AdsRemoved, await _billing.BuyAsync());
        Assert.True(_progress.AdsRemoved);

        // The next start confirms it
        _store.Acknowledge = () => { };
        _store.Owned = () => [Bought()];
        await _billing.InitializeAsync();
        Assert.Equal(["token"], _store.Acknowledged);
    }

    [Fact]
    public async Task CancelledPendingAndOwnedAreToldApart()
    {
        _store.Purchase = () => throw new InAppBillingPurchaseException(PurchaseError.UserCancelled);
        Assert.Equal(StoreResult.Cancelled, await _billing.BuyAsync());
        _store.Purchase = () => Bought(PurchaseState.PaymentPending);
        Assert.Equal(StoreResult.Pending, await _billing.BuyAsync());
        Assert.False(_billing.AdsRemoved);
        _store.Purchase = () => throw new InAppBillingPurchaseException(PurchaseError.AlreadyOwned);
        Assert.Equal(StoreResult.AdsRemoved, await _billing.BuyAsync());
        Assert.True(_billing.AdsRemoved);
    }

    [Fact]
    public async Task RestoreFindsAPurchaseOrSaysThereIsNone()
    {
        Assert.Equal(StoreResult.NothingToRestore, await _billing.RestoreAsync());
        _store.Owned = () => [Bought()];
        Assert.Equal(StoreResult.AdsRemoved, await _billing.RestoreAsync());
    }

    [Fact]
    public async Task AStoreFailureNeverTakesThePurchaseAway()
    {
        _progress.AdsRemoved = true;
        _store.Owned = () => throw new InAppBillingPurchaseException(PurchaseError.ServiceUnavailable);
        await _billing.InitializeAsync();
        await _billing.RestoreAsync();
        Assert.True(_billing.AdsRemoved);
    }

    [Fact]
    public async Task TappingTwiceOpensOnePurchase()
    {
        _store.Purchase = () => Bought();
        StoreResult[] results = await Task.WhenAll(_billing.BuyAsync(), _billing.BuyAsync(), _billing.RestoreAsync());
        Assert.Equal(1, _store.MostAtOnce);
        Assert.Equal(StoreResult.AdsRemoved, results[0]);
        Assert.Equal(StoreResult.Cancelled, results[1]);
    }
}

internal sealed class FakeStore : BaseInAppBilling
{
    public Func<InAppBillingPurchase?> Purchase { get; set; } = () => null;
    public Func<IEnumerable<InAppBillingPurchase>> Owned { get; set; } = () => [];
    public Func<bool> Connect { get; set; } = () => true;
    public Action Acknowledge { get; set; } = () => { };
    public List<string> Acknowledged { get; } = [];
    public int Running { get; private set; }
    public int MostAtOnce { get; private set; }

    public override bool IsConnected { get; set; }
    public override bool InTestingMode { get; set; }

    public override Task<bool> ConnectAsync(bool enablePendingPurchases = true, CancellationToken cancellationToken = default) => Task.FromResult(Connect());

    public override Task DisconnectAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public override Task<IEnumerable<InAppBillingProduct>> GetProductInfoAsync(ItemType itemType, string[] productIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IEnumerable<InAppBillingProduct>>([]);

    public override Task<IEnumerable<InAppBillingPurchase>> GetPurchasesAsync(ItemType itemType, CancellationToken cancellationToken = default) =>
        Task.FromResult(Owned());

    public override async Task<InAppBillingPurchase> PurchaseAsync(string productId, ItemType itemType, string? obfuscatedAccountId = null,
        string? obfuscatedProfileId = null, string? subOfferToken = null, CancellationToken cancellationToken = default)
    {
        MostAtOnce = Math.Max(MostAtOnce, ++Running);
        await Task.Delay(20, cancellationToken);
        Running--;
        return Purchase()!;
    }

    public override Task<IEnumerable<(string Id, bool Success)>> FinalizePurchaseAsync(string[] transactionIdentifier, CancellationToken cancellationToken = default)
    {
        Acknowledge();
        Acknowledged.AddRange(transactionIdentifier);
        return Task.FromResult(transactionIdentifier.Select(t => (t, true)));
    }

    public override Task<bool> ConsumePurchaseAsync(string productId, string transactionIdentifier, CancellationToken cancellationToken = default) => Task.FromResult(true);

    public override Task<InAppBillingPurchase> UpgradePurchasedSubscriptionAsync(string newProductId, string purchaseTokenOfOriginalSubscription,
        SubscriptionProrationMode prorationMode = SubscriptionProrationMode.ImmediateWithTimeProration, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}
