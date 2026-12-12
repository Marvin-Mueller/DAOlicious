using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Scan into the pantry (wish 20c): only a product stored on the server goes in, under its own
/// name and package size, and the scan answer comes back with a confirmation.
/// </summary>
public sealed class PantryScanEndpointTests : IDisposable
{
    private const string Barcode = "4006381333931";
    private static readonly DateOnly Today = new(2026, 12, 8);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-pantry-scan-" + Guid.NewGuid().ToString("N"));
    private readonly FakeProducts _products = new();
    private readonly PantryStore _pantry;

    public PantryScanEndpointTests()
    {
        _pantry = new PantryStore(new HouseholdFolder(_dir));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void StoredProduct_GoesHome_AndTheAnswerConfirms()
    {
        _products.Add(Product("Haferdrink", "1 l", ProductState.Ok));

        var next = PutAway("4006 3813 3393 1");

        Assert.Equal($"/shopping?scan={Barcode}&eingeraeumt=1", next);
        var item = Assert.Single(_pantry.All());
        Assert.Equal("Haferdrink", item.Name);
        Assert.Equal([new PantryAmount(1, "l")], item.Amounts);
        Assert.Equal("dairy", item.Department);
        Assert.Equal(Pantry.FromScan, item.Source);
        Assert.Equal(Today, item.Added);
    }

    [Fact]
    public void ProductWithUnreadableLabel_StillGoesHome()
    {
        _products.Add(Product("Fertigsuppe", "2 x 400 ml", ProductState.NoIngredients));

        _ = PutAway(Barcode);

        Assert.Empty(Assert.Single(_pantry.All()).Amounts);
    }

    [Fact]
    public void UnknownOrUnnamedProduct_ChangesNothing()
    {
        Assert.Equal($"/shopping?scan={Barcode}", PutAway(Barcode));
        _products.Add(Product("", "1 l", ProductState.Ok));
        Assert.Equal($"/shopping?scan={Barcode}", PutAway(Barcode));
        _products.Add(Product("Nicht gefunden", "", ProductState.NotFound));
        Assert.Equal($"/shopping?scan={Barcode}", PutAway(Barcode));

        Assert.Empty(_pantry.All());
    }

    [Fact]
    public void WrongNumber_GoesBackToTheScanner()
    {
        Assert.Equal(ProductEndpoints.StartAddress, PutAway("12ab"));
        Assert.Empty(_pantry.All());
    }

    private string PutAway(string code) =>
        PantryEndpoints.PutAwayScanned(code, _products, _pantry, _ => "dairy", Today);

    private static ProductReadModel Product(string name, string quantity, ProductState state) => new(
        Barcode, name, "Hof", quantity, state, [], [], [], [], false, null, DateTimeOffset.UnixEpoch);

    private sealed class FakeProducts : IProductQuery
    {
        private readonly Dictionary<string, ProductReadModel> _rows = [];

        public void Add(ProductReadModel product) => _rows[product.Barcode] = product;

        public ProductReadModel? Find(string barcode) => _rows.GetValueOrDefault(barcode);
    }
}
