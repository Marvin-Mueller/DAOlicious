using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Which rating lists do not know a recipe line (ADR 0070, docs/plans/unknown-lines.md): decided
/// in one place, <see cref="KnowledgeBase.GapOf"/>, and stored by the scorer as gap flags.
/// </summary>
public class KnowledgeGapTests
{
    private const string SighiFixture = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Brühe", "canonical_name": "brühe", "category": "Spices", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Karotte", "canonical_name": "karotte", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    [Theory]
    [InlineData("tomate", "Tomaten")] // exact histamine entry
    [InlineData("gemüsebrühe", "Gemüsebrühe")] // head of the compound
    [InlineData("karotte", "Karotten")] // on the list as well tolerated
    [InlineData("salz", "Salz")] // checked neutral food
    [InlineData("Wasser", "Wasser")] // neutral, case ignored
    [InlineData("glukosesirup", "Glukosesirup")] // label basics: sugars, starches, simple additives
    [InlineData("maltodextrin", "Maltodextrin")]
    [InlineData("stärke", "Stärke")]
    [InlineData("modifizierte stärke", "modifizierte Stärke")]
    [InlineData("ascorbinsäure", "Antioxidationsmittel: Ascorbinsäure")]
    [InlineData("e300", "E 300")]
    [InlineData("kohlensäure", "Kohlensäure")]
    [InlineData("jodsalz mit fluorid", "Jodsalz mit Fluorid")]
    public void Known_OnEveryAxis_IsNoGap(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("weizenmehl", "Weizenmehl")] // trait entry (gluten), no histamine entry
    [InlineData("frischmilch", "Frischmilch")] // lactose entry, no histamine entry
    public void KnownForAllergensOrLactose_ButNotOnTheHistamineList_IsAHistamineGap(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("sumach", "1 TL Sumach")]
    [InlineData("", "2 Prisen von dem da")]
    [InlineData("  ", "etwas")]
    [InlineData("proteindrink", "Proteindrink")] // only the trait-less guard entry "drink"
    [InlineData("brotaufstrich", "Brotaufstrich")] // only a trait-less guard entry
    [InlineData("citronensäure", "Säuerungsmittel: Citronensäure")] // judged differently, deliberately not neutral
    [InlineData("aroma", "Aroma")] // composition not on the label
    public void NoListKnowsIt_OrNoName_IsUnknown(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf(canonical, raw));

    [Fact]
    public void NeutralFoods_StateNoTraitOrLactose_InTheOtherLists()
    {
        // "Carries nothing to rate" must hold on every axis: a neutral name that a trait entry
        // flags (word part "weizen", "milch") would contradict itself.
        var traits = TraitMatcher.LoadEmbedded();
        var contradicting = NeutralFoods.Embedded.Names
            .Where(name => traits.Match(name, name) is var m
                && (m.Contains != FoodTraits.None || m.MayContain != FoodTraits.None || m.Lactose is not null and not LactoseLoad.None))
            .ToList();

        Assert.Empty(contradicting);
    }

    [Fact]
    public void Scorer_KeepsAnUnknownLine_AsALoadlessGapFlag()
    {
        var flag = Assert.Single(Scorer.CollectFlags([new RecipeIngredient("1 TL Sumach", "sumach", null, StructuralRole.Supporting, CookingContext.Any)]));

        Assert.Equal(KnowledgeGap.Unknown, flag.Gap);
        Assert.Equal("sumach", flag.CanonicalName);
        Assert.Equal(StructuralRole.Supporting, flag.Role);
        Assert.Equal(new IngredientLoad(ToleranceClass.WellTolerated, false, LactoseLoad.None, FoodTraits.None, FoodTraits.None), flag.Load);
        Assert.Null(flag.SuggestedSubstitution);
        Assert.Empty(flag.Candidates);
    }

    [Fact]
    public void Scorer_NamesALineWithoutName_ByItsRawText()
    {
        var flag = Assert.Single(Scorer.CollectFlags([new RecipeIngredient(" 2 Prisen von dem da ", "", null, StructuralRole.Garnish, CookingContext.Any)]));

        Assert.Equal(KnowledgeGap.Unknown, flag.Gap);
        Assert.Equal("2 Prisen von dem da", flag.DisplayName);
    }

    [Fact]
    public void Scorer_PutsAHistamineGap_OnTheTraitFlagOfTheSameLine()
    {
        var flag = Assert.Single(Scorer.CollectFlags([new RecipeIngredient("200 g Weizenmehl", "weizenmehl", null, StructuralRole.Defining, CookingContext.Any)]));

        Assert.Equal(KnowledgeGap.Histamine, flag.Gap);
        Assert.True(flag.Contains.HasFlag(FoodTraits.Gluten));
    }

    [Fact]
    public void Scorer_AddsNoFlag_ForKnownUnproblematicOrNeutralLines() =>
        Assert.Empty(Scorer.CollectFlags(
        [
            new RecipeIngredient("2 Karotten", "karotte", null, StructuralRole.Defining, CookingContext.Any),
            new RecipeIngredient("Salz", "salz", null, StructuralRole.Supporting, CookingContext.Any),
        ]));

    [Fact]
    public void GapFlags_NeverChangeTheVerdict()
    {
        var flags = Scorer.CollectFlags(
        [
            new RecipeIngredient("1 TL Sumach", "sumach", null, StructuralRole.Defining, CookingContext.Any),
            new RecipeIngredient("2 Karotten", "karotte", null, StructuralRole.Defining, CookingContext.Any),
        ]);
        var strict = new IntoleranceSettings(true, true, true, AvoidLowLactose: true, Avoid: FoodTraits.Gluten);

        var assessment = VerdictRule.Evaluate(flags, strict);

        Assert.Equal(Verdict.Green, assessment.Verdict);
        Assert.Empty(assessment.Flags);
    }

    [Fact]
    public void NeutralList_HasAReasonForEveryEntry()
    {
        Assert.True(NeutralFoods.Embedded.Count > 0);
        _ = Assert.Throws<InvalidOperationException>(() => NeutralFoods.LoadFromJson("""{"foods": [{"name": "eis"}]}"""));
    }
}
