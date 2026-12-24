using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The histamine list rates bacon, raw ham, salami, mortadella, chorizo and cervelat "avoid", cooked ham and fresh chicken well
/// tolerated. Cooked ham comes first but stays pork; chicken is the one for people who avoid
/// pork as well. Never where the cured meat defines the dish.
/// </summary>
public sealed class CuredMeatSubstitutionTests
{
    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Speck", "canonical_name": "speck", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Rohschinken", "canonical_name": "rohschinken", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Salami", "canonical_name": "salami", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Mortadella", "canonical_name": "mortadella", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Chorizo", "canonical_name": "chorizo", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Cervelat", "canonical_name": "cervelat", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Kochschinken", "canonical_name": "kochschinken", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Huhn (frisch)", "canonical_name": "hähnchenbrust", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    private static readonly IntoleranceSettings Histamine = new(true, false, true);

    [Theory]
    [InlineData("speck")]
    [InlineData("speckwürfel")]
    [InlineData("speckwürfeli")]
    [InlineData("specktranche")]
    [InlineData("bratspeck")]
    [InlineData("räucherspeck")]
    [InlineData("rohschinken")]
    [InlineData("parmaschinken")]
    [InlineData("serranoschinken")]
    [InlineData("serrano-schinken")]
    [InlineData("luftgetrockneter schinken")]
    [InlineData("schwarzwälder schinken")]
    [InlineData("rauchschinken")]
    [InlineData("landrauchschinken")]
    [InlineData("prosciutto")]
    [InlineData("salami")]
    [InlineData("mailänder salami")]
    [InlineData("mortadella")]
    [InlineData("chorizo")]
    [InlineData("scharfe chorizo")]
    [InlineData("cervelat")]
    [InlineData("cervelas")]
    public void CuredMeat_GetsCookedHamFirst_ThenChicken(string canonical)
    {
        var swaps = HistamineSwaps(canonical);

        Assert.Equal(["Kochschinken", "Hähnchenbrust"], swaps.Select(s => s.ToDisplay));
        Assert.All(swaps, s =>
        {
            Assert.True(s.NotWhenDefining);
            Assert.Equal(SubstitutionQuality.Noticeable, s.Quality);
        });
    }

    [Theory]
    [InlineData("kochschinken")]
    [InlineData("hinterschinken")]
    [InlineData("schinken")]
    [InlineData("putenspeck")]
    [InlineData("speckbohne")]
    [InlineData("vegane mortadella")]
    [InlineData("vegane chorizo")]
    [InlineData("seitan-cervelat")]
    [InlineData("chorizogewürz")]
    [InlineData("chorizo-gewürz")]
    [InlineData("chorizo-gewürzmischung")]
    [InlineData("chorizo gewürz")]
    [InlineData("chorizo-öl")]
    [InlineData("chorizo-butter")]
    public void OtherHamsAndLookalikes_GetNoHistamineSwap(string canonical) =>
        Assert.Empty(HistamineSwaps(canonical));

    [Theory]
    [InlineData("salami", "100 g Salami (vegan)")]
    [InlineData("salami", "100 g Salami, vegetarisch")]
    [InlineData("speck", "100 g Speck (vegan)")]
    [InlineData("chorizo", "100 g Chorizo (vegan)")]
    [InlineData("chorizo", "100 g Chorizo, vegan")]
    [InlineData("mortadella", "100 g Mortadella (vegan)")]
    [InlineData("cervelat", "1 Cervelat (vegetarisch)")]
    public void PlantVersion_NamedOnlyInTheLine_GetsNoMeat(string canonical, string raw) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, raw, CookingContext.Any), s => s.ToDisplay is "Kochschinken" or "Hähnchenbrust");

    [Fact]
    public void Chorizo_LosesItsPaprika_ButPotatoesNextToItStay()
    {
        var alone = Kb.FindAll("chorizo", "1 Chorizo", CookingContext.Any).First(s => s.ToDisplay == "Kochschinken");
        var withPotatoes = Kb.FindAll("chorizo und kartoffeln", "Chorizo und Kartoffeln", CookingContext.Any)
            .First(s => s.ToDisplay == "Kochschinken");

        Assert.True(alone.Fixes!.Traits.HasFlag(FoodTraits.Nightshades));
        Assert.False(alone.Fixes.Traits.HasFlag(FoodTraits.Pork));
        Assert.False(withPotatoes.Fixes!.Traits.HasFlag(FoodTraits.Nightshades));
    }

    [Fact]
    public void BaconInASauce_TurnsYellow_WithCookedHam()
    {
        var assessment = Score(StructuralRole.Supporting, Histamine);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Kochschinken", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void BaconInASauce_ForSomeoneWhoAlsoAvoidsPork_SuggestsChicken()
    {
        var assessment = Score(StructuralRole.Supporting, Histamine with { Avoid = FoodTraits.Pork });

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Hähnchenbrust", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void BaconDefiningTheDish_KeepsNoHistamineSwap()
    {
        var flag = Score(StructuralRole.Defining, Histamine).Flags.Single();

        Assert.DoesNotContain(flag.Alternatives!, s => s.Fixes!.Histamine);
    }

    private static List<Substitution> HistamineSwaps(string canonical) =>
        [.. Kb.FindAll(canonical, canonical, CookingContext.Any).Where(s => s.Fixes!.Histamine)];

    private static RecipeAssessment Score(StructuralRole role, IntoleranceSettings settings) =>
        new RecipeScorer(Kb, Kb).Score(
            [new RecipeIngredient("100 g Speck", "speck", null, role, CookingContext.Any)], settings);
}
