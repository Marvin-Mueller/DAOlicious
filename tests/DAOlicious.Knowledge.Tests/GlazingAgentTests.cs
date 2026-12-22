using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Shellac (E 904) counts for every meat-free diet, beeswax (E 901) only for vegans; sweets that may
/// be coated or coloured with animal products ask for the label (docs/knowledge-base/sources.md, GLZ).
/// </summary>
public sealed class GlazingAgentTests
{
    private const string SighiJson = """
        [
          { "name": "Wachs", "canonical_name": "bienenwachs", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    private static readonly IntoleranceSettings Nothing = new(false, false, true);

    [Theory]
    [InlineData("schellack", "Überzugsmittel: Schellack")]
    [InlineData("shellac", "Shellac")]
    [InlineData("e904", "Überzugsmittel E 904")]
    public void Shellac_IsAnInsectProduct(string canonical, string raw) =>
        Assert.Equal(FoodTraits.Insects, Kb.LookupProfile(canonical, raw)?.Contains);

    [Theory]
    [InlineData("bienenwachs", "Bienenwachs")]
    [InlineData("beeswax", "Beeswax")]
    [InlineData("e901", "Überzugsmittel E 901")]
    public void Beeswax_IsABeeProduct_WithoutTheSugarOfHoney(string canonical, string raw) =>
        Assert.Equal(FoodTraits.Honey, Kb.LookupProfile(canonical, raw)?.Contains);

    [Theory]
    [InlineData("bienenwachstuch")]
    [InlineData("bienenwachstücher")]
    [InlineData("schellackfreie glasur")]
    [InlineData("streusel")]
    public void NamesThatOnlyBorrowTheWord_CarryNothing(string canonical) =>
        Assert.Equal(FoodTraits.None, AllTraits(canonical));

    [Theory]
    [InlineData("zucker", "100 g Zucker (Streusel)")]
    [InlineData("zucker", "100 g Zucker, Streusel")]
    [InlineData("zimt-zucker-streusel", "Zimt-Zucker-Streusel")]
    [InlineData("butter-zucker-streusel", "Butter-Zucker-Streusel")]
    public void SugarForACrumble_IsNoSprinkle(string canonical, string raw)
    {
        var profile = Kb.LookupProfile(canonical, raw);

        Assert.False(((profile?.Contains | profile?.MayContain) ?? FoodTraits.None).HasFlag(FoodTraits.Insects));
    }

    [Fact]
    public void SugarSprinklesWrittenApart_AskToCheckTheLabel() =>
        Assert.True(AllTraits("zucker streusel").HasFlag(FoodTraits.Insects | FoodTraits.Honey));

    [Theory]
    [InlineData(Diet.Pescetarian)]
    [InlineData(Diet.Vegetarian)]
    [InlineData(Diet.Vegan)]
    public void Shellac_TurnsYellow_ForEveryMeatFreeDiet(Diet diet) =>
        Assert.Equal(Verdict.Yellow, Score("schellack", diet).Verdict);

    [Fact]
    public void Beeswax_TurnsYellowForVegans_WithPlantButter()
    {
        var assessment = Score("bienenwachs", Diet.Vegan);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Pflanzenbutter (Block)", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void Beeswax_StaysGreenForVegetarians() =>
        Assert.Equal(Verdict.Green, Score("bienenwachs", Diet.Vegetarian).Verdict);

    [Theory]
    [InlineData("zuckerstreusel", Diet.Vegetarian)]
    [InlineData("bunte streusel", Diet.Vegan)]
    [InlineData("liebesperlen", Diet.Vegan)]
    [InlineData("streudekor", Diet.Vegetarian)]
    [InlineData("rote zuckerschrift", Diet.Vegetarian)]
    [InlineData("gummibärchen", Diet.Vegetarian)]
    public void SweetsAndDecorations_AskToCheckTheLabel(string canonical, Diet diet)
    {
        var assessment = Score(canonical, diet);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.True(assessment.Flags.Single().SuggestedSubstitution?.LabelCheck);
    }

    [Theory]
    [InlineData("vegane zuckerstreusel")]
    [InlineData("vegane gummibärchen")]
    public void VeganSweets_HoldNoAnimalProduct(string canonical) =>
        Assert.Equal(FoodTraits.None, AllTraits(canonical) & DietRules.Excludes(Diet.Vegan));

    [Fact]
    public void ACakeWithSprinkles_KeepsItsWheat() =>
        Assert.True(AllTraits("zuckerstreuselkuchen").HasFlag(FoodTraits.Wheat | FoodTraits.Insects));

    private static FoodTraits AllTraits(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical);
        return (profile?.Contains | profile?.MayContain) ?? FoodTraits.None;
    }

    private static RecipeAssessment Score(string canonical, Diet diet) =>
        new RecipeScorer(Kb, Kb).Score(
            [new RecipeIngredient($"20 g {canonical}", canonical, null, StructuralRole.Supporting, CookingContext.Any)],
            Nothing with { Diet = diet });
}
