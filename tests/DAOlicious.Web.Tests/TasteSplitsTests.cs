using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>"Take one portion out" for a dislike or "likes it mild" (docs/features/split-portion.md).</summary>
public sealed class TasteSplitsTests
{
    private static readonly IntoleranceSettings EatsAll = new(false, false, true);

    private static RecipeIngredientDto Line(string name, SplitPoint? split = null, bool hot = false, string role = "Supporting") =>
        new("1 " + name, name, 1, null, role, Tastes: hot ? ["hot"] : null, Split: split);

    private static SplitPoint At(int step, SplitKind kind = SplitKind.Pot) => new(step, kind);

    private static RecipeDetail Recipe(params RecipeIngredientDto[] lines) =>
        TestData.MakeDetail(TestData.ValidId, Verdict.Green) with { Ingredients = lines, Flags = [] };

    private static PersonProfile Person(string name, params string[] dislikes) => new("id-" + name, name, EatsAll) { Dislikes = dislikes };

    private static PersonProfile Mild(string name) => Person(name) with { Mild = true };

    [Fact]
    public void ADislikeThatGoesInLate_IsOfferedForThatPersonOnly()
    {
        var recipe = Recipe(Line("pasta"), Line("olive", At(3)));

        var split = Assert.Single(TasteSplits.For(recipe, [Person("Alex"), Person("Lena", "Oliven")]));

        Assert.Equal(("olive", "Lena", 3, false), (Assert.Single(split.Originals), split.Names, split.Point.Step, split.Picked));
        Assert.True(Assert.Single(TasteSplits.For(recipe with { TastePicks = ["id-Lena"] }, [Person("Alex"), Person("Lena", "Oliven")])).Picked);
    }

    /// <summary>A problem without its line could be the olive; one the steps name is known to be no line (ADR 0097).</summary>
    [Fact]
    public void AFlagThatFindsNoLine_TakesTheOfferAway_AFoodOfTheStepsDoesNot()
    {
        var recipe = Recipe(Line("pasta"), Line("olive", At(3)));
        var peanuts = new FlaggedIngredientDto("Erdnüsse", "Garnish", "Avoid", [], FreshnessDependent: false, "None", null, CanonicalName: "erdnüsse");
        PersonProfile[] table = [Person("Alex"), Person("Lena", "Oliven")];

        Assert.Empty(TasteSplits.For(recipe with { Flags = [peanuts] }, table));
        _ = Assert.Single(TasteSplits.For(recipe with { Flags = [peanuts with { NamedIn = "step" }] }, table));
    }

    [Fact]
    public void NobodyOrEveryoneOrOnePerson_NoOffer()
    {
        var recipe = Recipe(Line("olive", At(3)));

        Assert.Empty(TasteSplits.For(recipe, [Person("Alex"), Person("Lena")]));
        Assert.Empty(TasteSplits.For(recipe, [Person("Alex", "Oliven"), Person("Lena", "Oliven")]));
        Assert.Empty(TasteSplits.For(recipe, [Person("Lena", "Oliven")]));
    }

    [Fact]
    public void Mild_OnlyWhenEveryHotLineGoesInLate()
    {
        PersonProfile[] table = [Person("Alex"), Mild("Lena")];

        // One portion, taken out once: before the first hot line, and named with all of them.
        var hot = Recipe(Line("sambal", At(5), hot: true), Line("chili", At(4), hot: true));
        var split = Assert.Single(TasteSplits.For(hot, table));
        Assert.Equal((4, false), (split.Point.Step, split.Picked));
        Assert.Equal(["sambal", "chili"], split.Originals);
        Assert.Equal("Die Portion für Lena abnehmen, bevor Sambal oder Chili dazukommt.", split.TakeOutText(Texts.For(UiLanguage.German)));
        Assert.Empty(TasteSplits.Picked(hot with { TastePicks = ["id-Alex"] }, table));
        Assert.True(Assert.Single(TasteSplits.Picked(hot with { TastePicks = ["id-Lena"] }, table)).Picked);
        Assert.Empty(TasteSplits.For(Recipe(Line("chili", hot: true), Line("sambal", At(5), hot: true)), table));
    }

