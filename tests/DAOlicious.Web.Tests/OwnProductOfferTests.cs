using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The scan answer names the household's own product only when its stored label suits everyone.</summary>
public sealed class OwnProductOfferTests
{
    private const string Scanned = "2000000000015";
    private const string Own = "2000000000022";

    private static readonly IntoleranceSettings NoTreeNuts = new(true, true, true, Avoid: FoodTraits.TreeNuts);

    private static readonly FlaggedIngredientDto Tomato = new("Tomate", "Defining", "Avoid", [], FreshnessDependent: false,
        Lactose: "None", SuggestedSubstitution: null);

    private readonly FakeProductQuery _products = new();

    private static ProductReadModel Product(string barcode, string name, bool red = false, string[]? traces = null, string[]? unknown = null) =>
        new(barcode, name, "Demo", "400 g", ProductState.Ok, [new ProductLabelLine("Zutat", "zutat", false)],
            red ? [Tomato] : [], unknown ?? [], traces ?? [], false, null, DateTimeOffset.UnixEpoch);

    private ItemProduct? Find(ProductReadModel scanned, IReadOnlyList<IntoleranceSettings> audience, params ItemProduct[] kept) =>
        OwnProductOffer.Find(scanned, audience, kept.ToDictionary(p => p.Item, StringComparer.Ordinal), _products);

    private static ItemProduct Kept(string item, string? barcode = Own) => new(item, "Unsere Sauce", "Coop", DateTimeOffset.UnixEpoch, barcode);

    [Fact]
    public void RedProduct_NamesTheOwnOneThatSuits()
    {
        _products.Add(Product(Own, "Sauce ohne Tomaten"));

        var own = Find(Product(Scanned, "Tomatensauce", red: true), [IntoleranceSettings.Default], Kept("SAUCE"));

        Assert.Equal(("Unsere Sauce", Own), (own?.Product, own?.Barcode));
    }

    [Fact]
    public void ProductThatSuits_OrIsNotSure_NamesNone()
    {
        _products.Add(Product(Own, "Sauce ohne Tomaten"));

        Assert.Null(Find(Product(Scanned, "Tomatensauce"), [IntoleranceSettings.Default], Kept("SAUCE")));
        Assert.Null(Find(Product(Scanned, "Tomatensauce", unknown: ["zutat"]), [IntoleranceSettings.Default], Kept("SAUCE")));
    }

    [Fact]
    public void OwnProduct_ThatIsRedUnsureOrNotStored_IsNeverNamed()
    {
        var scanned = Product(Scanned, "Tomatensauce", red: true);

        Assert.Null(Find(scanned, [IntoleranceSettings.Default], Kept("SAUCE")));
        Assert.Null(Find(scanned, [IntoleranceSettings.Default], Kept("SAUCE", barcode: null)));
        _products.Add(Product(Own, "Sauce", red: true));
        Assert.Null(Find(scanned, [IntoleranceSettings.Default], Kept("SAUCE")));
        _products.Add(Product(Own, "Sauce", unknown: ["zutat"]));
        Assert.Null(Find(scanned, [IntoleranceSettings.Default], Kept("SAUCE")));
    }

    [Fact]
    public void OwnProduct_WithATraceSomeoneAvoids_IsNotNamed()
    {
        _products.Add(Product(Own, "Sauce", traces: ["TreeNuts"]));
        var scanned = Product(Scanned, "Tomatensauce", red: true);

        Assert.NotNull(Find(scanned, [IntoleranceSettings.Default], Kept("SAUCE")));
        Assert.Null(Find(scanned, [IntoleranceSettings.Default, NoTreeNuts], Kept("SAUCE")));
    }

    [Fact]
    public void WhenTheBestMatchDoesNotSuit_TheNextOneIsNamed()
    {
        const string Other = "2000000000053";
        _products.Add(Product(Own, "Tomatensauce", red: true));
        _products.Add(Product(Other, "Sauce"));

        var own = Find(Product(Scanned, "Tomatensauce", red: true), [IntoleranceSettings.Default], Kept("TOMATENSAUCE"), Kept("SAUCE", Other));

        Assert.Equal(Other, own?.Barcode);
    }
}
