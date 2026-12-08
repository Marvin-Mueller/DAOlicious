using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Reading the stored scores and picking the variant for a party (wish 12e, ADR 0031 point 6).</summary>
public sealed class RecipeScoresTests
{
    private const string Json = """
        {"v":1,"coverage":1,"lines":[],"skipped":[],"negligible":[],
         "scores":{"original":{"nutri":"D","plate":["starch"]},"default":{"nutri":"C","plate":["vegetables","starch"]},"picks":[0]}}
        """;

    private static readonly IntoleranceSettings NoLactose = new(HistamineActive: false, LactoseActive: false, AssumeFresh: true);

    /// <summary>A cream flag (lactose high) with one lactose-free candidate.</summary>
    private static FlaggedIngredientDto Cream() => new(
        "Sahne", "Supporting", "WellTolerated", [], false, "High",
        new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", ""),
        Alternatives: [new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", "")],
        CanonicalName: "sahne");

    [Fact]
    public void Parse_ReadsBothVariantsAndPicks()
    {
        var scores = Assert.IsType<RecipeScores>(RecipeScores.Parse(Json));
        Assert.Equal(new RecipeScore('D', PlateParts.Starch, false), scores.Original);
        Assert.Equal(new RecipeScore('C', PlateParts.Vegetables | PlateParts.Starch, false), scores.Default);
        Assert.Equal([0], scores.DefaultPicks);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{\"v\":1,\"coverage\":0.5,\"lines\":[]}")]
    [InlineData("{\"scores\":{\"original\":{\"nutri\":\"Z\",\"plate\":[]},\"default\":{\"nutri\":\"A\",\"plate\":[]},\"picks\":[]}}")]
    [InlineData("not json")]
    public void Parse_MissingOrBrokenScores_IsNull(string? json) => Assert.Null(RecipeScores.Parse(json));

    [Fact]
    public void SamePicksAsTheDefault_ShowTheSubstitutedScore()
    {
        var scores = RecipeScores.Parse(Json)!;
        Assert.Equal(scores.Default, scores.For([Cream()], [IntoleranceSettings.Default]));
    }

    [Fact]
    public void NoSubstituteForTheParty_ShowsTheOriginalWithoutNote()
    {
        var scores = RecipeScores.Parse(Json)!;
        Assert.Equal(scores.Original, scores.For([Cream()], [NoLactose]));
    }

    [Fact]
    public void PartyPickingAnotherSubstitute_ShowsTheOriginalMarked()
    {
        // The party does not tolerate the default's lactose-free cream, so it gets the second candidate.
        var cream = Cream() with
        {
            Alternatives =
            [
                new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", ""),
                new SubstitutionDto("Hafer-Kochcreme", "Any", "Acceptable", ""),
            ],
        };
        var party = IntoleranceSettings.Default with { NotTolerated = ["Laktosefreie Sahne"] };
        var scores = RecipeScores.Parse(Json)!;
        Assert.Equal(scores.Original with { WithoutSubstitute = true }, scores.For([cream], [party]));
    }

    [Fact]
    public void FlagsThatNoLongerMatchThePicks_ShowTheOriginalMarked()
    {
        var scores = RecipeScores.Parse(Json)!;
        Assert.Equal(scores.Original with { WithoutSubstitute = true }, scores.For([Cream(), Cream()], [IntoleranceSettings.Default]));
    }
}
