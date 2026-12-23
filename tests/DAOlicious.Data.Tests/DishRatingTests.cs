using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Menu dishes are rated from stored flags like recipes, then narrowed to two answers.</summary>
public sealed class DishRatingTests
{
    /// <summary>Tomato is load-bearing and histamine "Avoid" without a substitute; parmesan is only likely.</summary>
    private const string Flags = """
        [{"display_name": "Tomate", "canonical_name": "tomate", "role": "defining", "histamine_class": "Avoid", "lactose": "None"},
         {"display_name": "Parmesan", "canonical_name": "Parmesan", "role": "supporting", "histamine_class": "Avoid", "lactose": "Low"}]
        """;

    [Theory]
    [InlineData(0, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void DishFromBeforeTheRyeTrait_AsksAboutRye(int flagsVersion, bool asks)
    {
        const string rolls = """[{"display_name": "Brötchen", "canonical_name": "brötchen", "role": "supporting", "histamine_class": "WellTolerated", "lactose": "None", "contains": ["Gluten", "Wheat"]}]""";
        var noRye = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Rye };

        Assert.Equal(asks, DishRating.For(rolls, [], [], [noRye], flagsVersion).Points.Count > 0);
    }

    [Fact]
    public void DescribedLoadBearingProblem_IsProbablyNot_WithLikelyPointsMarked()
    {
        var result = DishRating.For(Flags, ["Parmesan"], [], [IntoleranceSettings.Default], RecipeDbSchema.FlagsVersion);

        Assert.Equal(DishAnswer.ProbablyNot, result.Answer);
        Assert.Equal([new("Tomate", false, true, "tomate"), new("Parmesan", true, CanonicalName: "Parmesan")], result.Points);
    }

    [Fact]
    public void SameFlagOnlyLikely_IsAsk_AndNoFlagsAtAllIsAskToo()
    {
        Assert.Equal(DishAnswer.Ask, DishRating.For(Flags, ["tomate", "Parmesan"], [], [], RecipeDbSchema.FlagsVersion).Answer);
        Assert.Equal(DishAnswer.Ask, DishRating.For("[]", [], [], [], RecipeDbSchema.FlagsVersion).Answer);
    }

    [Fact]
    public void OwnExperienceOnAMainLine_IsProbablyNot_OnALikelyLineOnlyAsk()
    {
        // Nobody flags Steinpilz from the list, but this person does not tolerate it.
        var party = new[] { IntoleranceSettings.Default with { NotTolerated = ["Steinpilz"] } };
        DishLine[] lines = [new("steinpilz", "Defining"), new("Butter", "Supporting")];

        var main = DishRating.For("[]", [], lines, party, RecipeDbSchema.FlagsVersion);
        var likely = DishRating.For("[]", [], [new("Butter", "Supporting", Likely: true)], [IntoleranceSettings.Default with { NotTolerated = ["Butter"] }], RecipeDbSchema.FlagsVersion);

        Assert.Equal(DishAnswer.ProbablyNot, main.Answer);
        Assert.Equal(new DishPoint("Steinpilz", false, true, "steinpilz"), Assert.Single(main.Points));
        Assert.Equal(DishAnswer.Ask, likely.Answer);
        Assert.True(Assert.Single(likely.Points).Likely);
    }

    [Fact]
    public void OwnExperienceOnALikelyLineTheIngestDidNotFlag_StaysLikely()
    {
        // Zucker is a likely dessert line that no list flags, so it is not in the stored likely names.
        var party = new[] { IntoleranceSettings.Default with { NotTolerated = ["Zucker"] } };
        DishLine[] lines = [new("Rahm", "Defining"), new("Zucker", "Supporting", Likely: true)];

        var result = DishRating.For("[]", [], lines, party, RecipeDbSchema.FlagsVersion);

        Assert.Equal(DishAnswer.Ask, result.Answer);
        Assert.Equal(new DishPoint("Zucker", Likely: true, CanonicalName: "Zucker"), Assert.Single(result.Points));
    }

    [Fact]
    public void PointNames_FollowTheShownLanguage()
    {
        const string Translated = """
            [{"display_name": "Tomate", "display_names": {"en": "Tomato"}, "canonical_name": "tomate", "role": "defining", "histamine_class": "Avoid", "lactose": "None"}]
            """;

        var result = DishRating.For(Translated, [], [], [], RecipeDbSchema.FlagsVersion, new ContentLanguage(["en"]));

        Assert.Equal("Tomato", Assert.Single(result.Points).Name);
    }

    [Fact]
    public void Eaten_KeepsTheNamedFoodsWithTheirLoads_AndNoOthers()
    {
        var foods = DishRating.Eaten(Flags, ["TOMATE", "Reis"]);

        Assert.Equal(["TOMATE", "Reis"], foods.Select(f => f.Name));
        Assert.Equal(DishRating.Eaten(Flags, ["tomate"])[0].Loads, foods[0].Loads);
        Assert.NotEqual(foods[1].Loads, foods[0].Loads);
    }
}
