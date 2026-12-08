using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The household's product per item and market (wish 11c).</summary>
public sealed class ShoppingProductStoreTests : IDisposable
{
    private static readonly DateTimeOffset Monday = new(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-products-" + Guid.NewGuid().ToString("N"));
    private readonly ShoppingProductStore _store;

    public ShoppingProductStoreTests()
    {
        _store = new ShoppingProductStore(new HouseholdFolder(_dir));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private ShoppingProductStore Reloaded() => new(new HouseholdFolder(_dir));

    [Fact]
    public void Set_IsKeptPerItem_AcrossSpellings_AndReloads()
    {
        Assert.True(_store.Set("Laktosefreie  Milch", "  Valflora   laktosefrei 1 l ", null, Monday));

        var product = ShoppingProductStore.For(Reloaded().All(), "laktosefreie milch");

        Assert.NotNull(product);
        Assert.Equal("Valflora laktosefrei 1 l", product.Product);
        Assert.Null(product.Market);
    }

    [Fact]
    public void All_WithoutTrip_ShowsTheNewest_WhichSaysTheUsualMarket()
    {
        _ = _store.Set("Milch", "M-Budget Vollmilch", "Migros", Monday);
        _ = _store.Set("Milch", "Coop Naturaplan Milch", "Coop", Monday.AddDays(1));

        var product = ShoppingProductStore.For(_store.All(), "Milch");

        Assert.Equal(("Coop Naturaplan Milch", "Coop"), (product!.Product, product.Market));
    }

    [Fact]
    public void All_AtATripMarket_ShowsThatMarketsProduct_ElseTheOneForAnyMarket()
    {
        _ = _store.Set("Milch", "M-Budget Vollmilch", "Migros", Monday);
        _ = _store.Set("Milch", "Irgendeine Vollmilch", null, Monday.AddDays(1));
        _ = _store.Set("Milch", "Coop Naturaplan Milch", "Coop", Monday.AddDays(2));

        Assert.Equal("M-Budget Vollmilch", ShoppingProductStore.For(_store.All("migros"), "Milch")!.Product);
        Assert.Equal("Irgendeine Vollmilch", ShoppingProductStore.For(_store.All("Aldi"), "Milch")!.Product);
    }

    [Fact]
    public void All_AtAMarketWithoutOwnOrAnyMarketEntry_FallsBackToTheNewest()
    {
        _ = _store.Set("Milch", "M-Budget Vollmilch", "Migros", Monday);

        var product = ShoppingProductStore.For(_store.All("Coop"), "Milch");

        Assert.Equal("Migros", product!.Market);
    }

    [Fact]
    public void Set_SameItemAndMarket_ReplacesOnlyThatEntry()
    {
        _ = _store.Set("Milch", "Alt", "Migros", Monday);
        _ = _store.Set("Milch", "Coop Milch", "Coop", Monday);
        _ = _store.Set("Milch", "Neu", "MIGROS", Monday.AddDays(1));

        Assert.Equal("Neu", ShoppingProductStore.For(_store.All("Migros"), "Milch")!.Product);
        Assert.Equal("Coop Milch", ShoppingProductStore.For(_store.All("Coop"), "Milch")!.Product);
    }

    [Fact]
    public void Set_Empty_RemovesTheEntryOfThatMarket()
    {
        _ = _store.Set("Milch", "Valflora", "Coop", Monday);

        Assert.True(_store.Set("Milch", " ", "Coop", Monday.AddDays(1)));
        Assert.False(_store.Set("Milch", "", "Coop", Monday.AddDays(2)));

        Assert.Null(ShoppingProductStore.For(Reloaded().All(), "Milch"));
    }

    [Theory]
    [InlineData("", "Valflora")]
    [InlineData(null, "Valflora")]
    [InlineData("Milch", null)]
    public void Set_WithoutNameOrProduct_ChangesNothing(string? name, string? product)
    {
        Assert.False(_store.Set(name, product, null, Monday));
        Assert.Empty(_store.All());
    }

    [Fact]
    public void Set_OverlongProduct_IsIgnored()
    {
        Assert.False(_store.Set("Milch", new string('x', ShoppingProductStore.MaxProductLength + 1), null, Monday));
        Assert.True(_store.Set("Milch", new string('x', ShoppingProductStore.MaxProductLength), null, Monday));
    }

    [Fact]
    public void Learn_KeepsAProductOnlyWhereNoneWasSetForThatMarketOrAnyMarket()
    {
        Assert.True(_store.Learn("Milch", "Valflora Milch UHT 1l", "Coop", Monday));
        Assert.False(_store.Learn("Milch", "M-Budget Milch 1l", "Coop", Monday.AddDays(1)));
        Assert.Equal("Valflora Milch UHT 1l", ShoppingProductStore.For(_store.All("Coop"), "Milch")!.Product);

        // Another market is its own entry; a product for any market blocks every market.
        Assert.True(_store.Learn("Milch", "M-Budget Milch 1l", "Migros", Monday.AddDays(1)));
        Assert.True(_store.Set("Butter", "Floralp 250 g", null, Monday));
        Assert.False(_store.Learn("Butter", "Coop Butter 250g", "Coop", Monday.AddDays(1)));
        Assert.False(_store.Learn("Rahm", "   ", "Coop", Monday));
        Assert.Equal("Floralp 250 g", ShoppingProductStore.For(Reloaded().All("Coop"), "Butter")!.Product);
    }
}
