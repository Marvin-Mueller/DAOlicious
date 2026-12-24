using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>
/// "One pot, two portions" on the recipe page (ADR 0076, docs/features/split-portion.md): the "why?"
/// row offers to take the affected person's portion out before the line goes in.
/// </summary>
public sealed class SplitOfferTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-split-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileStore _store;
    private readonly ProfileTestFactory _factory;

    public SplitOfferTests()
    {
        _store = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        var coconut = new SubstitutionDto("Kokosmilch", "Any", "Acceptable", "",
            Remaining: new LoadDto("WellTolerated", false, "None", [], []));
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients =
            [
                new RecipeIngredientDto("150 g Crème fraîche", "crème fraîche", 150, "g", "Supporting", Split: new SplitPoint(4, SplitKind.Pot)),
                new RecipeIngredientDto("250 g Pasta", "pasta", 250, "g", "Defining"),
            ],
            Flags = [new FlaggedIngredientDto("Crème fraîche", "Supporting", "WellTolerated", [], false, "High", coconut,
                Contains: ["Milk"], Alternatives: [coconut], CanonicalName: "crème fraîche")],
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

    private async Task<string> Page(params (string Name, IntoleranceSettings Settings)[] people)
    {
        var first = _store.GetAll()[0];
        _ = _store.Save(first.Id, people[0].Name, people[0].Settings);
        foreach (var (name, settings) in people.Skip(1))
        {
            _ = _store.Save(null, name, settings);
        }

        using var client = _factory.CreateClient();
        return await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));
    }

    [Fact]
    public async Task OnlyOneAvoidsLactose_OffersTheirPortion()
    {
        var html = await Page(("Alex", new IntoleranceSettings(false, false, true)), ("Robin", new IntoleranceSettings(false, true, true)));

        Assert.Contains("data-split-offer", html, StringComparison.Ordinal);
        Assert.Contains("Oder: die Portion für Robin vor Schritt 4 abnehmen.", html, StringComparison.Ordinal);
        Assert.Contains("Für Robin: Kokosmilch statt Crème fraîche.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Picked_AdaptedListShowsTheOthersShareAndThePortion()
    {
        var detail = _query.GetById(TestData.ValidId)!;
        _query.Setup(TestData.ValidId, detail with { Servings = 2, SplitPicks = ["crème fraîche"] });

        var html = await Page(("Alex", new IntoleranceSettings(false, false, true)), ("Robin", new IntoleranceSettings(false, true, true)));

        Assert.Contains("data-split-line", html, StringComparison.Ordinal);
        Assert.Contains("amount-line__qty\">75 g</span>", html, StringComparison.Ordinal); // the others' half of 150 g
        Assert.Contains("ohne die Portion für Robin", html, StringComparison.Ordinal);
        Assert.Contains("Für Robin: 75 g Kokosmilch statt Crème fraîche.", html, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"split-unpick\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NotPicked_OffersThePick()
    {
        var html = await Page(("Alex", new IntoleranceSettings(false, false, true)), ("Robin", new IntoleranceSettings(false, true, true)));

        Assert.Contains("data-testid=\"split-pick\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-split-line", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryoneAvoidsLactose_NoSplit()
    {
        var html = await Page(("Alex", new IntoleranceSettings(false, true, true)), ("Robin", new IntoleranceSettings(false, true, true)));

        Assert.DoesNotContain("data-split-offer", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MilkAllergy_NoSplit()
    {
        var html = await Page(("Alex", new IntoleranceSettings(false, false, true)), ("Kim", new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Milk)));

        Assert.DoesNotContain("data-split-offer", html, StringComparison.Ordinal);
    }

    /// <summary>No label warns about banana or avocado, but a latex cross-reaction can be as severe.</summary>
    [Fact]
    public void AllergyTraits_AreTheTraitsALabelNamesAsTraces_AndTheCrossReactions() =>
        Assert.Equal(AllergyTraits.All & ~(FoodTraits.LatexFruits | FoodTraits.LtpFoods), TraitText.Traceable.Aggregate(FoodTraits.None, (all, t) => all | t));
}
