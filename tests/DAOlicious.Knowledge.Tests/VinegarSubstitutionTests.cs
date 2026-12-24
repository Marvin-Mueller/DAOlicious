using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The histamine list rates wine, sherry and balsamic vinegar as "avoid" and spirit vinegar as
/// well tolerated, so every high-histamine vinegar gets spirit vinegar as a swap, in any context
/// but never on a line that defines the dish. Rice, malt and tarragon vinegar go by plain "Essig".
/// Balsamic cream and spirit vinegar itself get none.
/// </summary>
public sealed class VinegarSubstitutionTests
{
    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Essig", "canonical_name": "essig", "category": "Spices", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Weinessig", "canonical_name": "weinessig", "category": "Spices", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Rotweinessig", "canonical_name": "rotweinessig", "category": "Spices", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Apfelessig", "canonical_name": "apfelessig", "category": "Spices", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Aceto balsamico", "canonical_name": "aceto balsamico di modena", "category": "Spices", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Branntweinessig", "canonical_name": "branntweinessig", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Weingeistessig", "canonical_name": "weingeistessig", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Eisessig", "canonical_name": "eisessig", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    private static readonly IntoleranceSettings Histamine = new(true, false, true);

    [Theory]
    [InlineData("essig")]
    [InlineData("weinessig")]
    [InlineData("rotweinessig")]
    [InlineData("weißweinessig")]
    [InlineData("sherryessig")]
    [InlineData("champagneressig")]
    [InlineData("apfelessig")]
    [InlineData("kräuteressig")]
    [InlineData("balsamico")]
    [InlineData("aceto balsamico")]
    [InlineData("weißer balsamico")]
    [InlineData("balsamico di modena")]
    [InlineData("balsamicoessig")]
    [InlineData("balsamico-essig")]
    [InlineData("balsamessig")]
    [InlineData("weißer balsamicoessig")]
    [InlineData("balsamicoessig weiß")]
    [InlineData("heller balsamico-essig")]
    [InlineData("dunkler balsamessig")]
    [InlineData("aceto balsamico bianco")]
    [InlineData("weißer aceto balsamico")]
    [InlineData("balsamico weiß")]
    [InlineData("balsamico hell")]
    [InlineData("balsamico dunkel")]
    [InlineData("balsamico rosso")]
    [InlineData("aceto balsamico di modena igp")]
    [InlineData("rotwein-essig")]
    [InlineData("weißwein-essig")]
    [InlineData("sherry-essig")]
    [InlineData("champagner-essig")]
    [InlineData("sektessig")]
    [InlineData("proseccoessig")]
    [InlineData("prosecco-essig")]
    [InlineData("portwein-essig")]
    [InlineData("reiswein-essig")]
    [InlineData("marsalaessig")]
    [InlineData("madeiraessig")]
    [InlineData("cidreessig")]
    [InlineData("cidre-essig")]
    [InlineData("apfelweinessig")]
    [InlineData("apfelwein-essig")]
    [InlineData("bieressig")]
    [InlineData("bier-essig")]
    [InlineData("reisessig")]
    [InlineData("reis-essig")]
    [InlineData("weißer reisessig")]
    [InlineData("reisweinessig")]
    [InlineData("estragonessig")]
    [InlineData("estragon-essig")]
    [InlineData("schwarzer reisessig")]
    [InlineData("chinkiang-essig")]
    [InlineData("kurozu")]
    [InlineData("kräuter-essig")]
    [InlineData("dillessig")]
    [InlineData("rosmarin-essig")]
    [InlineData("thymianessig")]
    [InlineData("basilikumessig")]
    [InlineData("salbeiessig")]
    [InlineData("knoblauch-essig")]
    [InlineData("bärlauchessig")]
    [InlineData("malzessig")]
    [InlineData("malz-essig")]
    [InlineData("gerstenmalzessig")]
    [InlineData("whiskyessig")]
    [InlineData("whisky-essig")]
    [InlineData("whiskeyessig")]
    [InlineData("cognacessig")]
    [InlineData("rum-essig")]
    [InlineData("apfel-essig")]
    [InlineData("apfel essig")]
    [InlineData("cideressig")]
    [InlineData("cider-essig")]
    [InlineData("apfelcidre-essig")]
    [InlineData("apfelcider-essig")]
    public void Vinegar_GetsSpiritVinegar_InAnyContext(string canonical)
    {
        foreach (var context in Enum.GetValues<CookingContext>())
        {
            var swap = Assert.Single(Kb.FindAll(canonical, canonical, context), s => s.ToDisplay == "Branntweinessig");
            Assert.True(swap.Fixes!.Histamine);
            Assert.True(swap.NotWhenDefining);
            Assert.Equal(SubstitutionQuality.Noticeable, swap.Quality);
        }
    }

