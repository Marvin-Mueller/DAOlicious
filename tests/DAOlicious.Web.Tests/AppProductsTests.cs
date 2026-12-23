using System.Text.Json;
using DAOlicious.App.Core;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Api;
using DAOlicious.Web.Import;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace DAOlicious.Web.Tests;

/// <summary>A barcode scanned in the native app (wish 18d), against the real server with nobody working off its queue.</summary>
public sealed class AppProductsTests : IAsyncDisposable
{
    private const string Barcode = "4006381333931";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-appproducts-" + Guid.NewGuid().ToString("N"));
    private readonly FakeProductQuery _products = new();
    private readonly DeviceTestServer _base;
    private readonly WebApplicationFactory<Program> _server;
    private readonly AppApiClient _api;

    public AppProductsTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _base = new DeviceTestServer(_dir, new FakeRecipeQuery());
        _server = _base.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            _ = services.RemoveAll<IProductQuery>().AddSingleton<IProductQuery>(_products);
            _ = services.RemoveAll<IHostedService>();
        }));
        var accounts = _server.Services.GetRequiredService<AccountStore>();
        Assert.True(accounts.TryCreate(new Account { Id = "a1", Name = "Alex", SecurityStamp = "s1", CreatedAt = DateTimeOffset.UnixEpoch }));
        _api = new AppApiClient(_server.CreateClient()) { Token = accounts.CreateDeviceToken("a1", "iPhone")!.Value.Token };
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync();
        await _base.DisposeAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task AStoredProduct_ArrivesWhole_AndTheDeviceRatesItLikeTheServer()
    {
        var stored = Product(DateTimeOffset.UtcNow);
        _products.Add(stored);

        var answer = await _api.CheckProductAsync(Barcode);

        Assert.Equal(AppProductState.Found, answer.State);
        Assert.Equal(Json(stored), Json(answer.Product!));
        Assert.Contains(Barcode, await File.ReadAllTextAsync(Path.Combine(_dir, CheckedProductStore.FileName)), StringComparison.Ordinal);
        Assert.DoesNotContain("\"facts\"", Json(stored), StringComparison.Ordinal);
        IReadOnlyList<IntoleranceSettings> party = [IntoleranceSettings.Default];
        var (onDevice, reasons) = ProductEvaluation.Evaluate(answer.Product!, party);
        Assert.Equal(Verdict.Red, onDevice.Verdict);
        Assert.Equal(ProductEvaluation.Evaluate(stored, party).Answer.Verdict, onDevice.Verdict);
        Assert.Equal("Tomate", Assert.Single(reasons).DisplayName);
        Assert.Empty(Jobs.Recent(10));
    }

    [Fact]
    public async Task AnUnknownProduct_IsLookedUpOnce_AndIsThereOnceTheIngestStoredIt()
    {
        var first = await _api.CheckProductAsync(Barcode);
        var again = await _api.CheckProductAsync(Barcode);

        Assert.Equal(AppProductState.Looking, first.State);
        Assert.Equal(first, again);
        Assert.Equal(first.Job, Assert.Single(Jobs.Recent(10)).Id);
        Assert.Equal(first, await _api.ProductAsync(Barcode, first.Job!.Value));

        _products.Add(Product(DateTimeOffset.UtcNow));
        Assert.Equal(AppProductState.Found, (await _api.ProductAsync(Barcode, first.Job.Value)).State);
    }

    [Fact]
    public async Task ALookupTheServerForgot_OrOfAnotherProduct_HasFailed()
    {
        var other = Jobs.EnqueueProduct("2000000000015");

        Assert.Equal(AppProductState.Failed, (await _api.ProductAsync(Barcode, Guid.NewGuid())).State);
        Assert.Equal(AppProductState.Failed, (await _api.ProductAsync(Barcode, other.Id)).State);
    }

    [Fact]
    public async Task AnOldProduct_AnswersAtOnce_AndIsFetchedAgain()
    {
        _products.Add(Product(DateTimeOffset.UtcNow.AddDays(-31)));

        Assert.Equal(AppProductState.Found, (await _api.CheckProductAsync(Barcode)).State);
        Assert.Equal(Barcode, Assert.Single(Jobs.Recent(10)).Barcode);
    }

    [Fact]
    public async Task TooManyNewProducts_HaveToWait()
    {
        for (var i = 0; i < Shopping.ProductEndpoints.MaxLookupsPerMinute; i++)
        {
            _ = Jobs.EnqueueProduct($"{i:D12}0");
        }

        Assert.Equal(AppProductState.Busy, (await _api.CheckProductAsync(Barcode)).State);
    }

    [Fact]
    public async Task AWrongNumber_AndAMissingToken_AreRefused()
    {
        Assert.Equal(AppApiFailure.Rejected, (await Assert.ThrowsAsync<AppApiException>(() => _api.CheckProductAsync("4006381333932"))).Failure);
        Assert.Equal(AppApiFailure.Rejected, (await Assert.ThrowsAsync<AppApiException>(() => _api.ProductAsync("12ab", Guid.NewGuid()))).Failure);

        _api.Token = null;
        Assert.Equal(AppApiFailure.SignedOut, (await Assert.ThrowsAsync<AppApiException>(() => _api.CheckProductAsync(Barcode))).Failure);
        Assert.Equal(AppApiFailure.SignedOut, (await Assert.ThrowsAsync<AppApiException>(() => _api.ProductAsync(Barcode, Guid.NewGuid()))).Failure);
        Assert.Empty(Jobs.Recent(10));
    }

    private IImportJobScheduler Jobs => _server.Services.GetRequiredService<IImportJobScheduler>();

    private static string Json(ProductReadModel product) => JsonSerializer.Serialize(product, AppApiContract.JsonOptions);

    private static ProductReadModel Product(DateTimeOffset fetched) => new(
        Barcode, "Tomatensauce", "Hof", "500 g", ProductState.Ok,
        [new ProductLabelLine("Tomaten", "tomate", false), new ProductLabelLine("Salz", "salz", true)],
        [new FlaggedIngredientDto("Tomate", "defining", "Avoid", ["HighHistamineContent"], FreshnessDependent: false, Lactose: "None", SuggestedSubstitution: null)], ["xanthan"], ["TreeNuts"], LactoseFree: true, fetched.AddDays(-3), fetched);
}
