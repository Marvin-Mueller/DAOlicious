using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The histamine list rates wine, sherry and balsamic vinegar as "avoid" and spirit vinegar as
/// well tolerated, so every high-histamine vinegar gets spirit vinegar as a swap, in any context
/// but never on a line that defines the dish. Balsamic cream and spirit vinegar itself get none.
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
          { "name": "Branntweinessig", "canonical_name": "branntweinessig", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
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
    [InlineData("branntweinessig")]
    [InlineData("reisessig")]
    public void CreamAndMildVinegars_GetNoSpiritVinegar(string canonical) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, canonical, CookingContext.Any), s => s.ToDisplay == "Branntweinessig");

    [Fact]
    public void BalsamicoDiModena_IsTheListsBalsamic()
    {
        // Without the alias the name found only its sulphite trait and counted as histamine-free.
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile("balsamico di modena", "Balsamico di Modena")!.Histamine.Class);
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
