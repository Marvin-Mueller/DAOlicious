using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Gherkins, cornichons, salted and mustard pickles ("avoid" on the histamine list) get diced
/// fresh cucumber with spirit vinegar (both well tolerated) in salads and sauces, never where
/// the pickle defines the dish. Every other pickled vegetable is rated by the list's group entry
/// and gets fresh vegetables or a white onion the same way.
/// </summary>
public sealed class PickleSubstitutionTests
{
    private const string Swap = "Frische Gurke mit Branntweinessig";
    private const string MixedSwap = "Frische Gurke und Karotte mit Branntweinessig";
    private const string OnionSwap = "Weisse Zwiebel mit Branntweinessig";

    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Essiggurke", "canonical_name": "essiggurke", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "gewürzgurke", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "cornichon", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "salzgurke", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "senfgurke", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "saure gurken", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Eingelegtes Gemüse", "canonical_name": "eingelegtes gemüse", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Zwiebel", "canonical_name": "perlzwiebeln", "category": "VegetablesMushrooms", "class": "Uncertain", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Weisse Zwiebel", "canonical_name": "weisse zwiebel", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Karotte", "canonical_name": "karotte", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Paprika (Gemüse)", "canonical_name": "paprika", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Gurke", "canonical_name": "gurke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Gurke", "canonical_name": "salatgurke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Branntweinessig", "canonical_name": "branntweinessig", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    [Theory]
    [InlineData("essiggurke", "2 Essiggurken")]
    [InlineData("gewürzgurke", "3 Gewürzgurken")]
    [InlineData("cornichon", "100 g Cornichons")]
    [InlineData("salzgurke", "1 Salzgurke")]
    [InlineData("senfgurke", "2 Senfgurken")]
    [InlineData("saure gurken", "saure Gurken")]
    public void Pickle_GetsFreshCucumber_NotWhereItDefinesTheDish(string canonical, string text)
    {
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, text)!.Histamine.Class);
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == Swap);
        Assert.True(swap.Fixes!.Histamine);
        Assert.True(swap.NotWhenDefining);
    }

    [Theory]
    [InlineData("eingelegtes gemüse", MixedSwap)]
    [InlineData("eingelegtes mischgemüse", MixedSwap)]
    [InlineData("eingelegtes gemischtes gemüse", MixedSwap)]
    [InlineData("eingelegte lange grüne peperoni", MixedSwap)]
    [InlineData("mixed pickles", MixedSwap)]
    [InlineData("eingelegte gurke und eingelegte zwiebel", MixedSwap)]
    [InlineData("mixed-pickles", MixedSwap)]
    [InlineData("eingelegte paprika", MixedSwap)]
    [InlineData("in öl eingelegte paprika", MixedSwap)]
    [InlineData("rote bete eingelegt", MixedSwap)]
    [InlineData("eingelegter weisser rettich", MixedSwap)]
    [InlineData("eingelegter kürbis", MixedSwap)]
    [InlineData("eingelegte bunte mini paprika", MixedSwap)]
    [InlineData("in essig und öl eingelegte paprika", MixedSwap)]
    [InlineData("scharf eingelegte peperoni", MixedSwap)]
    [InlineData("eingelegter kuerbis", MixedSwap)] // no umlauts on the keyboard
    [InlineData("eingelegte moehren", MixedSwap)]
    [InlineData("eingelegte zwiebeln", OnionSwap)]
    [InlineData("in weissweinessig eingelegte zwiebeln", OnionSwap)] // another vinegar does not undo the pickling
    [InlineData("selbst eingelegte rote zwiebeln", OnionSwap)]
    [InlineData("süß sauer eingelegte zwiebeln", OnionSwap)]
    [InlineData("eingelegte rote zwiebeln", OnionSwap)]
    [InlineData("rote eingelegte zwiebeln", OnionSwap)]
    [InlineData("süss-sauer eingelegte zwiebeln", OnionSwap)]
    [InlineData("in essig eingelegte zwiebeln", OnionSwap)]
    [InlineData("in zucker und essig eingelegte zwiebeln", OnionSwap)]
    [InlineData("in salzwasser eingelegte zwiebeln", OnionSwap)]
    [InlineData("zwiebeln sauer eingelegt", OnionSwap)]
    [InlineData("eingelegte perlzwiebeln", OnionSwap)] // stricter than the pearl onion's own entry
    [InlineData("eingelegte gurken", Swap)]
    [InlineData("eingelegte zwiebeln und paprika", MixedSwap)] // the word in front says it of both
    [InlineData("eingelegte gurken und rote zwiebeln", MixedSwap)]
    [InlineData("eingelegte zwiebeln und schalotten", OnionSwap)]
    [InlineData("paprika und eingelegte zwiebeln", OnionSwap)]
    public void PickledVegetable_IsRatedAsPickled_AndGetsAFreshOne(string canonical, string swap)
    {
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, canonical)!.Histamine.Class);
        Assert.False(Kb.GapOf(canonical, canonical) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
        var fresh = Assert.Single(Kb.FindAll(canonical, canonical, CookingContext.Any), s => s.Fixes!.Histamine);
        Assert.Equal(swap, fresh.ToDisplay);
        Assert.True(fresh.NotWhenDefining);
    }

    [Fact]
    public void ManyJoinedOnions_AreReadAtOnce()
    {
        var name = "eingelegte " + string.Concat(Enumerable.Repeat("zwiebeln und ", 40)) + "xyz";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        _ = Kb.LookupProfile(name, name);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"took {watch.Elapsed}");
    }

    [Theory]
    [InlineData("paprika")]
    [InlineData("weisse zwiebel")]
    [InlineData("eingelegte zitronen")]
    [InlineData("paprika und eingelegte eier")]
    [InlineData("in buttermilch eingelegte zwiebelringe")] // only soaked
    [InlineData("in wasser eingelegte zwiebeln")]
    [InlineData("eingelegter feta paprika")] // two foods
    [InlineData("eingelegte champignons paprika")]
    [InlineData("eingelegte matjes zwiebeln")]
    [InlineData("eingelegte heringe zwiebeln")]
    [InlineData("eingelegte makrele paprika")]
    [InlineData("eingelegter käse paprika")]
    public void OtherFoods_AreNoPickledVegetable(string canonical)
    {
        Assert.NotEqual(ToleranceClass.Avoid, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);
        Assert.DoesNotContain(Kb.FindAll(canonical, canonical, CookingContext.Any), s => s.Fixes!.Histamine);
    }

    /// <summary>The line is the salad, but the pickles in it count like every food behind a "mit".</summary>
    [Fact]
    public void PickledVegetableInADish_WarnsWithoutASwap()
    {
        const string Line = "salat mit eingelegtem gemüse";
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(Line, Line)?.Histamine.Class);
        Assert.DoesNotContain(Kb.FindAll(Line, Line, CookingContext.Any), s => s.Fixes!.Histamine);
    }

    [Theory]
    [InlineData("in buttermilch eingelegte zwiebelringe", "Laktosefreie Buttermilch")]
    [InlineData("in sahne eingelegte zwiebeln", "Laktosefreie Sahne")]
    [InlineData("in joghurt eingelegte paprika", "Laktosefreier Joghurt")]
    [InlineData("eingelegte zwiebeln und sahne", "Laktosefreie Sahne")]
    public void VegetableWithDairy_KeepsTheLactoseSwap(string canonical, string swap) =>
        Assert.Contains(Kb.FindAll(canonical, canonical, CookingContext.Any), s => s.ToDisplay == swap && s.Fixes!.Lactose);

    [Fact]
    public void VinegarSwap_OnAPickledVegetable_ClaimsNoHistamineFix()
    {
        var swap = Assert.Single(Kb.FindAll("in sherryessig eingelegte zwiebeln", string.Empty, CookingContext.Any), s => s.ToDisplay == "Branntweinessig");

        Assert.False(swap.Fixes!.Histamine);
        Assert.True(swap.Fixes.Traits.HasFlag(FoodTraits.Sulphites));
    }

    [Theory]
    [InlineData("essiggurke", Swap)]
    [InlineData("eingelegtes gemüse", MixedSwap)]
    [InlineData("eingelegte zwiebeln", OnionSwap)]
    public void Swap_RatesAllParts_AsWellTolerated(string canonical, string swap)
    {
        var key = Kb.FindAll(canonical, canonical, CookingContext.Any).Single(s => s.ToDisplay == swap).Fixes!.SubstituteKey!;
        var own = Kb.LookupProfile(key, swap);

        Assert.NotNull(own);
        Assert.Equal(ToleranceClass.WellTolerated, own.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(key, swap));
    }

    /// <summary>The names are those the parser returns: they leave the second food out.</summary>
    [Theory]
    [InlineData("eingelegte paprika", "2 Paprika, eingelegt in Essig gefüllt mit Thunfisch")]
    [InlineData("eingelegte paprika", "2 Paprika, eingelegt in Essig aus dem Glas mit Thunfisch")]
    [InlineData("eingelegte paprika", "2 Paprika, eingelegt in Essig samt Sojasauce")]
    [InlineData("eingelegte paprika", "2 Paprika, eingelegt in Essig: Thunfisch")]
    [InlineData("eingelegte paprika", "2 Paprika, eingelegt in Essig [Thunfisch]")]
    [InlineData("eingelegte rote zwiebeln", "2 rote Zwiebeln, sauer eingelegt inkl. Sojasauce")]
    [InlineData("eingelegte rote zwiebeln", "2 rote Zwiebeln, sauer eingelegt auf Thunfisch")]
    [InlineData("eingelegte rote zwiebeln", "2 rote Zwiebeln, sauer eingelegt Thunfisch")]
    [InlineData("eingelegte rote zwiebeln", "2 rote Zwiebeln, sauer eingelegt, mit Thunfisch verfeinert")]
    [InlineData("eingelegte rote zwiebeln", "2 rote Zwiebeln, sauer eingelegt (inkl. Thunfisch)")]
    [InlineData("eingelegte rote zwiebeln", "2 rote Zwiebeln (mit Thunfisch), sauer eingelegt")]
    [InlineData("eingelegte gurken", "2 Gurken, sauer eingelegt samt Xyzsauce")]
    [InlineData("essiggurke", "2 Gurken, eingelegt inkl. Thunfisch")]
    [InlineData("essiggurke", "200 g Gurken (eingelegt in Essig gefüllt mit Thunfisch)")]
    [InlineData("eingelegte zwiebeln und karotte", "2 Zwiebeln, sauer eingelegt samt Thunfisch, 1 Karotte")]
    public void FoodTheNameLeavesOut_IsNotSettledByASwap(string canonical, string text)
    {
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, text)!.Histamine.Class);
        Assert.DoesNotContain(Kb.FindAll(canonical, text, CookingContext.Any), s => s.Fixes!.Histamine);
    }

    [Theory]
    [InlineData("eingelegte rote zwiebeln", "2 EL rote Zwiebeln, süss-sauer eingelegt und gut abgetropft")]
    [InlineData("eingelegte zwiebeln", "1 Glas kleine Zwiebeln, eingelegt in Weissweinessig, Zucker und Salz (ca. 200 g)")]
    [InlineData("eingelegte zwiebeln", "2 Zwiebeln, über Nacht eingelegt ohne Sojasauce, in feine Ringe geschnitten")]
    [InlineData("eingelegte zwiebeln", "2 Zwiebeln, sauer eingelegt, mit Karotte")]
    [InlineData("eingelegte zwiebeln", "2 Zwiebeln, sauer eingelegt (selbst gemacht), für den Thunfischsalat")]
    public void WordsThatNameNoLoad_KeepTheSwap(string canonical, string text) =>
        Assert.True(Assert.Single(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == OnionSwap).Fixes!.Histamine);

    /// <summary>In a list the parser keeps such a line as it is written, and the vinegar in it has a swap of its own.</summary>
    [Fact]
    public void VinegarSwap_OnAPickleTheNameDoesNotRead_IsNotOffered() =>
        Assert.DoesNotContain(
            Kb.FindAll("salz und zwiebel und eingelegt in weinessig samt thunfisch", "Salz, 2 Zwiebeln, eingelegt in Weinessig samt Thunfisch", CookingContext.Any),
            s => s.Fixes!.Histamine);

    [Fact]
    public void VinegarSwap_OnAFoodThatIsNoVegetable_Stays() =>
        Assert.Contains(
            Kb.FindAll("ei und eingelegt in weissweinessig", "2 Eier, eingelegt in Weissweinessig", CookingContext.Any),
            s => s.ToDisplay == "Branntweinessig" && s.Fixes!.Histamine);
}
