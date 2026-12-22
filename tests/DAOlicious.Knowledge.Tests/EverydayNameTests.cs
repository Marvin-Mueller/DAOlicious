using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Everyday spellings of foods the histamine list rates under another name
/// (docs/knowledge-base/sources.md, EVD). A name the list knows counts as checked, so each one
/// has to state its allergens too.
/// </summary>
public sealed class EverydayNameTests
{
    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Hartkäse", "canonical_name": "hartkäse", "category": "Dairy", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Gereifter Käse", "canonical_name": "gereifter käse", "category": "Dairy", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Halbhartkäse", "canonical_name": "halbhartkäse", "category": "Dairy", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Junger Gouda", "canonical_name": "junger gouda", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Speck", "canonical_name": "speck", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Kochschinken", "canonical_name": "kochschinken", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Trockenfleisch", "canonical_name": "trockenfleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Wildfleisch", "canonical_name": "wildfleisch", "category": "MeatEggs", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Cashewnuss", "canonical_name": "cashewnuss", "category": "FruitsNutsSeeds", "class": "Uncertain", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Rucola", "canonical_name": "rucola", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Teigwaren", "canonical_name": "teigwaren", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Getreide", "canonical_name": "getreide", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Brot", "canonical_name": "brot", "category": "Grains", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Backwaren", "canonical_name": "backwaren", "category": "Grains", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private const FoodTraits WheatBread = FoodTraits.Gluten | FoodTraits.Wheat;
    private const FoodTraits Pork = FoodTraits.Meat | FoodTraits.Pork;

    private static readonly SighiProfileRepository Sighi = SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]");

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(Sighi);

    [Theory]
    [InlineData("cheddarkäse", "hartkäse", FoodTraits.Milk)]
    [InlineData("manchegokäse", "hartkäse", FoodTraits.Milk)]
    [InlineData("goudakäse", "gereifter käse", FoodTraits.Milk)]
    [InlineData("gouda käse", "gereifter käse", FoodTraits.Milk)]
    [InlineData("edamerkäse", "halbhartkäse", FoodTraits.Milk)]
    [InlineData("pancetta", "speck", Pork)]
    [InlineData("guanciale", "speck", Pork)]
    [InlineData("lardo", "speck", Pork)]
    [InlineData("bacon", "speck", Pork)]
    [InlineData("bresaola", "trockenfleisch", FoodTraits.Meat)]
    [InlineData("wildgulasch", "wildfleisch", FoodTraits.Meat)]
    [InlineData("cashewkerne", "cashewnuss", FoodTraits.Cashew)]
    [InlineData("cashews", "cashewnuss", FoodTraits.Cashew)]
    [InlineData("rucolablätter", "rucola", FoodTraits.None)]
    [InlineData("spätzle", "teigwaren", WheatBread | FoodTraits.Egg)]
    [InlineData("eierspätzli", "teigwaren", WheatBread | FoodTraits.Egg)]
    [InlineData("gerstengraupen", "getreide", FoodTraits.Gluten)]
    [InlineData("dinkelkörner", "getreide", WheatBread)]
    [InlineData("baguettes", "brot", WheatBread)]
    [InlineData("altbackene brötchen", "brot", WheatBread)]
    [InlineData("brötchen vom vortag", "brot", WheatBread)]
    [InlineData("fladenbrote", "brot", WheatBread)]
    [InlineData("ciabatta", "brot", WheatBread)]
    [InlineData("croûtons", "brot", WheatBread)]
    [InlineData("brösel", "backwaren", WheatBread)]
    [InlineData("weckmehl", "backwaren", WheatBread)]
    public void Name_TakesTheListEntry_AndKeepsItsAllergens(string canonical, string key, FoodTraits traits)
    {
        Assert.Equal(key, Sighi.CommonNameKey(canonical));
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
        Assert.Equal(traits, Kb.LookupProfile(canonical, canonical)!.Contains & traits);
    }

    [Fact]
    public void YoungGouda_IsNotRatedAsAged() => Assert.Equal("junger gouda", Sighi.CommonNameKey("junger goudakäse"));

    /// <summary>The name does not say raw or cooked ham, and the list rates the two apart.</summary>
    [Theory]
    [InlineData("schinken")]
    [InlineData("schinkenwürfel")]
    public void HamWithoutItsKind_StaysAHistamineGap(string canonical) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, canonical));

    [Theory]
    [InlineData("käse-spätzle")]
    [InlineData("käse spätzle")]
    [InlineData("schinken-baguette")]
    [InlineData("belegte brötchen")]
    [InlineData("gefüllte brötchen")]
    [InlineData("veganer bacon")]
    public void FilledOrPlantVersion_IsNotThePlainFood(string canonical)
    {
        Assert.Null(Sighi.CommonNameKey(canonical));
        Assert.NotEqual(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("pancetta", CookingContext.Sauce, "Kochschinken")]
    [InlineData("bacon", CookingContext.Any, "Kochschinken")]
    [InlineData("cheddarkäse", CookingContext.Baking, "Junger Gouda")]
    [InlineData("manchego", CookingContext.RawTopping, "Junger Gouda")]
    [InlineData("goudakäse", CookingContext.Any, "Junger Gouda")]
    [InlineData("cashewkerne", CookingContext.Any, "Macadamianüsse")]
    [InlineData("rucolablätter", CookingContext.Any, "Feldsalat")]
    public void Name_GetsTheSwapOfItsFood(string canonical, CookingContext context, string swap) =>
        Assert.Contains(Kb.FindAll(canonical, canonical, context), s => s.ToDisplay == swap && s.Fixes!.Histamine);

    [Theory]
    [InlineData("brösel")]
    [InlineData("weckmehl")]
    public void Breadcrumbs_GetGlutenFreeBreadcrumbs(string canonical) =>
        Assert.Contains(Kb.FindAll(canonical, canonical, CookingContext.Any), s => s.ToDisplay == "Glutenfreies Paniermehl");
}
