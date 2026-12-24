using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Chinese black vinegar is brewed with wheat bran or barley and keeps the gluten; a black vinegar
/// of no named kind depends on the product. Herb vinegars carry their herb and a swap.
/// </summary>
public sealed class BlackVinegarTests
{
    private const string SighiJson = """
        [
          { "name": "Essig", "canonical_name": "essig", "category": "Spices", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Branntweinessig", "canonical_name": "branntweinessig", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private const FoodTraits Grain = FoodTraits.Gluten | FoodTraits.Wheat;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    [Theory]
    [InlineData("chinkiang-essig")]
    [InlineData("chinkiang essig")]
    [InlineData("chinkiangessig")]
    [InlineData("chinkiang-reisessig")]
    [InlineData("chinkiang")]
    [InlineData("chinkiang vinegar")]
    [InlineData("zhenjiang-essig")]
    [InlineData("zhenjiangessig")]
    [InlineData("baoning-essig")]
    [InlineData("baoningessig")]
    public void NamedBlackVinegar_ContainsWheat(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, "2 EL " + canonical)!;

        Assert.Equal(Grain, profile.Contains);
        AssertCheckedAsVinegar(canonical);
        AssertGrainSwaps(canonical);
    }

    [Theory]
    [InlineData("shanxi-essig")]
    [InlineData("shanxiessig")]
    [InlineData("shanxi vinegar")]
    public void ShanxiVinegar_ContainsGluten_AndMayContainWheatAndPea(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, "2 EL " + canonical)!;

        Assert.Equal(FoodTraits.Gluten, profile.Contains);
        Assert.Equal(FoodTraits.Wheat | FoodTraits.Pea | FoodTraits.Legumes, profile.MayContain);
        AssertCheckedAsVinegar(canonical);
        AssertGrainSwaps(canonical);
    }

    [Theory]
    [InlineData("schwarzer reisessig")]
    [InlineData("schwarzer reis-essig")]
    [InlineData("schwarzer essig")]
    [InlineData("schwarzreisessig")]
    [InlineData("schwarzessig")]
    [InlineData("dunkler reisessig")]
    [InlineData("chinesischer essig")]
    [InlineData("chinesischer reisessig")]
    [InlineData("chinesischer schwarzer essig")]
    [InlineData("schwarzer chinesischer reisessig")]
    [InlineData("black vinegar")]
    [InlineData("chinese black vinegar")]
    [InlineData("chinese black rice vinegar")]
    [InlineData("kurozu")]
    public void BlackVinegarOfNoNamedKind_MayContainWheat(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, "2 EL " + canonical)!;

        Assert.Equal(FoodTraits.None, profile.Contains);
        Assert.Equal(Grain, profile.MayContain & Grain);
        AssertCheckedAsVinegar(canonical);
        AssertGrainSwaps(canonical);
    }

    [Theory]
    [InlineData("reisessig", "2 EL Reisessig (schwarz)")]
    [InlineData("reisessig", "2 EL Reisessig, schwarz")]
    [InlineData("reisessig", "2 EL Reisessig (Chinkiang)")]
    [InlineData("gurke", "Gurken in schwarzem Reisessig")]
    public void BlackVinegar_IsFoundInTheWholeLine(string canonical, string raw)
    {
        var profile = Kb.LookupProfile(canonical, raw)!;

        Assert.Equal(Grain, (profile.Contains | profile.MayContain) & Grain);
        var rice = Assert.Single(Kb.FindAll(canonical, raw, CookingContext.Any), s => s.ToDisplay == "Heller Reisessig");
        Assert.True(rice.Fixes!.Traits.HasFlag(Grain));
    }

    [Theory]
    [InlineData("reisessig", "2 EL Reisessig")]
    [InlineData("weißer reisessig", "2 EL weißer Reisessig")]
    [InlineData("heller chinesischer reisessig", "2 EL heller chinesischer Reisessig")]
    [InlineData("reisessig", "Reisessig, schwarzer Pfeffer")]
    [InlineData("schwarzer pfeffer", "schwarzer Pfeffer, Essig")]
    public void OtherVinegar_HasNoGrain(string canonical, string raw)
    {
        var profile = Kb.LookupProfile(canonical, raw)!;

        Assert.Equal(FoodTraits.None, (profile.Contains | profile.MayContain) & Grain);
    }

    [Theory]
    [InlineData("chinkiang-nudeln")]
    [InlineData("zhenjiang-nudeln")]
    public void DishNamedAfterThePlace_GetsNoVinegarSwap(string canonical) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, canonical, CookingContext.Any), s => s.ToDisplay is "Branntweinessig" or "Heller Reisessig");

    [Fact]
    public void SwapOnALineWithSoySauce_SettlesOnlyTheVinegar()
    {
        const string line = "Sojasauce und Chinkiang-Essig";
        var swaps = Kb.FindAll("sojasauce und chinkiang-essig", line, CookingContext.Any);

        Assert.All(swaps.Where(s => s.ToDisplay is "Branntweinessig" or "Heller Reisessig"),
            s => Assert.Equal(FoodTraits.None, s.Fixes!.Traits & Grain));
    }

    [Theory]
    [InlineData("dillessig", FoodTraits.MugwortPollenFoods)]
    [InlineData("dill-essig", FoodTraits.MugwortPollenFoods)]
    [InlineData("knoblauchessig", FoodTraits.Fructans)]
    [InlineData("knoblauch-essig", FoodTraits.Fructans)]
    [InlineData("bärlauch-essig", FoodTraits.Fructans)]
    [InlineData("rosmarinessig", FoodTraits.Salicylates)]
    [InlineData("thymian-essig", FoodTraits.Salicylates)]
    [InlineData("kräuteressig", FoodTraits.Salicylates)]
    [InlineData("kräuter-essig", FoodTraits.Salicylates)]
    public void HerbVinegar_KeepsItsHerb_AndTheSwapSettlesIt(string canonical, FoodTraits herb)
    {
        var profile = Kb.LookupProfile(canonical, canonical)!;
        var swap = Assert.Single(Kb.FindAll(canonical, canonical, CookingContext.Any), s => !s.LabelCheck);

        Assert.True((profile.Contains | profile.MayContain).HasFlag(herb | FoodTraits.Sulphites));
        Assert.Equal("Branntweinessig", swap.ToDisplay);
        Assert.True(swap.Fixes!.Histamine);
        Assert.True(swap.Fixes.Traits.HasFlag(herb | FoodTraits.Sulphites));
    }

    [Theory]
    [InlineData("kräuteressig")]
    [InlineData("kräuter-essig")]
    public void VinegarOfUnnamedHerbs_StaysUncheckedForAllergens(string canonical) =>
        Assert.Equal(KnowledgeGap.Allergens, Kb.GapOf(canonical, canonical));

    private static void AssertCheckedAsVinegar(string canonical)
    {
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, canonical)!.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    private static void AssertGrainSwaps(string canonical)
    {
        var swaps = Kb.FindAll(canonical, canonical, CookingContext.Any);
        var spirit = Assert.Single(swaps, s => s.ToDisplay == "Branntweinessig");
        var rice = Assert.Single(swaps, s => s.ToDisplay == "Heller Reisessig");

        Assert.True(spirit.Fixes!.Histamine);
        Assert.True(spirit.Fixes.Traits.HasFlag(Grain));
        Assert.False(rice.Fixes!.Histamine);
        Assert.True(rice.Fixes.Traits.HasFlag(Grain));
    }
}
