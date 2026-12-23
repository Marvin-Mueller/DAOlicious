using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>
/// "Take one portion out" picked for a recipe (docs/features/split-portion.md): the store keeps
/// one choice per line, the household's reader carries it on the detail, and the adapted
/// ingredient list shows the original for the others plus the separate portion.
/// </summary>
public sealed class SplitPickTests : IDisposable
{
    private static readonly IntoleranceSettings EatsAll = new(false, false, true);
    private static readonly IntoleranceSettings LactoseOnly = new(false, true, true);

    private static readonly SubstitutionDto Coconut = new("Kokosmilch", "Any", "Acceptable", "",
        Remaining: new LoadDto("WellTolerated", false, "None", [], []));

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-split-pick-" + Guid.NewGuid().ToString("N"));
    private readonly SubstitutePickStore _picks;

    public SplitPickTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _picks = new SubstitutePickStore(Path.Combine(_dir, SubstitutePickStore.FileName));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static RecipeDetail Pasta() => TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
    {
        Servings = 2,
        Ingredients =
        [
            new RecipeIngredientDto("150 g Crème fraîche", "crème fraîche", 150, "g", "Supporting", Split: new SplitPoint(4, SplitKind.Pot)),
            new RecipeIngredientDto("250 g Pasta", "pasta", 250, "g", "Defining"),
        ],
        Flags = [new FlaggedIngredientDto("Crème fraîche", "Supporting", "WellTolerated", [], false, "High", Coconut,
            Contains: ["Milk"], Alternatives: [Coconut], CanonicalName: "crème fraîche")],
    };

    [Fact]
    public void Store_SplitReplacesTheSubstitutePick_AndBack()
    {
        Assert.True(_picks.Set("pasta", "crème fraîche", "Kokosmilch"));
        _picks.SetSplit("pasta", "crème fraîche", split: true);

        Assert.Equal(["crème fraîche"], _picks.SplitsFor("pasta"));
        Assert.Null(_picks.PickFor("pasta"));

        Assert.True(_picks.Set("pasta", "crème fraîche", "Kokosmilch"));
        Assert.Empty(_picks.SplitsFor("pasta"));

        _picks.SetSplit("pasta", "crème fraîche", split: true);
        _picks.SetSplit("pasta", "crème fraîche", split: false);
        Assert.Empty(_picks.ForRecipe("pasta"));
    }

    [Fact]
    public void Store_ReadsAnOlderFileWithoutSplits()
    {
        File.WriteAllText(_picks.FilePath, """[{"recipeId":"pasta","original":"sahne","substitute":"Haferrahm"}]""");

        var pick = Assert.Single(_picks.ForRecipe("pasta"));
        Assert.False(pick.Split);
        Assert.Equal("Haferrahm", _picks.PickFor("pasta")!("sahne"));
    }

    [Fact]
    public void Reader_CarriesTheSplitOnTheDetail()
    {
        var inner = new FakeRecipeQuery();
        inner.Setup(TestData.ValidId, Pasta());
        var experience = new SubstituteExperienceStore(Path.Combine(_dir, SubstituteExperienceStore.FileName));
        var reader = new RankedRecipeQuery(inner, experience, _picks);
        Assert.Null(reader.GetById(TestData.ValidId)!.SplitPicks);

        _picks.SetSplit(TestData.ValidId, "crème fraîche", split: true);

        Assert.Equal(["crème fraîche"], reader.GetById(TestData.ValidId)!.SplitPicks);
    }

    [Fact]
    public void CanSplit_OnlyAFlagWhoseLinesAllCarryASplitPoint()
    {
        Assert.True(SubstitutePicking.CanSplit(Pasta(), "crème fraîche"));
        Assert.False(SubstitutePicking.CanSplit(Pasta(), "pasta"));
        var early = Pasta() with { Ingredients = [.. Pasta().Ingredients, new RecipeIngredientDto("50 g Crème fraîche", "crème fraîche", 50, "g", "Supporting")] };
        Assert.False(SubstitutePicking.CanSplit(early, "crème fraîche"));
    }

    [Fact]
    public void Picked_ForTheTable_WithTheAffectedShare()
    {
        var recipe = (Pasta() with { SplitPicks = ["crème fraîche"] }).EvaluatedFor([EatsAll, LactoseOnly]);
        var audience = new ActiveAudience("x", TextRef.Raw("x"), [Person("Alex", EatsAll), Person("Robin", LactoseOnly)], null, false);

        var split = Assert.Single(SplitLines.Picked(recipe, audience.People, audience.Guests)).Value;

        Assert.Equal("Robin", Assert.Single(split.Affected).Name);
        Assert.Equal("Kokosmilch", split.Portion?.ToDisplay);
        Assert.Equal(0.5, split.Share, 3);
        Assert.Empty(SplitLines.WithoutPicked(recipe, audience.People, audience.Guests).Flags);
    }

