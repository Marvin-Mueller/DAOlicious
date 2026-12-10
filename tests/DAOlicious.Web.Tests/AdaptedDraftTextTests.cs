using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

public sealed class AdaptedDraftTextTests
{
    private static readonly Texts German = Texts.For(UiLanguage.German);

    private static RecipeIngredientDto Line(string raw, string canonical) => new(raw, canonical, null, null, "Main");

    private static FlaggedIngredientDto Flag(string name, SubstitutionDto? sub, string canonical) =>
        new(name, "main", "Avoid", ["HighHistamineContent"], false, "None", sub, CanonicalName: canonical);

    private static RecipeDetail Recipe(double ratio = 1.0) =>
        new("r1", "Rahmschnitzel", "https://example.org/rahmschnitzel", Verdict.Yellow, false,
            [Line("200 ml Rahm", "rahm"), Line("1 Zwiebel", "zwiebel")],
            [Flag("Rahm", new("Laktosefreier Rahm", "", "Equivalent", "", Ratio: ratio), "rahm")],
            ["Zwiebel anbraten.", "Rahm dazu und kurz köcheln."]);

    [Fact]
    public void Lines_PutTheSubstituteInPlace_WithoutTheOriginalInBrackets()
    {
        var recipe = Recipe();
        var adapted = AdaptedRecipe.For(recipe)!;

        Assert.Equal(["200 ml Laktosefreier Rahm", "1 Zwiebel"], AdaptedDraftText.Lines(recipe, adapted));
    }

    [Fact]
    public void Steps_ReplaceTheOriginal_AndKeepTheStepNote()
    {
        var adapted = AdaptedRecipe.For(Recipe(ratio: 0.5))!;

        Assert.Equal(
            ["Zwiebel anbraten.", "Laktosefreier Rahm (Menge × 0,5) dazu und kurz köcheln."],
            AdaptedDraftText.Steps(German, adapted));
    }

    [Fact]
    public void Steps_WithoutRatio_HaveNoNote()
    {
        var adapted = AdaptedRecipe.For(Recipe())!;

        Assert.Equal("Laktosefreier Rahm dazu und kurz köcheln.", AdaptedDraftText.Steps(German, adapted)[1]);
    }
}
