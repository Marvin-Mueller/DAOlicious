using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>The products checked last: the store, and the rows on the first step of the scan sheet.</summary>
public sealed class CheckedProductTests : IDisposable
{
    private const string Sauce = "2000000000015";
    private const string Rice = "2000000000022";
    private const string Broth = "2000000000039";
    private const string Unknown = "2000000000091";
    private static readonly DateTimeOffset Noon = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private readonly string _dir = Directory.CreateTempSubdirectory("dao-checked-").FullName;

    private CheckedProductStore Store => new(new HouseholdFolder(_dir));

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void NewestFirst_EachBarcodeOnce_AndSurvivesARestart()
    {
        Store.Remember(Sauce, Noon);
        Store.Remember(Rice, Noon.AddMinutes(1));
        Store.Remember("2000 0000 0001 5", Noon.AddMinutes(2));

        Assert.Equal([Sauce, Rice], Store.Newest());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2000000000016")]
    public void NotABarcode_IsIgnored(string? code)
    {
        Store.Remember(code, Noon);

        Assert.Empty(Store.Newest());
    }

    [Fact]
    public void KeepsAtMostMaxItems_TheOldestGo()
    {
        var codes = Enumerable.Range(0, 1000).Select(i => $"{i:D13}").Where(c => Gtin.Normalise(c) == c)
            .Take(CheckedProductStore.MaxItems + 1).ToList();
        for (var i = 0; i < codes.Count; i++)
        {
            Store.Remember(codes[i], Noon.AddMinutes(i));
        }

        Assert.Equal(Enumerable.Reverse(codes).Take(CheckedProductStore.MaxItems), Store.Newest());
    }

    [Fact]
    public async Task Sheet_ListsThemWithTheAnswer_WithoutUnknownBarcodes()
    {
        var products = new FakeProductQuery();
        products.Add(Product(Sauce, "Tomatensauce", ["Tomate"], [Tomato]));
        products.Add(Product(Rice, "Reispfanne", ["Reis"], []));
        products.Add(Product(Broth, "Brühe", ["Zauberpulver"], []) with { Unknown = ["Zauberpulver"] });
        products.Add(Product(Unknown, "", [], []) with { State = ProductState.NotFound });
        var minute = 0;
        foreach (var code in (string[])[Broth, Rice, Sauce, Unknown])
        {
            Store.Remember(code, Noon.AddMinutes(minute++));
        }

        var rows = Rows(await PageAsync(products));

        Assert.Equal(3, rows.Count);
        Assert.Contains("Tomatensauce", rows[0], StringComparison.Ordinal);
        Assert.Contains("verdict--stop", rows[0], StringComparison.Ordinal);
        Assert.Contains("Reispfanne", rows[1], StringComparison.Ordinal);
        Assert.Contains("verdict--ok", rows[1], StringComparison.Ordinal);
        Assert.Contains("Brühe", rows[2], StringComparison.Ordinal);
        Assert.Contains("Nicht sicher", rows[2], StringComparison.Ordinal);
        Assert.DoesNotContain("verdict--", rows[2], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(FoodTraits.TreeNuts, FoodTraits.None, "TreeNuts", "Kann Spuren enthalten: Nüsse", "verdict--ok")]
    [InlineData(FoodTraits.Wheat, FoodTraits.None, "Gluten", "Das kann auch Weizen sein", "verdict--ok")]
    [InlineData(FoodTraits.Rye, FoodTraits.None, "Gluten", "Das kann auch Roggen sein", "verdict--ok")]
    [InlineData(FoodTraits.TreeNuts, FoodTraits.TreeNuts, "TreeNuts", null, "verdict--stop")]
    public async Task Row_NamesTracesThatDoNotChangeTheLight(FoodTraits avoid, FoodTraits tracesToo, string onLabel, string? warning, string light)
    {
        _ = new ProfileStore(Path.Combine(_dir, "profiles.json"))
            .Save("standard", "Kim", IntoleranceSettings.Default with { Avoid = avoid, TracesToo = tracesToo });
        var products = new FakeProductQuery();
        products.Add(Product(Rice, "Reispfanne", ["Reis"], []) with { Traces = [onLabel] });
        Store.Remember(Rice, Noon);

        var row = Assert.Single(Rows(await PageAsync(products)));

        Assert.Contains(light, row, StringComparison.Ordinal);
        if (warning is null)
        {
            Assert.DoesNotContain("scan-answer__traces", row, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains(warning, row, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Sheet_ShowsOnlyTheNewestFew()
    {
        var products = new FakeProductQuery();
        var codes = Enumerable.Range(0, 1000).Select(i => $"{i:D13}").Where(c => Gtin.Normalise(c) == c).Take(12).ToList();
        foreach (var code in codes)
        {
            products.Add(Product(code, "Reis " + code, ["Reis"], []));
            Store.Remember(code, Noon.AddMinutes(codes.IndexOf(code)));
        }

        var rows = Rows(await PageAsync(products));

        Assert.Equal(8, rows.Count);
        Assert.Contains(codes[^1], rows[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task NothingChecked_OrProductsUnreadable_LeavesTheListAlone()
    {
        Assert.DoesNotContain("scan-recent", await PageAsync(new FakeProductQuery()), StringComparison.Ordinal);

        Store.Remember(Sauce, Noon);
        var html = await PageAsync(new BrokenProductQuery());

        Assert.DoesNotContain("scan-recent", html, StringComparison.Ordinal);
        Assert.Contains("data-scan-form", html, StringComparison.Ordinal);
    }

    private static FlaggedIngredientDto Tomato =>
        new("Tomate", "defining", "Avoid", ["HighHistamineContent"], FreshnessDependent: false, Lactose: "None", SuggestedSubstitution: null);

    private static ProductReadModel Product(string code, string name, string[] lines, FlaggedIngredientDto[] flags) => new(
        code, name, "Hof", "1 kg", ProductState.Ok,
        [.. lines.Select(l => new ProductLabelLine(l, l, false))], flags, [], [], false, null, Noon);

    private static List<string> Rows(string html) =>
        [.. html[html.IndexOf("scan-recent-title", StringComparison.Ordinal)..].Split("name=\"code\" value=")[1..]
            .Select(row => row[..row.IndexOf("</button>", StringComparison.Ordinal)])];

    private async Task<string> PageAsync(IProductQuery products)
    {
        await using var root = new WebApplicationFactory<Program>();
        await using var app = root.WithWebHostBuilder(builder => builder
            .UseSetting("Daolicious:ProfilesPath", Path.Combine(_dir, "profiles.json"))
            .UseSetting("Daolicious:DbPath", Path.Combine(_dir, "recipes.db"))
            .ConfigureTestServices(services => services.RemoveAll<IProductQuery>().AddSingleton(products)));
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("de");
        return WebUtility.HtmlDecode(await client.GetStringAsync(new Uri(ProductEndpoints.StartAddress, UriKind.Relative)));
    }

    private sealed class BrokenProductQuery : IProductQuery
    {
        public ProductReadModel? Find(string barcode) => throw new SqliteException("no such table", 1);
    }
}