    [Fact]
    public void WithoutLeftOutLines_KeepsTheLineOnlyOnePortionGoesWithout()
    {
        var pasta = Pasta();
        pasta = pasta with { Flags = [pasta.Flags[0] with { SuggestedSubstitution = null, Alternatives = [] }] };
        ShoppingPerson[] people = [new("Alex", EatsAll), new("Robin", LactoseOnly)];

        var line = pasta.Ingredients.ToList().FindIndex(i => i.CanonicalName == "crème fraîche");
        Assert.Equal([line], LeftOutLines.IndexesFor(pasta, people));
        Assert.Empty(LeftOutLines.IndexesFor(pasta with { SplitPicks = ["crème fraîche"] }, people));
    }

    [Fact]
    public void Picked_GuestsCountWithTheOthers()
    {
        var recipe = (Pasta() with { SplitPicks = ["crème fraîche"] }).EvaluatedFor([EatsAll, LactoseOnly]);
        var audience = new ActiveAudience("x", TextRef.Raw("x"), [Person("Alex", EatsAll), Person("Robin", LactoseOnly)], null, false)
        {
            Guests = 2,
        };

        Assert.Equal(0.25, Assert.Single(SplitLines.Picked(recipe, audience.People, audience.Guests)).Value.Share, 3);
    }

    [Fact]
    public void ShareText_BothLinesToo_WhenAnotherProblemHasNoLine()
    {
        var pasta = Pasta() with { SplitPicks = ["crème fraîche"] };
        var recipe = (pasta with { Flags = [.. pasta.Flags, pasta.Flags[0] with { DisplayName = "Kapern", CanonicalName = "kapern" }] })
            .EvaluatedFor([EatsAll, LactoseOnly]);

        var text = Texts.For(UiLanguage.German).RecipeShare(recipe, "Alex und Robin",
            splits: SplitLines.Picked(recipe, [Person("Alex", EatsAll), Person("Robin", LactoseOnly)]), factor: 2);

        Assert.Contains("- 150 g Crème fraîche (ohne die Portion für Robin)", text, StringComparison.Ordinal);
        Assert.Contains("- Kapern", text, StringComparison.Ordinal);
        Assert.DoesNotContain("- Crème fraîche", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ShareText_BothLinesAsOnThePage()
    {
        var recipe = (Pasta() with { SplitPicks = ["crème fraîche"] }).EvaluatedFor([EatsAll, LactoseOnly]);
        var audience = new ActiveAudience("x", TextRef.Raw("x"), [Person("Alex", EatsAll), Person("Robin", LactoseOnly)], null, false);
        var splits = SplitLines.Picked(recipe, audience.People, audience.Guests);

        var text = Texts.For(UiLanguage.German).RecipeShare(recipe, "Alex und Robin",
            splits: splits);

        Assert.Contains("- 75 g Crème fraîche (ohne die Portion für Robin)\n  Für Robin: 75 g Kokosmilch statt Crème fraîche.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void PortionText_CountedLine_NamesTheAmount()
    {
        // "2 Eier" has no unit: the portion still says how many it gets, as the shopping list buys it.
        var recipe = (Pasta() with
        {
            SplitPicks = ["crème fraîche"],
            Ingredients =
            [
                new RecipeIngredientDto("2 Crème fraîche", "crème fraîche", 2, null, "Supporting", Split: new SplitPoint(4, SplitKind.Pot)),
            ],
        }).EvaluatedFor([EatsAll, LactoseOnly]);
        var audience = new ActiveAudience("x", TextRef.Raw("x"), [Person("Alex", EatsAll), Person("Robin", LactoseOnly)], null, false);
        var (flag, split) = Assert.Single(SplitLines.Picked(recipe, audience.People, audience.Guests));

        var text = SplitLines.PortionText(Texts.For(UiLanguage.German), recipe.Ingredients[0], flag, split, 1.0);

        Assert.Equal("Für Robin: 1 Kokosmilch statt Crème fraîche.", text);
    }

    [Fact]
    public void Picked_NoneWhenEveryoneIsAffected()
    {
        var recipe = (Pasta() with { SplitPicks = ["crème fraîche"] }).EvaluatedFor([LactoseOnly, LactoseOnly]);
        var audience = new ActiveAudience("x", TextRef.Raw("x"), [Person("Alex", LactoseOnly), Person("Robin", LactoseOnly)], null, false);

        Assert.Empty(SplitLines.Picked(recipe, audience.People, audience.Guests));
    }

    private static PersonProfile Person(string name, IntoleranceSettings settings) => new("id-" + name, name, settings);
}
