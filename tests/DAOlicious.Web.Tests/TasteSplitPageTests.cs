using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Primitives;

namespace DAOlicious.Web.Tests;

/// <summary>A portion taken out for a taste on the pages (docs/features/split-portion.md): chosen, it is said while cooking, whatever text is cooked.</summary>
public sealed class TasteSplitPageTests : IDisposable
{
    private const string Said = "Die Portion für Lena abnehmen, bevor Oliven dazukommt.";
    private const string Written = "Kokosmilch nur leicht erwärmen.";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-taste-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly SubstitutePickStore _picks;
    private readonly ProfileTestFactory _factory;
    private readonly ProfileStore _people;
    private readonly string _lena;

    public TasteSplitPageTests()
    {
        var store = _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _ = store.Save(store.GetAll()[0].Id, "Robin", new IntoleranceSettings(false, true, true));
        _lena = store.Save(null, "Lena", new IntoleranceSettings(false, false, true), dislikes: ["Oliven"]).Id;
        _picks = new SubstitutePickStore(Path.Combine(_dir, SubstitutePickStore.FileName));
        _query.Setup(TestData.ValidId, Pasta());
        _query.WrittenVariants[TestData.ValidId] =
        [
            new(StoredVariant.OriginalBase, "0=Kokosmilch", Verdict.Green,
                [new(new("150 g Kokosmilch", "kokosmilch", 150, "g", "Supporting"), 0)],
                [], [Written, "Oliven einrühren."], [], null, null, null, null, false, "hash", "2026-12-08T10:00:00Z"),
        ];
        _factory = new ProfileTestFactory(_query, store);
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

    private static RecipeDetail Pasta()
    {
        var coconut = new SubstitutionDto("Kokosmilch", "Any", "Acceptable", "", Remaining: new LoadDto("WellTolerated", false, "None", [], []));
        return TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients =
            [
                new RecipeIngredientDto("150 g Crème fraîche", "crème fraîche", 150, "g", "Supporting"),
                new RecipeIngredientDto("Oliven", "olive", null, null, "Supporting", Split: new SplitPoint(2, SplitKind.Pot)),
            ],
            Flags = [new FlaggedIngredientDto("Crème fraîche", "Supporting", "WellTolerated", [], false, "High", coconut,
                Contains: ["Milk"], Alternatives: [coconut], CanonicalName: "crème fraîche")],
            Instructions = ["Crème fraîche erwärmen.", "Oliven einrühren."],
        };
    }

    private async Task<string> Page(string address)
    {
        using var client = _factory.CreateClient();
        return WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}{address}", UriKind.Relative)));
    }

    [Fact]
    public async Task Chosen_TheWrittenVersionStepsBack_AndCookingSaysIt()
    {
        Assert.Contains(Written, await Page("/cook"), StringComparison.Ordinal);

        _query.Setup(TestData.ValidId, Pasta() with { TastePicks = [_lena] });

        var cook = await Page("/cook");
        Assert.Contains(Said, cook, StringComparison.Ordinal);
        Assert.DoesNotContain(Written, cook, StringComparison.Ordinal);
        Assert.DoesNotContain(Written, await Page(""), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Chosen_CookingTheOriginalSaysItToo()
    {
        _query.Setup(TestData.ValidId, Pasta() with { TastePicks = [_lena] });
        using var client = _factory.CreateClient();

        var cook = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}/cook?version=original", UriKind.Relative)));

        Assert.Contains(Said, cook, StringComparison.Ordinal);
    }

    [Fact]
    public void Choice_KeepsTheSubstituteOfTheLine()
    {
        _ = _picks.Set(TestData.ValidId, "olive", "Zucchini");

        _ = Choose(("original", "olive"), ("taste", "true"), ("person", _lena), ("split", "true"));

        Assert.Equal("Zucchini", _picks.PickFor(TestData.ValidId)!("olive"));
        Assert.Empty(_picks.SplitsFor(TestData.ValidId));
        var detail = new RankedRecipeQuery(_query, new SubstituteExperienceStore(Path.Combine(_dir, SubstituteExperienceStore.FileName)), _picks).GetById(TestData.ValidId)!;
        Assert.Equal([_lena], detail.TastePicks);
        Assert.Null(detail.SplitPicks);

        _ = Choose(("original", "olive"), ("taste", "true"), ("person", _lena), ("split", "false"));
        Assert.Equal("Zucchini", Assert.Single(_picks.ForRecipe(TestData.ValidId)).Substitute);
    }

    [Fact]
    public void Choice_OnTheOriginalNextToOurVersion_IsKept_AndStaysThere()
    {
        // Our version carries no split points, so only the original can be checked.
        _query.Originals[TestData.ValidId] = Pasta();
        _query.Setup(TestData.ValidId, Pasta() with { Ingredients = [new RecipeIngredientDto("Oliven", "olive", null, null, "Supporting")], Own = new OwnVersionNote(1, 0) });

        _ = Choose(("original", "olive"), ("taste", "true"), ("person", _lena), ("split", "true"));
        Assert.Empty(_picks.ForRecipe(TestData.ValidId));

        var back = Choose(("original", "olive"), ("taste", "true"), ("person", _lena), ("split", "true"), ("version", "original"));
        Assert.True(Assert.Single(_picks.ForRecipe(TestData.ValidId)).Taste);
        Assert.Equal($"/recipe/{TestData.ValidId}?version=original#{SubstitutePicking.Anchor}", back);
    }

    [Fact]
    public void Choice_IsKeptForPeopleOfTheHouseholdOnly()
    {
        _ = Choose(("original", "olive"), ("taste", "true"), ("person", "somebody"), ("split", "true"));

        Assert.Empty(_picks.ForRecipe(TestData.ValidId));
    }

    private static RecipeDetail Splittable() =>
        Pasta() with { Ingredients = [Pasta().Ingredients[0] with { Split = new SplitPoint(1, SplitKind.Pot) }, Pasta().Ingredients[1]] };

    [Fact]
    public async Task NextToOurVersion_APortionThatChangesAmounts_IsNeitherOfferedNorKeptNorBought()
    {
        _query.Setup(TestData.ValidId, Splittable());
        Assert.Contains("data-split-offer", await Page(""), StringComparison.Ordinal);
        _ = Choose(("original", "crème fraîche"), ("split", "true"));
        var reader = new RankedRecipeQuery(_query, new SubstituteExperienceStore(Path.Combine(_dir, SubstituteExperienceStore.FileName)), _picks);
        Assert.Equal(["crème fraîche"], reader.GetById(TestData.ValidId)!.SplitPicks);

        _query.Originals[TestData.ValidId] = Splittable();
        _query.Setup(TestData.ValidId, Pasta() with { Own = new OwnVersionNote(1, 0) });

        // The shopping list and every page read the choice from the detail, so it rests for all of them.
        Assert.Null(reader.GetOriginal(TestData.ValidId)!.SplitPicks);
        Assert.DoesNotContain("data-split-offer", await Page("?version=original"), StringComparison.Ordinal);
        _picks.SetSplit(TestData.ValidId, "crème fraîche", split: false);
        _ = Choose(("original", "crème fraîche"), ("split", "true"), ("version", "original"));
        Assert.Empty(_picks.ForRecipe(TestData.ValidId));
    }

    private string Choose(params (string Name, string Value)[] fields)
    {
        var form = new FormCollection(fields.Append(("recipeId", TestData.ValidId)).ToDictionary(f => f.Item1, f => new StringValues(f.Item2)));
        return Assert.IsType<RedirectHttpResult>(SubstitutePicking.ChooseSplit(form, _query, _picks, _people)).Url;
    }
}
