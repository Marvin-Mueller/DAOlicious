using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Anchovies season a dish, so parsley and salt stand in for them, cooked or cold. The swap
/// settles the anchovies only, never what else the line names.
/// </summary>
public sealed class AnchovySubstitutionTests
{
    private const string Swap = "Petersilie";

    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Sardellen", "canonical_name": "sardelle", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Thunfisch", "canonical_name": "thunfisch", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Oliven", "canonical_name": "oliven", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Pfeffer", "canonical_name": "pfeffer", "category": "Spices", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Salami", "canonical_name": "salami", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Salz", "canonical_name": "salz", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    private static readonly IntoleranceSettings Histamine = new(true, false, true);

    [Theory]
    [InlineData("sardelle")]
    [InlineData("sardellen")]
    [InlineData("sardellenfilets")]
    [InlineData("sardellenfilets in öl")]
    [InlineData("sardellenpaste")]
    [InlineData("anchovis")]
    [InlineData("anchovisfilets")]
    [InlineData("anchovipaste")]
    [InlineData("anchovis-paste")]
    public void Anchovy_GetsParsley_InEveryContext(string canonical)
    {
        foreach (var context in Enum.GetValues<CookingContext>())
        {
            var swap = Assert.Single(Kb.FindAll(canonical, canonical, context), s => !s.LabelCheck);
            Assert.Equal(Swap, swap.ToDisplay);
            Assert.True(swap.NotWhenDefining);
            Assert.True(swap.Fixes!.Histamine);
            Assert.Equal(FoodTraits.Fish, swap.Fixes.Traits);
        }
    }

    [Theory]
    [InlineData("sardine")]
    [InlineData("sardellenbutter")]
    [InlineData("worcestersauce")]
    [InlineData("fischsauce")]
    public void OtherFood_GetsNoParsley(string canonical) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, canonical, CookingContext.Sauce), s => s.ToDisplay == Swap);

    [Theory]
    [InlineData("oliven mit sardellen")]
    [InlineData("mit sardellen gefüllte oliven")]
    [InlineData("oliven und sardellen")]
    [InlineData("oliven gefüllt mit sardellen")]
    [InlineData("oliven, gefüllt mit sardellen")]
    [InlineData("oliven (gefüllt mit sardellen)")]
    [InlineData("oliven mit sardellen gefüllt")]
    [InlineData("gefüllte oliven mit sardellen")]
    [InlineData("oliven umwickelt mit sardellen")]
    public void OtherFoodNextToTheAnchovy_KeepsItsHistamine(string canonical)
    {
        Assert.DoesNotContain(Kb.FindAll(canonical, canonical, CookingContext.Any), s => s.Fixes!.Histamine);
        Assert.Contains(Kb.FindAll(canonical, canonical, CookingContext.Any), s => s.Fixes!.Traits == FoodTraits.Fish);
    }

    [Theory]
    [InlineData("oliven mit thunfisch")]
    [InlineData("oliven und thunfisch")]
    public void OtherFoodNextToTheTuna_LeavesNoSwap(string canonical) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, canonical, CookingContext.Sauce), s => s.Fixes!.Histamine);

    /// <summary>A swap that settles only the main food must not promise a tolerable line.</summary>
    [Theory]
    [InlineData("salami mit pfeffer")]
    [InlineData("salami und pfeffer")]
    public void UncertainSpiceNextToTheFood_KeepsItsHistamine(string canonical)
    {
        Assert.Contains(Kb.FindAll("salami", "salami", CookingContext.Any), s => s.Fixes!.Histamine);
        Assert.DoesNotContain(Kb.FindAll(canonical, canonical, CookingContext.Any), s => s.Fixes!.Histamine);
    }

    [Theory]
    [InlineData("butter und sahne")]
    [InlineData("sahne und milch")]
    [InlineData("joghurt und quark")]
    [InlineData("sauerrahm mit milch")]
    public void DairyFoodsSideBySide_KeepTheirLactoseFreeProduct(string canonical) =>
        Assert.Contains(
            Kb.FindAll(canonical, canonical, CookingContext.Any),
            s => s.Fixes!.Lactose && s.ToDisplay.StartsWith("Laktosefrei", StringComparison.Ordinal));

    [Theory]
    [InlineData("Stück", 4, 4, "TL")]
    [InlineData("g", 48, 4, "EL")]
    [InlineData("TL", 1, 2, "TL")]
    [InlineData("Dose", 1, 4, "EL")]
    public void Parsley_HasItsOwnAmount_NeverTheAnchovies(string from, double amount, double expected, string unit)
    {
        var swap = Assert.Single(Kb.FindAll("sardellenfilets", "", CookingContext.Any), s => s.ToDisplay == Swap);

        var measure = Assert.Single(swap.Units, u => u.From.Contains(from));
        Assert.Equal((expected, unit), (amount * measure.Ratio, measure.Unit));
    }

    [Fact]
    public void HarmlessFoodNextToTheAnchovy_KeepsTheSwap() =>
        Assert.Contains(Kb.FindAll("sardellen mit salz", "", CookingContext.Any), s => s.Fixes!.Histamine);

    [Fact]
    public void AnchovyInASauce_TurnsYellow_ForHistamineAndFishAllergy()
    {
        Assert.Equal(Verdict.Yellow, Score(StructuralRole.Supporting, Histamine));
        Assert.Equal(Verdict.Yellow, Score(StructuralRole.Supporting, Histamine with { Avoid = FoodTraits.Fish }));
        Assert.Equal(Verdict.Red, Score(StructuralRole.Defining, Histamine));
    }

    private static Verdict Score(StructuralRole role, IntoleranceSettings settings) =>
        new RecipeScorer(Kb, Kb).Score([new("sardellenfilets", "4 Sardellenfilets", null, role, CookingContext.Sauce)], settings).Verdict;
}
