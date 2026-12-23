using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Unit tests for the household's walking order per market.</summary>
public sealed class MarketWalkOrderStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-walk-" + Guid.NewGuid().ToString("N"));
    private readonly MarketWalkOrderStore _store;

    public MarketWalkOrderStoreTests()
    {
        _store = new MarketWalkOrderStore(Path.Combine(_dir, MarketWalkOrderStore.FileName));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void NoOrder_IsTheDefault_AndWritesNothing()
    {
        Assert.Null(_store.For("node/1"));
        _store.Reset("node/1");
        Assert.False(File.Exists(_store.FilePath));
    }

    [Fact]
    public void Move_IsKeptPerMarket_AndSurvivesARestart()
    {
        _store.Move("node/1", "dairy", up: true);
        _store.Move("node/1", "dairy", up: true);

        var again = new MarketWalkOrderStore(_store.FilePath);
        var order = again.For("node/1");
        Assert.NotNull(order);
        Assert.Equal(["produce", "bakery", "pantry", "spices", "dairy", "drinks"], order.Take(6));
        Assert.Null(again.For("way/2"));
    }

    [Fact]
    public void BackAtTheDefault_TheEntryGoes()
    {
        _store.Move("node/1", "frozen", up: false);
        _store.Move("node/1", "frozen", up: true);

        Assert.Null(_store.For("node/1"));
        Assert.DoesNotContain("node/1", File.ReadAllText(_store.FilePath), StringComparison.Ordinal);
    }

    [Fact]
    public void Reset_GoesBackToTheDefault()
    {
        _store.Move("node/1", "drinks", up: true);
        _store.Reset("node/1");

        Assert.Null(_store.For("node/1"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void NoMarket_ChangesNothing(string? market)
    {
        _store.Move(market, "dairy", up: true);

        Assert.False(File.Exists(_store.FilePath));
    }

    [Fact]
    public void HandEditedFile_IsMadeWhole()
    {
        _ = Directory.CreateDirectory(_dir);
        File.WriteAllText(_store.FilePath, """[{"marketId":"node/1","departments":["drinks","nonsense"]}]""");

        var order = _store.For("node/1");

        Assert.NotNull(order);
        Assert.Equal(ShoppingDepartments.Order.Count, order.Count);
        Assert.Equal("drinks", order[0]);
    }
}

/// <summary>The walking order through the shopping page (markets from <see cref="MarketStoreTests.SampleJson"/>).</summary>
public sealed partial class MarketEndpointsTests
{
    private MarketWalkOrderStore Walks => new(Path.Combine(_dir, MarketWalkOrderStore.FileName));

    private void TwoDepartmentsOnTheList() =>
        _list.SetRecipe("r1",
        [
            new ShoppingEntry("e1", "Äpfel", 2, null, null, [], false, "r1", "Kuchen", false, Department: "produce"),
            new ShoppingEntry("e2", "Hafermilch", 1, "l", null, [], false, "r1", "Kuchen", false, Department: "chilled"),
        ]);

    [Fact]
    public async Task WalkingOrder_AtTheChosenMarket_SortsTheList()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        TwoDepartmentsOnTheList();
        _ = await PostAsync(ShoppingEndpoints.TripPath, new() { ["id"] = "node/1" });

        var html = await PageAsync("/shopping");
        Assert.Contains("Laufweg", html, StringComparison.Ordinal);
        Assert.True(html.IndexOf("Äpfel", StringComparison.Ordinal) < html.IndexOf("Hafermilch", StringComparison.Ordinal));
        Assert.DoesNotContain("Übliche Reihenfolge", html, StringComparison.Ordinal);

        // Chilled is the 8th department: seven steps up put it first.
        for (var i = 0; i < 7; i++)
        {
            var resp = await PostAsync(ShoppingEndpoints.WalkPath, new() { ["id"] = "node/1", ["department"] = "chilled", ["direction"] = "up" });
            Assert.Equal("/shopping", resp.Headers.Location?.OriginalString);
        }

        Assert.Equal("chilled", Walks.For("node/1")?[0]);
        html = await PageAsync("/shopping");
        var list = html[html.IndexOf("shop-groups", StringComparison.Ordinal)..];
        Assert.True(list.IndexOf("Hafermilch", StringComparison.Ordinal) < list.IndexOf("Äpfel", StringComparison.Ordinal));
        Assert.Contains("Übliche Reihenfolge", html, StringComparison.Ordinal);

        // Ending the trip goes back to the usual order; the walk stays stored for next time.
        _ = await PostAsync(ShoppingEndpoints.TripPath, new() { ["id"] = "node/1" });
        html = await PageAsync("/shopping");
        list = html[html.IndexOf("shop-groups", StringComparison.Ordinal)..];
        Assert.True(list.IndexOf("Äpfel", StringComparison.Ordinal) < list.IndexOf("Hafermilch", StringComparison.Ordinal));
        Assert.NotNull(Walks.For("node/1"));

        _ = await PostAsync(ShoppingEndpoints.WalkResetPath, new() { ["id"] = "node/1" });
        Assert.Null(Walks.For("node/1"));
    }

    [Fact]
    public async Task WalkingOrder_OnlyForTheHouseholdsMarkets()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);

        _ = await PostAsync(ShoppingEndpoints.WalkPath, new() { ["id"] = "way/2", ["department"] = "dairy", ["direction"] = "up" });

        Assert.Null(Walks.For("way/2"));
    }

    [Fact]
    public async Task WalkingOrder_DraggedToAPlace_IsStored_OnlyForTheHouseholdsMarkets()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");

        _ = await PostAsync(ShoppingEndpoints.WalkPath, new() { ["id"] = "node/1", ["department"] = "chilled", ["to"] = "0" });
        _ = await PostAsync(ShoppingEndpoints.WalkPath, new() { ["id"] = "way/2", ["department"] = "chilled", ["to"] = "0" });

        Assert.Equal(["chilled", "produce"], Walks.For("node/1")?.Take(2));
        Assert.Null(Walks.For("way/2"));
    }
}
