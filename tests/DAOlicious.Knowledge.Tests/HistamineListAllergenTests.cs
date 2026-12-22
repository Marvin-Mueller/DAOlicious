using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A food the histamine list knows is no knowledge gap, so without a trait entry of its own its
/// allergens would be lost without a trace and the recipe would be Green for the person who
/// avoids them. The list rates these regional names as well tolerated.
/// </summary>
public class HistamineListAllergenTests
{
    private const string Fixture = """
        [
          { "name": "Teigwaren", "canonical_name": "teigwaren", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Obers", "canonical_name": "obers", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Schlagobers", "canonical_name": "schlagobers", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Topfen", "canonical_name": "topfen", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Wild", "canonical_name": "wild", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zunge", "canonical_name": "zunge", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Strauss", "canonical_name": "strauss", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Filet", "canonical_name": "filet", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Gluten", "canonical_name": "gluten", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Dunst", "canonical_name": "dunst", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Laktose", "canonical_name": "laktose", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(Fixture, "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    [Theory]
    [InlineData("spätzli", FoodTraits.Gluten)]
    [InlineData("spätzli", FoodTraits.Egg)]
    [InlineData("knöpfli", FoodTraits.Gluten)]
    [InlineData("knöpfli", FoodTraits.Egg)]
    [InlineData("obers", FoodTraits.Milk)]
    [InlineData("schlagobers", FoodTraits.Milk)]
    [InlineData("topfen", FoodTraits.Milk)]
    [InlineData("wild", FoodTraits.MammalMeat)]
    [InlineData("frisches wild", FoodTraits.Meat)]
    [InlineData("gemischtes wild", FoodTraits.Meat)]
    [InlineData("tk-wild", FoodTraits.Meat)]
    [InlineData("gekochte zunge", FoodTraits.Meat)]
    [InlineData("gepökelte zunge", FoodTraits.Meat)]
    [InlineData("frischer strauss", FoodTraits.Meat)]
    [InlineData("frisches filet", FoodTraits.Meat)]
    [InlineData("gut abgehangenes wild", FoodTraits.Meat)]
    [InlineData("fein geschnittenes wild", FoodTraits.Meat)]
    [InlineData("ch-wild", FoodTraits.Meat)]
    [InlineData("rosa filet", FoodTraits.Meat)]
    [InlineData("zungen", FoodTraits.Meat)]
    [InlineData("strauss filet", FoodTraits.Meat)]
    [InlineData("strauss-filets", FoodTraits.Meat)]
    [InlineData("welsfilet", FoodTraits.Fish)]
    [InlineData("reines gluten", FoodTraits.Gluten)]
    [InlineData("vitalgluten", FoodTraits.Gluten)]
    [InlineData("feiner dunst", FoodTraits.Gluten)]
    [InlineData("reine laktose", FoodTraits.Milk)]
    public void AvoidedAllergen_IsNeverGreen(string name, FoodTraits avoid) =>
        Assert.NotEqual(Verdict.Green, VerdictFor(name, new(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Avoid: avoid)));

    [Theory]
    [InlineData("obers")]
    [InlineData("schlagobers")]
    [InlineData("topfen")]
    public void Lactose_IsNeverGreen(string name) =>
        Assert.NotEqual(Verdict.Green, VerdictFor(name, new(HistamineActive: false, LactoseActive: true, AssumeFresh: true)));

    [Theory]
    [InlineData("brombeere", "200 g Brombeeren, wild")]
    [InlineData("strauss petersilie", "1 Strauss Petersilie")]
    [InlineData("kräuter wild", "Kräuter wild")]
    [InlineData("kräuter wild", "kräuter wild")]
    [InlineData("heidelbeeren wild", "200 g heidelbeeren wild")]
    [InlineData("brombeere wild", "brombeeren wild")]
    [InlineData("kräuter-strauss", "1 Kräuter-Strauss")]
    [InlineData("koriander strauss", "1 koriander strauss")]
    [InlineData("petersilien-strauss", "1 Petersilien-Strauss")]
    [InlineData("orangen-filets", "2 Orangen-Filets")]
    [InlineData("zitronen filets", "Zitronen Filets")]
    [InlineData("tomaten filets", "tomaten filets")]
    public void WordThatOnlyDescribesTheLine_IsNoMeat(string name, string raw)
    {
        var match = TraitMatcher.LoadEmbedded().Match(name, raw);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Meat));
    }

    /// <summary>A cook who writes everything small, or starts the line with a capital, still means the meat.</summary>
    [Theory]
    [InlineData("frisches wild", "frisches wild")]
    [InlineData("frisches wild", "Frisches wild")]
    [InlineData("gekochte zunge", "Gekochte zunge")]
    public void SmallLetters_AreStillMeat(string name, string raw) =>
        Assert.True(TraitMatcher.LoadEmbedded().Match(name, raw).Contains.HasFlag(FoodTraits.Meat));

    /// <summary>Only the animal right behind the cut settles it: a stock or bacon next to it does not.</summary>
    [Theory]
    [InlineData("filet", "500 g Filet vom Schwein", FoodTraits.Fish, false)]
    [InlineData("filet", "500 g Filet in Fischfond", FoodTraits.Meat, true)]
    [InlineData("filet", "500 g Filet im Speckmantel", FoodTraits.Fish, true)]
    public void BareCut_IsSettledByItsAnimal(string name, string raw, FoodTraits trait, bool open) =>
        Assert.Equal(open, TraitMatcher.LoadEmbedded().Match(name, raw).MayContain.HasFlag(trait));

    /// <summary>A cut named by the animal in front of it keeps to that animal, hyphen or not.</summary>
    [Theory]
    [InlineData("zander-filet", FoodTraits.Meat)]
    [InlineData("makrelen-filets", FoodTraits.Meat)]
    [InlineData("lachs filets", FoodTraits.Meat)]
    [InlineData("hähnchen-filet", FoodTraits.Fish)]
    [InlineData("puten filet", FoodTraits.Fish)]
    [InlineData("hühner-filets", FoodTraits.Fish)]
    [InlineData("enten filets", FoodTraits.Fish)]
    [InlineData("schweine-filets", FoodTraits.Fish)]
    [InlineData("schweine filet", FoodTraits.Fish)]
    [InlineData("rinder-filet", FoodTraits.Fish)]
    public void AnimalInFront_SettlesTheCut(string name, FoodTraits other)
    {
        var match = TraitMatcher.LoadEmbedded().Match(name, $"500 g {name}");
        Assert.False((match.Contains | match.MayContain).HasFlag(other));
    }

    [Fact]
    public void LabelWordWithHyphen_BringsNoGluten() =>
        Assert.False(TraitMatcher.LoadEmbedded().Match("reismehl", "Reismehl (gluten-frei)").Contains.HasFlag(FoodTraits.Gluten));

    private static Verdict VerdictFor(string name, IntoleranceSettings settings) =>
        Scorer.Score([new RecipeIngredient($"250 g {name}", name, null, StructuralRole.Supporting, CookingContext.Any)], settings).Verdict;
}
