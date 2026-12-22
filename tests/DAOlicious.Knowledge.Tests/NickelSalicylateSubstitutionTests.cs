using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Low-nickel and low-salicylate swaps (sources.md NI and SAL): refined grain for whole grain,
/// white chocolate for chocolate, rice for oat drink, millet, buckwheat and soba, coconut aminos
/// for every soy sauce, peeled pear for berries and plain stock for wine. Both lists are less certain than SIGHI, and every note says so.
/// </summary>
public class NickelSalicylateSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private const string NickelCaveat = "Nickelwerte schwanken stark";
    private const string SalicylateCaveat = "Salicylatwerte schwanken stark";

    [Theory]
    [InlineData("vollkorn spaghetti", "Vollkorn Spaghetti", "Helle Sorte (Weissmehl, Reis, Nudeln)")]
    [InlineData("zartbitterschokolade", "Zartbitterschokolade", "Weisse Schokolade")]
    [InlineData("milchschokolade", "Milchschokolade", "Weisse Schokolade")]
    [InlineData("kuvertüre", "Kuvertüre", "Weisse Schokolade")]
    [InlineData("hafermilch", "Hafermilch", "Reisdrink")]
    [InlineData("soba", "Soba-Nudeln", "Reisnudeln")]
    public void NickelLines_GetALowNickelSwap_MarkedLessCertain(string canonical, string text, string swapName)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == swapName);

        Assert.True(swap.Fixes!.Traits.HasFlag(FoodTraits.Nickel));
        Assert.False(swap.Fixes.Histamine);
        Assert.Contains(NickelCaveat, swap.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void CannedFood_GetsNoSwap_TheCanIsNotTheOnlyNickel()
    {
        // "Kichererbsen aus der Dose": a jar would not take the nickel out of the chickpeas,
        // and a swap fixes a trait for the whole line, so canned food stays without one.
        Assert.DoesNotContain(Kb.FindAll("dose", "Dose", CookingContext.Any), s => !s.LabelCheck);
    }

    [Fact]
    public void BuckwheatFlour_GetsRiceFlour_OnlyInBaking()
    {
        var swap = Assert.Single(Kb.FindAll("buchweizenmehl", "Buchweizenmehl", CookingContext.Baking), s => s.ToDisplay == "Reismehl");

        Assert.Equal(FoodTraits.Nickel | FoodTraits.Buckwheat, swap.Fixes!.Traits);
        Assert.DoesNotContain(Kb.FindAll("buchweizenmehl", "Buchweizenmehl", CookingContext.Sauce), s => s.ToDisplay == "Reismehl");
    }

    [Theory]
    [InlineData("hirse", "200 g Hirse", CookingContext.Any, "Weisser Reis")]
    [InlineData("goldhirse", "200 g Goldhirse", CookingContext.Any, "Weisser Reis")]
    [InlineData("hirseflocken", "3 EL Hirseflocken", CookingContext.Any, "Reisflocken")]
    [InlineData("hirsegriess", "80 g Hirsegrieß", CookingContext.Any, "Maisgriess (Polenta)")]
    [InlineData("hirsemehl", "100 g Hirsemehl", CookingContext.Baking, "Reismehl")]
    [InlineData("buchweizen", "150 g Buchweizen", CookingContext.Any, "Weisser Reis")]
    [InlineData("kasha", "150 g Kasha", CookingContext.Any, "Weisser Reis")]
    [InlineData("kascha", "150 g Kascha", CookingContext.Any, "Weisser Reis")]
    [InlineData("hafermehl", "2 EL Hafermehl", CookingContext.Sauce, "Speisestärke")]
    public void GrainsRichInNickel_GetASwapWithoutIt(string canonical, string text, CookingContext context, string swapName)
    {
        Assert.True(Kb.LookupProfile(canonical, text)!.Contains.HasFlag(FoodTraits.Nickel));
        var swap = Assert.Single(Kb.FindAll(canonical, text, context), s => s.ToDisplay == swapName);

        Assert.True(swap.Fixes!.Traits.HasFlag(FoodTraits.Nickel));
        Assert.Contains(NickelCaveat, swap.Note, StringComparison.Ordinal);
        var own = Kb.LookupProfile(swap.Fixes.SubstituteKey!, swap.ToDisplay);
        Assert.False(own is not null && (own.Contains | own.MayContain).HasFlag(FoodTraits.Nickel));
    }

    [Fact]
    public void MilletForBuckwheat_KeepsTheNickel()
    {
        var millet = Assert.Single(Kb.FindAll("buchweizen", "Buchweizen", CookingContext.Any), s => s.ToDisplay == "Hirse");

        Assert.Equal(FoodTraits.Buckwheat, millet.Fixes!.Traits);
        Assert.True(Kb.LookupProfile("hirse", "Hirse")!.Contains.HasFlag(FoodTraits.Nickel));
    }

    [Theory]
    [InlineData("hirse mit kakao", "Hirse mit Kakao", CookingContext.Any, "Weisser Reis")]
    [InlineData("hirse und linsen", "Hirse und Linsen", CookingContext.Any, "Weisser Reis")]
    [InlineData("buchweizenmehl mit kakao", "Buchweizenmehl mit Kakao", CookingContext.Baking, "Reismehl")]
    [InlineData("hafermehl mit kakao", "Hafermehl mit Kakao", CookingContext.Sauce, "Speisestärke")]
    [InlineData("nussschokolade", "Nussschokolade", CookingContext.Any, "Weisse Schokolade")]
    public void Swap_LeavesTheNickelOfAnotherFoodInTheLine(string canonical, string text, CookingContext context, string swapName) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, text, context),
            s => s.ToDisplay == swapName && s.Fixes!.Traits.HasFlag(FoodTraits.Nickel));

    [Theory]
    [InlineData("hirsebällchen", "Hirsebällchen")]
    [InlineData("hirse-bällchen", "Hirse-Bällchen")]
    [InlineData("hirsebrei", "Hirsebrei")]
    public void DishesNamedAfterMillet_StayUnchecked(string canonical, string text) =>
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf(canonical, text));

    [Theory]
    [InlineData("shoyu", "Shoyu")]
    [InlineData("tamari", "Tamari")]
    [InlineData("kecap manis", "Kecap Manis")]
    public void EverySoySauce_GetsCoconutAminos(string canonical, string text)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == "Kokos-Aminos");

        Assert.Equal(FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.Nickel | FoodTraits.Wheat, swap.Fixes!.Traits);
        Assert.False(swap.Fixes.Histamine);
    }

    [Fact]
    public void WhiteChocolate_KeepsTheMilk()
    {
        var swap = Assert.Single(Kb.FindAll("schokolade", "Schokolade", CookingContext.Baking), s => s.ToDisplay == "Weisse Schokolade");

        Assert.True(swap.NotWhenDefining);
        Assert.False(swap.Fixes!.Traits.HasFlag(FoodTraits.Milk));
        Assert.False(swap.Fixes.Lactose);
    }

    [Theory]
    [InlineData("himbeere", "Himbeeren")]
    [InlineData("erdbeere", "Erdbeeren")]
    [InlineData("heidelbeere", "Heidelbeeren")]
    [InlineData("johannisbeere", "rote Johannisbeeren")]
    [InlineData("preiselbeere", "Preiselbeeren")]
    public void Berries_GetPeeledPear_NotWhereTheyDefineTheDish(string canonical, string text)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == "Birne (geschält)");

        Assert.Equal(FoodTraits.Salicylates, swap.Fixes!.Traits);
        Assert.True(swap.NotWhenDefining);
        Assert.Contains(SalicylateCaveat, swap.Note, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("rotwein", "200 ml Rotwein", "Brühe")]
    [InlineData("wein", "Wein", "Brühe")]
    [InlineData("weißwein", "100 ml Weißwein", "Helle Brühe")]
    public void WineInASauce_GetsPlainStock_ForSalicylates(string canonical, string text, string swapName)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Sauce), s => s.ToDisplay == swapName);

        Assert.Equal(FoodTraits.Alcohol | FoodTraits.Sulphites | FoodTraits.Salicylates, swap.Fixes!.Traits);
        Assert.False(swap.Fixes.Histamine);
        Assert.Contains(SalicylateCaveat, swap.Note, StringComparison.Ordinal);
    }
}