    [Fact]
    public void PeopleWhoMindDifferentLines_AreChosenApart()
    {
        var recipe = Recipe(Line("chili", At(4), hot: true), Line("sambal", At(5), hot: true)) with { TastePicks = ["id-Lena"] };

        var splits = TasteSplits.For(recipe, [Person("Alex"), Mild("Lena"), Person("Kim", "Sambal")]);

        Assert.Equal([("Lena", 4, true), ("Kim", 5, false)], splits.Select(s => (s.Names, s.Point.Step, s.Picked)));
    }

    [Fact]
    public void Choice_StaysWhenTheLinesChange()
    {
        var recipe = Recipe(Line("olive", At(4)), Line("kapern", At(3))) with { TastePicks = ["id-Lena"] };
        PersonProfile[] table = [Person("Alex"), Person("Lena", "Oliven", "Kapern")];
        Assert.Equal(["olive", "kapern"], Assert.Single(TasteSplits.Picked(recipe, table)).Originals);

        // Somebody at the table has a problem with one of the lines, or a dislike is new.
        Assert.Equal(["olive"], Assert.Single(TasteSplits.Picked(recipe with { Flags = [Flag("kapern")] }, table)).Originals);
        Assert.Equal(["olive"], Assert.Single(TasteSplits.Picked(recipe, [Person("Alex"), Person("Lena", "Oliven")])).Originals);
    }

    [Fact]
    public void WhoeverMindsTheSame_JoinsTheChosenPortion() =>
        Assert.Equal("Lena, Kim", Assert.Single(TasteSplits.Picked(Recipe(Line("olive", At(3))) with { TastePicks = ["id-Lena"] },
            [Person("Alex"), Person("Lena", "Oliven"), Person("Kim", "Oliven")])).Names);

    [Fact]
    public void ALineEveryoneMinds_IsNoReasonForAPortion() =>
        Assert.Empty(TasteSplits.For(Recipe(Line("sambal", At(5), hot: true)), [Mild("Lena"), Person("Kim", "Sambal")]));

    [Fact]
    public void WithinOneStep_ServingApartIsNotEnoughForWhatIsStirredIn()
    {
        var recipe = Recipe(Line("sesam", At(4, SplitKind.Serve)), Line("olive", At(4)));

        Assert.Equal(SplitKind.Pot, Assert.Single(TasteSplits.For(recipe, [Person("Alex"), Person("Lena", "Sesam", "Oliven")])).Point.At);
    }

    private static FlaggedIngredientDto Flag(string canonical, string? via = null) =>
        new(canonical, "Supporting", "Avoid", [], false, "None", null, CanonicalName: canonical, Via: via);

    [Theory]
    [InlineData("kapern", null)]
    [InlineData("olive", "own-recipe")]
    public void AProblemWithoutItsLine_NothingIsOffered(string name, string? via)
    {
        // The marks give up for all lines then, so an unmarked line can still be somebody's problem.
        var recipe = Recipe(Line("olive", At(3)), Line("pasta")) with { Flags = [Flag("pasta"), Flag(name, via)] };

        Assert.Empty(TasteSplits.For(recipe, [Person("Alex"), Person("Lena", "Oliven")]));
    }

    [Fact]
    public void ALineSomebodyDoesNotTolerate_OrLoadBearing_IsNotOffered()
    {
        PersonProfile[] table = [Person("Alex"), Person("Lena", "Oliven")];
        var flagged = Recipe(Line("olive", At(3))) with
        {
            Flags = [new FlaggedIngredientDto("Oliven", "Supporting", "Avoid", [], false, "None", null, CanonicalName: "olive")],
        };

        Assert.Empty(TasteSplits.For(flagged, table));
        Assert.Empty(TasteSplits.For(Recipe(Line("olive", At(3), role: "Defining")), table));
    }

    [Fact]
    public void ASecondLineOfTheFoodThatGoesInEarly_NoOffer() =>
        Assert.Empty(TasteSplits.For(Recipe(Line("olive", At(3)), Line("olive")), [Person("Alex"), Person("Lena", "Oliven")]));
}
