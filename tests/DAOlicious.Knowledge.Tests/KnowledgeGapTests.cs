using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Which rating lists do not know a recipe line (ADR 0070, docs/features/unknown-lines.md): decided
/// in one place, <see cref="KnowledgeBase.GapOf"/>, and stored by the scorer as gap flags.
/// </summary>
public class KnowledgeGapTests
{
    private const string SighiFixture = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Brühe", "canonical_name": "brühe", "category": "Spices", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Gurke", "canonical_name": "gurke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Radieschen", "canonical_name": "radieschen", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    [Theory]
    [InlineData("tomate", "Tomaten")] // exact histamine entry
    [InlineData("gemüsebrühe", "Gemüsebrühe")] // head of the compound
    [InlineData("gurke", "Gurken")] // on the list as well tolerated
    [InlineData("salz", "Salz")] // checked neutral food
    [InlineData("Wasser", "Wasser")] // neutral, case ignored
    [InlineData("glukosesirup", "Glukosesirup")] // label basics: sugars, starches, simple additives
    [InlineData("maltodextrin", "Maltodextrin")]
    [InlineData("stärke", "Stärke")]
    [InlineData("modifizierte stärke", "modifizierte Stärke")]
    [InlineData("stärke modifiziert", "Stärke modifiziert")]
    [InlineData("maisstärke modifiziert", "Maisstärke modifiziert")]
    [InlineData("ascorbinsäure", "Antioxidationsmittel: Ascorbinsäure")]
    [InlineData("e300", "E 300")]
    [InlineData("kohlensäure", "Kohlensäure")]
    [InlineData("jodsalz mit fluorid", "Jodsalz mit Fluorid")]
    [InlineData("speisestärke", "1 EL Speisestärke")]
    public void Known_OnEveryAxis_IsNoGap(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("weizenmehl", "Weizenmehl")] // trait entry (gluten), no histamine entry
    [InlineData("frischmilch", "Frischmilch")] // lactose entry, no histamine entry
    [InlineData("pfeffer", "Salz und Pfeffer")] // checked spice: no allergen, not on the histamine list
    [InlineData("salz und pfeffer", "Salz und Pfeffer")]
    [InlineData("ingwer", "1 Stück Ingwer")]
    [InlineData("citronensäure", "Säuerungsmittel: Citronensäure")] // free of allergens, histamine lists disagree
    [InlineData("vanillepuddingpulver", "1 Pck. Vanillepuddingpulver")]
    public void KnownForAllergensOrLactose_ButNotOnTheHistamineList_IsAHistamineGap(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("asant", "1 Prise Asant")]
    [InlineData("", "2 Prisen von dem da")]
    [InlineData("  ", "etwas")]
    [InlineData("proteindrink", "Proteindrink")] // only the trait-less guard entry "drink"
    [InlineData("brotaufstrich", "Brotaufstrich")] // only a trait-less guard entry
    [InlineData("aroma", "Aroma")] // composition not on the label
    public void NoListKnowsIt_OrNoName_IsUnknown(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("olivenöl")] // "vegetable oils"
    [InlineData("zitronensaft")] // "citrus fruits"
    [InlineData("zucchini")] // "all other vegetables"
    [InlineData("pak choi")]
    [InlineData("basilikum")] // "kitchen herbs, fresh or dried"
    [InlineData("lorbeerblätter")]
    [InlineData("gelierzucker 2:1")] // head "zucker", the ratio is no word
    public void GroupEntriesOfTheHistamineList_KnowTheFood(string canonical)
    {
        var kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(GroupFixture, "[]"));

        Assert.Equal(KnowledgeGap.None, kb.GapOf(canonical, canonical));
    }

    [Fact]
    public void Lemon_TakesTheCitrusRating()
    {
        var kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(GroupFixture, "[]"));

        Assert.Equal(ToleranceClass.Avoid, kb.LookupProfile("zitrone", "1 Zitrone")?.Histamine.Class);
    }

    private const string GroupFixture = """
        [
          { "name": "Pflanzenöle", "canonical_name": "pflanzenöl", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zitrusfrüchte", "canonical_name": "zitrusfrucht", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Gemüse (alle übrigen)", "canonical_name": "gemüse allgemein", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Küchenkräuter", "canonical_name": "küchenkräuter", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zucker", "canonical_name": "zucker", "category": "Sweets", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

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
        var flag = Assert.Single(Scorer.CollectFlags([new RecipeIngredient("1 Prise Asant", "asant", null, StructuralRole.Supporting, CookingContext.Any)]));

        Assert.Equal(KnowledgeGap.Unknown, flag.Gap);
        Assert.Equal("asant", flag.CanonicalName);
        Assert.Equal(StructuralRole.Supporting, flag.Role);
        Assert.Equal(new IngredientLoad(ToleranceClass.WellTolerated, false, LactoseLoad.None, FoodTraits.None, FoodTraits.None), flag.Load);
        Assert.Null(flag.SuggestedSubstitution);
        Assert.Empty(flag.Candidates);
    }

    [Theory]
    [InlineData("1 EL gerösteter Sesam", "gerösteter sesam", "Gerösteter Sesam")] // the line's own casing
    [InlineData("1 Prise asant", "asant", "Asant")]
    [InlineData("1 Schuss Yuzusaft", "yuzu", "Yuzu")] // not in the line as such: canonical, capitalised
    public void Scorer_NamesAnUnknownLine_WithTheLinesOwnCasing(string raw, string canonical, string expected)
    {
        var flag = Assert.Single(Scorer.CollectFlags([new RecipeIngredient(raw, canonical, null, StructuralRole.Supporting, CookingContext.Any)]));

        Assert.Equal(expected, flag.DisplayName);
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
            new RecipeIngredient("1 Radieschen", "radieschen", null, StructuralRole.Defining, CookingContext.Any),
            new RecipeIngredient("Salz", "salz", null, StructuralRole.Supporting, CookingContext.Any),
        ]));

    [Fact]
    public void GapFlags_NeverChangeTheVerdict()
    {
        var flags = Scorer.CollectFlags(
        [
            new RecipeIngredient("1 Prise Asant", "asant", null, StructuralRole.Defining, CookingContext.Any),
            new RecipeIngredient("1 Gurke", "gurke", null, StructuralRole.Defining, CookingContext.Any),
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
