using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>
/// A substitute the person does not tolerate stays refused when the recipe is shown in another
/// language: same verdict and same choice everywhere.
/// </summary>
public sealed class RefusedSubstituteLanguageTests
{
    private static readonly IntoleranceSettings NoSunflower =
        new(false, false, true, Avoid: FoodTraits.Peanut) { NotTolerated = ["Sonnenblumenkerne"] };

    private static readonly SubstitutionDto Sunflower = Sub("Sonnenblumenkernmus", "Sunflower seed butter", "Crema de pipas de girasol");
    private static readonly SubstitutionDto Pumpkin = Sub("Kürbiskernmus", "Pumpkin seed butter", "Crema de semillas de calabaza");

    public static TheoryData<string> Languages => ["de", "en", "es"];

    private static SubstitutionDto Sub(string german, string english, string spanish) =>
        new(german, "Any", "Acceptable", "", new LoadDto("WellTolerated", false, "None", [], []),
            ToDisplayNames: new Dictionary<string, string> { ["en"] = english, ["es"] = spanish });

    private static FlaggedIngredientDto PeanutButter(string language, params SubstitutionDto[] candidates) =>
        RecipeTranslations.Localize(
            new FlaggedIngredientDto("Erdnussbutter", "Defining", "WellTolerated", [], false, "None", candidates[0],
                Contains: ["Peanut"], Alternatives: candidates, CanonicalName: "erdnussbutter"),
            language == "de" ? ContentLanguage.Original : new ContentLanguage([language]));

    [Theory]
    [MemberData(nameof(Languages))]
    public void RefusedSubstitute_IsSkipped(string language)
    {
        var flag = PeanutButter(language, Sunflower, Pumpkin);
        var (verdict, _, flags, _) = RecipeEvaluation.Evaluate([flag], [NoSunflower]);

        Assert.Equal(Verdict.Yellow, verdict);
        Assert.Equal(flag.Alternatives![1], Assert.Single(flags).SuggestedSubstitution);
        Assert.False(SubstituteFit.For(flag, flag.Alternatives[0], [NoSunflower]).FitsAll);
        Assert.True(SubstituteFit.For(flag, flag.Alternatives[1], [NoSunflower]).FitsAll);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void OnlySubstituteRefused_IsRed(string language)
    {
        var (verdict, _, flags, _) = RecipeEvaluation.Evaluate([PeanutButter(language, Sunflower)], [NoSunflower]);

        Assert.Equal(Verdict.Red, verdict);
        Assert.Null(Assert.Single(flags).SuggestedSubstitution);
    }

    /// <summary>"Laktosefreier Rahm" does not contain the refused word, the German name does.</summary>
    [Theory]
    [InlineData("de")]
    [InlineData("de-CH")]
    public void SwissName_IsRefusedByTheGermanWord(string language)
    {
        var swap = new SubstitutionDto("Laktosefreie Sahne", "Any", "Good", "", new LoadDto("WellTolerated", false, "None", [], []),
            ToDisplayNames: new Dictionary<string, string> { ["de-CH"] = "Laktosefreier Rahm" });
        var flag = RecipeTranslations.Localize(
            new FlaggedIngredientDto("Sahne", "Defining", "WellTolerated", [], false, "High", swap, CanonicalName: "sahne"),
            language == "de" ? ContentLanguage.Original : new ContentLanguage([language]));
        var lactose = new IntoleranceSettings(false, true, true);

        Assert.Equal(language == "de" ? "Laktosefreie Sahne" : "Laktosefreier Rahm", flag.SuggestedSubstitution!.ToDisplay);
        Assert.Equal(Verdict.Yellow, RecipeEvaluation.Evaluate([flag], [lactose]).Verdict);
        Assert.Equal(Verdict.Red, RecipeEvaluation.Evaluate([flag], [lactose with { NotTolerated = ["Sahne"] }]).Verdict);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void HardToFindAlternativeRefused_IsNotOffered(string language)
    {
        var alternatives = PeanutButter(language, Sunflower, Pumpkin).Alternatives!;
        var find = new IngredientFind(0, "erdnussbutter", "Erdnussmus", alternatives);

        Assert.Equal([alternatives[1]], IngredientFinds.FittingAlternatives(find, [NoSunflower]));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void OtherLanguage_IsMatchedStrictly(string language)
    {
        var flag = PeanutButter(language, Sunflower);

        // "butter" is only a word of the English name, so it refuses nothing in any language.
        Assert.Equal(Verdict.Yellow, VerdictWith(flag, "Butter"));
        Assert.Equal(Verdict.Red, VerdictWith(flag, "sunflower seed butter"));
    }

    [Fact]
    public void Localize_Twice_KeepsTheGermanName()
    {
        var twice = RecipeTranslations.Localize(PeanutButter("en", Sunflower), new ContentLanguage(["es"])).SuggestedSubstitution!;

        Assert.Equal("Sonnenblumenkernmus", twice.GermanName);
        Assert.Equal("Crema de pipas de girasol", twice.ToDisplay);
    }

    private static Verdict VerdictWith(FlaggedIngredientDto flag, string refused) =>
        RecipeEvaluation.Evaluate([flag], [NoSunflower with { NotTolerated = [refused] }]).Verdict;
}
