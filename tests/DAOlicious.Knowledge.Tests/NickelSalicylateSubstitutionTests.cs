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
    [InlineData("vollkorn spaghetti", "Vollkorn Spaghetti", "Helle Sorte (Weissmehl, Reis, Nudeln)", false)]
    [InlineData("zartbitterschokolade", "Zartbitterschokolade", "Weisse Schokolade", false)]
    [InlineData("milchschokolade", "Milchschokolade", "Weisse Schokolade", false)]
    [InlineData("kuvertüre", "Kuvertüre", "Weisse Schokolade", false)]
    [InlineData("hafermilch", "Hafermilch", "Reisdrink", false)]
    [InlineData("soba", "Soba-Nudeln", "Reisnudeln", true)] // the list rates buckwheat, not rice noodles
    public void NickelLines_GetALowNickelSwap_MarkedLessCertain(string canonical, string text, string swapName, bool fixesHistamine)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == swapName);

        Assert.True(swap.Fixes!.Traits.HasFlag(FoodTraits.Nickel));
        Assert.Equal(fixesHistamine, swap.Fixes.Histamine);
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
    [InlineData("hirsekörner", "200 g Hirsekörner", CookingContext.Any, "Weisser Reis")]
    [InlineData("hirsekorn", "200 g Hirsekorn", CookingContext.Any, "Weisser Reis")]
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
    [InlineData("schokolade", "Schokolade mit 20 % Kakaopulver", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, 70 % Kakao, mit Haselnüssen", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("hirse mit schokolade", "Hirse mit Schokolade (70 % Kakao)", CookingContext.Any, "Weisser Reis")]
    [InlineData("hirse mit vollkornnudeln", "Hirse mit Vollkornnudeln", CookingContext.Any, "Weisser Reis")]
    [InlineData("tofu in sojasauce", "Tofu in Sojasauce", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("sojasauce", "Sojasauce mit Sojabohnen", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("hirse mit mais aus der dose", "Hirse mit Mais aus der Dose", CookingContext.Any, "Weisser Reis")]
    [InlineData("hirse mit planted chicken", "Hirse mit Planted Chicken", CookingContext.Any, "Weisser Reis")] // may hold some
    [InlineData("hirse", "Hirse (mit Linsen)", CookingContext.Any, "Weisser Reis")]
    [InlineData("sojasauce", "Sojasauce (mit Sojabohnen)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("ponzu und sojasauce", "Ponzu und Sojasauce", CookingContext.Any, "Kokos-Aminos mit etwas Zitronensaft")]
    [InlineData("ponzu", "Ponzu (Sojasauce, Tofu)", CookingContext.Any, "Kokos-Aminos mit etwas Zitronensaft")]
    [InlineData("schokolade", "Schokolade mit 20 % Kakao-Pulver", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade mit Kakao 30 % Haselnüsse", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade und 1 EL Kakao (100 %)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade und 100 % Kakao", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("zartbitterschokolade", "Zartbitterschokolade + 1 EL Kakao 100 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("zartbitterschokolade", "Etwas Zartbitterschokolade und Kakao (100%) zum Bestreuen", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("milchschokolade", "Milchschokolade und Kakao 20 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, 1 EL Kakao 100 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade mit 1 EL Kakao (100 %)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade (und Kakao 100 %)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "1 EL Kakao (100 %) und Schokolade", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Topping (Schokolade und Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Topping (Schokolade, Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Deko (Schokolade + Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Glasur (Schokolade/Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("zartbitterschokolade", "Glasur (Zartbitterschokolade mit Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "(Schokolade und Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("sojasauce", "Marinade (Sojasauce und Sojabohnen)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("tamari", "Marinade (Tamari und Teriyakisauce)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("hirse", "Mischung (Hirse und Hirseflocken)", CookingContext.Any, "Weisser Reis")]
    [InlineData("haferflocken", "Mischung (Haferflocken und Hafermilch)", CookingContext.Any, "Reisflocken")]
    [InlineData("hafermilch", "Brei (Hafermilch und Haferflocken)", CookingContext.Any, "Reisdrink")]
    [InlineData("schokolade", "Schokolade (gehackt und 1 EL Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade (Zucker und 1 EL Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("sojasauce", "Sojasauce (hell und Sojabohnen)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("schokolade", "Schokolade, ½ EL Kakao 100 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, 2 gehäufte EL Kakao 70 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, ein Esslöffel Kakao 70 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, 1 Tüte Kakao (70 %)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao (70 %) 2 EL", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao 70 % 20 g", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao (70 %, 20 g)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Zucker, Kakao (70 %)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade mit 70 % Kakaoanteil, Kakao 70 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao (100 %)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade mit Kakao (100 %)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade – Kakao (100 %)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, dazu Kakao 70 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("sojasauce", "2 EL Sojasauce 1 EL Ponzu", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("sojasauce", "Sojasauce 2 EL Ponzu", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("teriyakisauce", "Teriyakisauce (dazu 2 EL Sojasauce)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("ponzu", "Ponzu (dazu Sojasauce)", CookingContext.Any, "Kokos-Aminos mit etwas Zitronensaft")]
    [InlineData("sojasauce", "Sojasauce (dazu Ponzu)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("sojasauce", "Sojasauce hell (Wasser, 2 EL Teriyakisauce)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("kecap manis", "Kecap Manis (Zucker, 2 EL Ponzu)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("sojasauce", "Sojasauce (hell, Teriyakisauce)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("tamari", "Tamari (hell, Ponzu)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("sojasauce", "Sojasauce (aus Japan und Ponzu)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("sojasauce", "Sojasauce (aus der Flasche, Teriyakisauce)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("schokolade", "Schokolade (aus Belgien und Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("hirse", "Hirse (aus Bio-Anbau und Hirseflocken)", CookingContext.Any, "Weisser Reis")]
    [InlineData("hirse", "Hirse 2 EL Hirseflocken", CookingContext.Any, "Weisser Reis")]
    [InlineData("hirseflocken", "Hirse (dazu Hirseflocken)", CookingContext.Any, "Reisflocken")]
    [InlineData("schokolade", "Schokolade 2 EL Kakao", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao (70 %) zum Bestreuen", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao 70 %, zum Bestreuen", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao 40 %, 2 EL", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao 40 %, 20 g", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade 70 %, Kakao 40 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade 70 %, Kakao (40 %)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao 20 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade - Kakao 11 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, gehackt, Kakao (20 %)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao 99 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, gesiebter Kakao 70 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao 70 % entölt", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao 70 %, gesiebt", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("ponzu und sojasauce", "Ponzu (Sojasauce) und Sojasauce", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("erdnuss-sojasauce", "2 EL Erdnuss-Sojasauce", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("tofu-sojasauce", "Tofu-Sojasauce", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("cashew-tamari", "Cashew-Tamari", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("erdnuss-sojasauce-marinade", "2 EL Erdnuss-Sojasauce-Marinade", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("sojasauce-erdnuss-dressing", "Sojasauce-Erdnuss-Dressing", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("tamari-mandel-dressing", "Tamari-Mandel-Dressing", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("sojasauce", "Erdnuss-Sojasauce (Sojasauce)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("teriyaki-tofu", "Teriyaki-Tofu (Sojasauce)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("teriyaki tofu", "Teriyaki Tofu (Sojasauce)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("sojasauce", "Tofu-Teriyaki (Sojasauce, Zucker)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("ponzu-tofu-sojasauce", "Ponzu-Tofu-Sojasauce", CookingContext.Any, "Kokos-Aminos mit etwas Zitronensaft")]
    [InlineData("ponzu", "Ponzu-Miso-Dressing", CookingContext.Any, "Kokos-Aminos mit etwas Zitronensaft")]
    [InlineData("schokolade", "Schokolade (gehackt, Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade (gerieben, Kakao zum Bestäuben)", CookingContext.Any, "Weisse Schokolade")]
    public void Swap_LeavesTheNickelOfAnotherFoodInTheLine(string canonical, string text, CookingContext context, string swapName) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, text, context),
            s => s.ToDisplay == swapName && s.Fixes!.Traits.HasFlag(FoodTraits.Nickel));

    /// <summary>Words that describe the food, or that the line leaves out, bring no nickel of their own.</summary>
    [Theory]
    [InlineData("zartbitterschokolade", "Zartbitterschokolade (70 % Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, 70% Kakaoanteil", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade mit hohem Kakaoanteil", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("kuvertüre", "Kuvertüre (70% Kakaogehalt)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("nussfreie schokolade", "Nussfreie Schokolade", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("nusskuchen ohne nüsse mit schokolade", "Nusskuchen ohne Nüsse mit Schokolade", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("vollkorn-buchweizenmehl", "Vollkorn-Buchweizenmehl", CookingContext.Baking, "Reismehl")]
    [InlineData("buchweizenmehl", "Buchweizenmehl (Vollkorn)", CookingContext.Baking, "Reismehl")]
    [InlineData("buchweizenmehl", "Buchweizenmehl, Vollkorn", CookingContext.Baking, "Reismehl")]
    [InlineData("vollkorn-haferflocken", "Vollkorn-Haferflocken", CookingContext.Any, "Helle Sorte (Weissmehl, Reis, Nudeln)")]
    [InlineData("hafermilch", "Hafermilch (Haferdrink)", CookingContext.Any, "Reisdrink")]
    [InlineData("soba", "Soba (Buchweizen)", CookingContext.Any, "Reisnudeln")]
    [InlineData("soba-nudeln aus buchweizen", "Soba-Nudeln aus Buchweizen", CookingContext.Any, "Reisnudeln")]
    [InlineData("sojasauce", "Sojasauce (aus Sojabohnen)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("sojasauce", "Sojasauce (Wasser, Sojabohnen, Weizen, Salz)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("hirseflocken", "Hirseflocken (Hirse)", CookingContext.Any, "Reisflocken")]
    [InlineData("hirse", "Hirse (Vollkorn)", CookingContext.Any, "Weisser Reis")]
    [InlineData("vollkornhirse", "Vollkornhirse", CookingContext.Any, "Weisser Reis")]
    [InlineData("schokolade", "Schokolade (Kakaomasse, Zucker, Kakaobutter)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("hafermilch", "Hafermilch aus der Dose", CookingContext.Any, "Reisdrink")]
    [InlineData("sojasauce", "Sojasauce (aus Weizen und Sojabohnen)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("sojasauce", "Sojasauce (Wasser/Sojabohnen/Weizen)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("schokolade", "Schokolade (Zucker, Kakaobutter und Kakaomasse)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("ponzu", "Ponzu (Sojasauce)", CookingContext.Any, "Kokos-Aminos mit etwas Zitronensaft")]
    [InlineData("ponzu-sojasauce", "Ponzu-Sojasauce", CookingContext.Any, "Kokos-Aminos mit etwas Zitronensaft")]
    [InlineData("teriyakisauce", "Teriyakisauce (Sojasauce)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("teriyaki-sojasauce", "Teriyaki-Sojasauce", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("teriyaki-marinade", "Teriyaki-Marinade (Sojasauce, Zucker)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("ponzu", "Ponzu (Sojasauce, Sojabohnen)", CookingContext.Any, "Kokos-Aminos mit etwas Zitronensaft")]
    [InlineData("schokolade", "Schokolade (Zartbitter, 70 % Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade (gehackt, Zucker, Kakaomasse)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, Kakao 70 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade mit Kakao mind. 70 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade mit 70 % Kakaotrockenmasse", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade mit 70 % Bio-Kakao", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Butter und Schokolade mit 70 % Kakao", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "100 g Schokolade, 70 % Kakao", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade 100 g, 70 % Kakao", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade (Muster & Co.), 70 % Kakao", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "70 % Kakao Schokolade", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade (60 oder 70 % Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade mit 60/70 % Kakao", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, gehackt, 70 % Kakao", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade gehackt (mind. 70 % Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, z. B. Muster, Kakao 70 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Glasur (Schokolade, 70 % Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Milchschokolade 30 % Kakao und Zartbitterschokolade 70 % Kakao", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade (100 % Kakao)", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("teriyakisauce", "Teriyaki Sauce (Sojasauce und Zucker)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("sojasauce", "Sojasauce 2 EL (Wasser, Sojabohnen)", CookingContext.Any, "Kokos-Aminos")]
    [InlineData("soba", "Soba 200 g (Buchweizen)", CookingContext.Any, "Reisnudeln")]
    [InlineData("ponzu", "Ponzu (aus Sojasauce und Zitronensaft)", CookingContext.Any, "Kokos-Aminos mit etwas Zitronensaft")]
    [InlineData("schokolade", "Schokolade, Kakao mind. 70 %", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade 100 g, Kakao 70 %, gehackt", CookingContext.Any, "Weisse Schokolade")]
    [InlineData("schokolade", "Schokolade, 70 % Kakao, zum Bestreuen", CookingContext.Any, "Weisse Schokolade")]
    public void Swap_TakesTheNickel_WhenTheOtherWordOnlyDescribesTheFood(string canonical, string text, CookingContext context, string swapName) =>
        Assert.Contains(Kb.FindAll(canonical, text, context),
            s => s.ToDisplay == swapName && s.Fixes!.Traits.HasFlag(FoodTraits.Nickel));

    /// <summary>Rice replaces the grain, not what is made of it; an unknown noun behind the grain counts as a dish.</summary>
    [Theory]
    [InlineData("hirse bratlinge", "2 Hirse Bratlinge")]
    [InlineData("hirse brei", "200 g Hirse Brei")]
    [InlineData("hirse vollkornnudeln", "200 g Hirse Vollkornnudeln")]
    [InlineData("hirse gekocht bratlinge", "Hirse gekocht Bratlinge")]
    [InlineData("hirseflocken brei", "Hirseflocken Brei")]
    [InlineData("hirse bratlinge", "4 millet patties")]
    [InlineData("hirse bratlinge", "2 hirse bratlinge")]
    [InlineData("buchweizen-brot", "2 Scheiben Buchweizen-Brot")]
    [InlineData("buchweizen bratlinge", "2 Buchweizen Bratlinge")]
    [InlineData("buchweizenstangen", "5 Buchweizenstangen")]
    [InlineData("kasha frikadellen", "4 Kasha Frikadellen")]
    [InlineData("bratlinge mit hirse", "4 Bratlinge mit Hirse")]
    [InlineData("brot mit kernen und buchweizen", "Brot mit Kernen und Buchweizen")]
    [InlineData("pfannkuchen aus buchweizenmehl", "2 Pfannkuchen aus Buchweizenmehl")]
    [InlineData("hirse- und gemüsebratlinge", "4 Hirse- und Gemüsebratlinge")]
    [InlineData("hirse- und gemüse-bratlinge", "4 Hirse- und Gemüse-Bratlinge")]
    [InlineData("hirse-, reis- oder gemüsebratlinge", "4 Hirse-, Reis- oder Gemüsebratlinge")]
    [InlineData("hirse geschnetzeltes", "200 g Hirse Geschnetzeltes")]
    [InlineData("bratlinge hirse", "4 Bratlinge Hirse")]
    [InlineData("brot auf basis von hirse", "Brot auf Basis von Hirse")]
    [InlineData("köfte mit hirse", "4 Köfte mit Hirse")]
    [InlineData("taboulé mit hirse", "Taboulé mit Hirse")]
    public void DishNamedAfterMilletOrBuckwheat_GetsNoSwapForTheGrainAlone(string canonical, string text) =>
        Assert.DoesNotContain(
            Kb.FindAll(canonical, text, CookingContext.Any).Concat(Kb.FindAll(canonical, text, CookingContext.Baking)),
            s => s.ToDisplay is "Weisser Reis" or "Hirse" or "Reismehl" or "Reisflocken");

    [Theory]
    [InlineData("hirse", "200 g Hirse, für Bratlinge")]
    [InlineData("hirse für bratlinge", "200 g Hirse für Bratlinge")]
    [InlineData("hirse gekocht", "200 g Hirse gekocht")]
    [InlineData("hirse gut abgetropft", "200 g Hirse gut abgetropft")]
    [InlineData("hirse aus österreich", "200 g Hirse aus Österreich")]
    [InlineData("buchweizen ca. 500 g", "buchweizen ca. 500 g")]
    [InlineData("hirse bio qualität", "200 g Hirse Bio Qualität")]
    [InlineData("hirse und brot", "200 g Hirse und Brot")]
    [InlineData("salat mit hirse", "Salat mit 50 g Hirse")]
    [InlineData("buchweizen-körner", "150 g Buchweizen-Körner")]
    [InlineData("buchweizengrütze", "150 g Buchweizengrütze")]
    [InlineData("hirse gekocht", "200 g Hirse Gekocht")]
    [InlineData("hirse trocken", "500 g Hirse Trocken")]
    [InlineData("hirse unter fließendem wasser gewaschen", "200 g Hirse unter fließendem Wasser gewaschen")]
    [InlineData("hirse über nacht eingeweicht", "200 g Hirse über Nacht eingeweicht")]
    [InlineData("buchweizen kasha", "200 g Buchweizen Kasha")]
    [InlineData("hirse kochbeutel", "200 g Hirse Kochbeutel")]
    [InlineData("hirse glutenfrei", "200 g Hirse Glutenfrei")]
    [InlineData("hirse instant", "200 g Hirse Instant")]
    [InlineData("hirse gemäss packungsanleitung gegart", "Hirse gemäss Packungsanleitung gegart")]
    [InlineData("hirse eine tasse", "Hirse eine Tasse")]
    [InlineData("hirse dazu salz", "Hirse dazu Salz")]
    [InlineData("hirse wahlweise quinoa", "Hirse wahlweise Quinoa")]
    [InlineData("hirse goldhirse", "Hirse Goldhirse")]
    [InlineData("hirse trockengewicht", "200 g Hirse Trockengewicht")]
    [InlineData("hirse menge nach bedarf", "200 g Hirse Menge nach Bedarf")]
    [InlineData("hirse o. quinoa", "200 g Hirse o. Quinoa")]
    [InlineData("hirse mittel", "200 g Hirse Mittel")]
    public void PlainGrain_KeepsItsRice_WhateverTheLineSaysAboutIt(string canonical, string text) =>
        Assert.Contains(Kb.FindAll(canonical, text, CookingContext.Any),
            s => s.ToDisplay == "Weisser Reis" && s.Fixes!.Traits.HasFlag(FoodTraits.Nickel));

    [Theory]
    [InlineData("hirsebällchen", "Hirsebällchen")]
    [InlineData("hirse-bällchen", "Hirse-Bällchen")]
    [InlineData("hirse bällchen", "Hirse Bällchen")]
    [InlineData("hirse bratlinge", "Hirse Bratlinge")]
    [InlineData("bratlinge mit hirse", "Bratlinge mit Hirse")]
    [InlineData("hirsebrei", "Hirsebrei")]
    [InlineData("hirse brei", "Hirse Brei")]
    [InlineData("hirsegriessbrei", "Hirsegriessbrei")]
    [InlineData("hirseflockenbrei", "Hirseflockenbrei")]
    public void DishesNamedAfterMillet_StayUnchecked_ButHaveTheNickel(string canonical, string text)
    {
        Assert.Contains(Kb.GapOf(canonical, text), new[] { KnowledgeGap.Unknown, KnowledgeGap.Allergens });
        Assert.True(Kb.LookupProfile(canonical, text)!.Contains.HasFlag(FoodTraits.Nickel));
    }

    [Theory]
    [InlineData("hirse", "200 g Hirse, heiss abgespült")]
    [InlineData("gekochte hirse", "Gekochte Hirse")]
    [InlineData("goldhirse", "Goldhirse")]
    [InlineData("hirsekörner", "Hirsekörner")]
    [InlineData("hirsemehl", "Hirsemehl")]
    [InlineData("hirse-mehl", "Hirse-Mehl")]
    [InlineData("hirseflocken", "Hirseflocken")]
    [InlineData("hirsegriess", "Hirsegrieß")]
    [InlineData("hirse und linsen", "Hirse und Linsen")]
    public void PlainMillet_IsCheckedForAllergens(string canonical, string text) =>
        Assert.DoesNotContain(Kb.GapOf(canonical, text), new[] { KnowledgeGap.Unknown, KnowledgeGap.Allergens });

    [Theory]
    [InlineData("Hirsebrot")]
    [InlineData("Hirse-Brot")]
    [InlineData("Hirsebrötli")]
    [InlineData("Hirse-Brötchen")]
    [InlineData("Hirsenudeln")]
    [InlineData("Hirsepasta")]
    [InlineData("Hirse-Pasta")]
    [InlineData("Hirse Pasta")]
    [InlineData("Hirsespaghetti")]
    public void BreadAndPastaWithMillet_CarryNickelAndWheat_AndNoSwapForTheGrainAlone(string text)
    {
        const FoodTraits expected = FoodTraits.Nickel | FoodTraits.Gluten | FoodTraits.Wheat;

        Assert.Equal(expected, Kb.LookupProfile(text, text)!.Contains & expected);
        Assert.DoesNotContain(Kb.FindAll(text, text, CookingContext.Any), s => s.ToDisplay == "Weisser Reis");
    }

    [Fact]
    public void Couscous_HasASwapWithoutGlutenAndNickel()
    {
        var rice = Assert.Single(Kb.FindAll("couscous", "250 g Couscous", CookingContext.Any), s => s.ToDisplay == "Weisser Reis");

        Assert.True(rice.Fixes!.Traits.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Fructans));
    }

    [Theory]
    [InlineData("shoyu", "Shoyu")]
    [InlineData("tamari", "Tamari")]
    [InlineData("kecap manis", "Kecap Manis")]
    public void EverySoySauce_GetsCoconutAminos(string canonical, string text)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == "Kokos-Aminos");

        Assert.Equal(FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.Nickel | FoodTraits.Wheat | FoodTraits.Rye, swap.Fixes!.Traits);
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