    [Theory]
    [InlineData("balsamicocreme")]
    [InlineData("balsamico-creme")]
    [InlineData("crema di balsamico")]
    [InlineData("weiße balsamico-creme")]
    [InlineData("branntweinessig")]
    [InlineData("branntwein-essig")]
    [InlineData("branntwein essig")]
    [InlineData("weingeist-essig")]
    [InlineData("weingeist essig")]
    public void CreamAndMildVinegars_GetNoSpiritVinegar(string canonical) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, canonical, CookingContext.Any), s => s.ToDisplay == "Branntweinessig");

    [Theory]
    [InlineData("balsamico di modena")]
    [InlineData("aceto balsamico di modena igp")]
    [InlineData("balsamico weiß")]
    [InlineData("balsamico weiss")]
    [InlineData("balsamico hell")]
    [InlineData("balsamico dunkel")]
    [InlineData("balsamico rosso")]
    public void BalsamicNames_AreTheListsBalsamic(string canonical)
    {
        // Without the alias the name finds only its sulphite trait and its histamine stays a gap.
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, canonical)!.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("rotwein-essig", "2 EL Rotwein-Essig")]
    [InlineData("weißwein-essig", "2 EL Weißwein-Essig")]
    [InlineData("sherry-essig", "2 EL Sherry-Essig")]
    public void HyphenatedVinegar_IsNoWine(string canonical, string raw)
    {
        var profile = Kb.LookupProfile(canonical, raw)!;

        Assert.Equal(ToleranceClass.Avoid, profile.Histamine.Class);
        Assert.False(profile.Contains.HasFlag(FoodTraits.Alcohol));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Sulphites));
        Assert.DoesNotContain(Kb.FindAll(canonical, raw, CookingContext.Any), s => s.ToDisplay.Contains("saft", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("sherryessig")]
    [InlineData("champagneressig")]
    [InlineData("champagner-essig")]
    [InlineData("sektessig")]
    [InlineData("proseccoessig")]
    [InlineData("prosecco-essig")]
    [InlineData("portwein-essig")]
    [InlineData("reiswein-essig")]
    [InlineData("marsalaessig")]
    [InlineData("madeiraessig")]
    [InlineData("cidreessig")]
    [InlineData("cidre-essig")]
    [InlineData("apfelweinessig")]
    [InlineData("apfelwein-essig")]
    [InlineData("reisessig")]
    [InlineData("reis-essig")]
    [InlineData("reisweinessig")]
    [InlineData("whiskyessig")]
    [InlineData("whisky-essig")]
    [InlineData("whiskeyessig")]
    [InlineData("whiskey-essig")]
    [InlineData("cognacessig")]
    [InlineData("cognac-essig")]
    [InlineData("rumessig")]
    [InlineData("rum-essig")]
    [InlineData("cideressig")]
    [InlineData("apfelcidre-essig")]
    [InlineData("apfelcidreessig")]
    public void VinegarNamedAfterADrink_OnlyMayContainSulphites(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical)!;

        Assert.Equal(FoodTraits.None, profile.Contains);
        Assert.Equal(FoodTraits.Sulphites, profile.MayContain);
    }

    [Theory]
    [InlineData("bieressig")]
    [InlineData("bier-essig")]
    [InlineData("malzessig")]
    [InlineData("malz-essig")]
    [InlineData("gerstenmalzessig")]
    [InlineData("gerstenmalz-essig")]
    public void BeerAndMaltVinegar_KeepTheGluten_ButNotTheAlcohol(string canonical)
    {
        Assert.Equal(FoodTraits.Gluten, Kb.LookupProfile(canonical, canonical)!.Contains);

        // Beer's own swap makes no sense for a vinegar.
        var swaps = Kb.FindAll(canonical, canonical, CookingContext.Any);
        Assert.DoesNotContain(swaps, s => s.ToDisplay == "Glutenfreies Bier");
        Assert.True(swaps.Single(s => s.ToDisplay == "Branntweinessig").Fixes!.Traits.HasFlag(FoodTraits.Gluten));
    }

    [Theory]
    [InlineData("reisessig")]
    [InlineData("reis-essig")]
    [InlineData("reis essig")]
    [InlineData("japanischer reisessig")]
    [InlineData("reisweinessig")]
    [InlineData("reiswein-essig")]
    public void RiceVinegar_ReadsTheSameUnderEveryName(string canonical)
    {
        // "Reisessig" also ends in "Eisessig" (acetic acid), which is well tolerated.
        var profile = Kb.LookupProfile(canonical, canonical)!;

        Assert.Equal(ToleranceClass.Avoid, profile.Histamine.Class);
        Assert.Equal(FoodTraits.Sulphites, profile.MayContain);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("apfel-essig", ToleranceClass.Uncertain)]
    [InlineData("branntwein-essig", ToleranceClass.WellTolerated)]
    [InlineData("eisessig", ToleranceClass.WellTolerated)]
    [InlineData("malz-essig", ToleranceClass.Avoid)]
    public void HyphenatedVinegar_IsRatedLikeTheJoinedName(string canonical, ToleranceClass expected)
    {
        var profile = Kb.LookupProfile(canonical, canonical)!;

        Assert.Equal(expected, profile.Histamine.Class);
        Assert.False(profile.Contains.HasFlag(FoodTraits.Alcohol));
        Assert.False(profile.Contains.HasFlag(FoodTraits.Fructose));
    }

    [Theory]
    [InlineData("apfelessig", ToleranceClass.Uncertain)]
    [InlineData("apfel-essig", ToleranceClass.Uncertain)]
    [InlineData("apfel essig", ToleranceClass.Uncertain)]
    [InlineData("naturtrüber apfelessig", ToleranceClass.Uncertain)]
    [InlineData("naturtrüber apfel-essig", ToleranceClass.Uncertain)]
    [InlineData("naturtrüber apfel essig", ToleranceClass.Uncertain)]
    [InlineData("branntweinessig", ToleranceClass.WellTolerated)]
    [InlineData("branntwein-essig", ToleranceClass.WellTolerated)]
    [InlineData("branntwein essig", ToleranceClass.WellTolerated)]
    [InlineData("weingeist-essig", ToleranceClass.WellTolerated)]
    [InlineData("weingeist essig", ToleranceClass.WellTolerated)]
    public void ListedVinegar_ReadsTheSameInEverySpelling(string canonical, ToleranceClass expected)
    {
        var profile = Kb.LookupProfile(canonical, "2 EL " + canonical)!;

        Assert.Equal(expected, profile.Histamine.Class);
        Assert.Equal(FoodTraits.None, profile.Contains | profile.MayContain);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, "2 EL " + canonical));
    }

    [Theory]
    [InlineData("zwiebel essig")]
    [InlineData("apfel - essig")]
    [InlineData("apfel, essig")]
    public void AnotherFoodBeforeTheVinegar_LeavesItPlainVinegar(string canonical) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, canonical)!.Histamine.Class);

    [Theory]
    [InlineData("gurke", "Gurke, Apfel, Essig", FoodTraits.Fructose | FoodTraits.Sorbitol | FoodTraits.BirchPollenFoods)]
    [InlineData("rosinen", "Rosinen, Rum, Essig", FoodTraits.Alcohol)]
    [InlineData("zwiebel", "Zwiebel, Rotwein, Essig", FoodTraits.Alcohol)]
    [InlineData("zwiebel", "Zwiebel, Bier, Essig", FoodTraits.Alcohol | FoodTraits.Gluten)]
    public void FoodListedBeforeTheVinegar_KeepsItsTraits(string canonical, string raw, FoodTraits expected) =>
        Assert.Equal(expected, Kb.LookupProfile(canonical, raw)!.Contains & expected);

    [Fact]
    public void RiceListedBeforeTheVinegar_IsNoRiceVinegar() =>
        Assert.False(Kb.LookupProfile("reis", "Reis, Essig, Zucker")?.MayContain.HasFlag(FoodTraits.Sulphites) ?? false);

    [Theory]
    [InlineData("estragonessig")]
    [InlineData("estragon-essig")]
    [InlineData("estragon essig")]
    public void TarragonVinegar_SwapAlsoSolvesTheSalicylates(string canonical)
    {
        var swap = Kb.FindAll(canonical, canonical, CookingContext.Any).Single(s => s.ToDisplay == "Branntweinessig");

        Assert.True(swap.Fixes!.Histamine);
        Assert.Equal(FoodTraits.Salicylates | FoodTraits.Sulphites, swap.Fixes.Traits & (FoodTraits.Salicylates | FoodTraits.Sulphites));
    }

    [Fact]
    public void DressingVinegar_TurnsYellow()
    {
        var assessment = Score(Line(StructuralRole.Supporting));

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Branntweinessig", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void VinegarDefiningTheDish_KeepsNoSwap()
    {
        var flag = Score(Line(StructuralRole.Defining)).Flags.Single();

        Assert.Null(flag.SuggestedSubstitution);
        Assert.DoesNotContain(flag.Alternatives!, s => s.ToDisplay == "Branntweinessig");
    }

    [Fact]
    public void Repository_ReadsNotWhenDefining()
    {
        var entries = SubstitutionRepository.LoadFromJson("""
            [
              { "fromCanonical": "a", "toDisplay": "B", "context": "Any", "quality": "Noticeable", "note": "", "fixes": ["Histamine"], "notWhenDefining": true },
              { "fromCanonical": "c", "toDisplay": "D", "context": "Any", "quality": "Noticeable", "note": "", "fixes": ["Histamine"] }
            ]
            """);

        Assert.True(entries[0].ToDomain().NotWhenDefining);
        Assert.False(entries[1].ToDomain().NotWhenDefining);
    }

    private static RecipeIngredient Line(StructuralRole role) =>
        new("2 EL Rotweinessig", "rotweinessig", null, role, CookingContext.Sauce);

    private static RecipeAssessment Score(RecipeIngredient ingredient) =>
        new RecipeScorer(Kb, Kb).Score([ingredient], Histamine);
}
