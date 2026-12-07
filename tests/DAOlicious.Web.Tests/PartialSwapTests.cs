using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>
/// "Substitute for most people" on the recipe page: when no substitute works for everyone at
/// the table, the "why?" row names the one that helps the most people and who it does not help.
/// </summary>
public sealed class PartialSwapTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-partial-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileStore _store;
    private readonly ProfileTestFactory _factory;

    public PartialSwapTests()
    {
        _store = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        var lactoseFree = new SubstitutionDto("Laktosefreie Sahne", "Any", "Acceptable", "",
            Remaining: new LoadDto("WellTolerated", false, "None", ["Milk"], []));
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients = [new RecipeIngredientDto("200 ml Sahne", "sahne", 200, "ml", "Supporting")],
            Flags = [new FlaggedIngredientDto("Sahne", "Supporting", "WellTolerated", [], false, "High", lactoseFree,
                Contains: ["Milk"], Alternatives: [lactoseFree], CanonicalName: "sahne")],
        });
        _factory = new ProfileTestFactory(_query, _store);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public async Task NoSubstituteForEveryone_NamesWhoTheBestOneHelps()
    {
        var first = _store.GetAll()[0];
        _ = _store.Save(first.Id, "Robin", new IntoleranceSettings(false, true, true));
        _ = _store.Save(null, "Kim", new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Milk));
        using var client = _factory.CreateClient();

        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.Contains("class=\"partial-swap\"", html, StringComparison.Ordinal);
        Assert.Contains("Für Robin geht Laktosefreie Sahne, für Kim bleibt es ein Problem.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SubstituteForEveryone_ShowsNoPartialLine()
    {
        var first = _store.GetAll()[0];
        _ = _store.Save(first.Id, "Robin", new IntoleranceSettings(false, true, true));
        _ = _store.Save(null, "Alex", new IntoleranceSettings(false, true, true, AvoidLowLactose: true));
        using var client = _factory.CreateClient();

        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.DoesNotContain("class=\"partial-swap\"", html, StringComparison.Ordinal);
        Assert.Contains("Laktosefreie Sahne", html, StringComparison.Ordinal);
    }
}
