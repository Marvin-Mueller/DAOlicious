using DAOlicious.Data;
using DAOlicious.Domain;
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
        TestData.MakeDetail(TestData.ValidId, Verdict.Green) with { Ingredients = lines, Flags = [], SplitPicks = null };

    private static PersonProfile Person(string name, params string[] dislikes) => new("id-" + name, name, EatsAll) { Dislikes = dislikes };

    private static PersonProfile Mild(string name) => Person(name) with { Mild = true };

    [Fact]
    public void ADislikeThatGoesInLate_IsOfferedForThatPersonOnly()
    {
        var recipe = Recipe(Line("pasta"), Line("olive", At(3)));

        var split = Assert.Single(TasteSplits.For(recipe, [Person("Alex"), Person("Lena", "Oliven")]));

        Assert.Equal(("olive", "Lena", 3, false), (split.Original, split.Names, split.Point.Step, split.Picked));
        Assert.True(Assert.Single(TasteSplits.For(recipe with { SplitPicks = ["Olive"] }, [Person("Alex"), Person("Lena", "Oliven")])).Picked);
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

        Assert.Equal(["chili", "sambal"], TasteSplits.For(Recipe(Line("chili", At(4), hot: true), Line("sambal", At(5), hot: true)), table).Select(s => s.Original));
        Assert.Empty(TasteSplits.For(Recipe(Line("chili", hot: true), Line("sambal", At(5), hot: true)), table));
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
