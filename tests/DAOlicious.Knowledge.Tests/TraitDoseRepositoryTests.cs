using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>trait-doses.json (ADR 0028): thresholds and content data, fail-fast parsing.</summary>
public class TraitDoseRepositoryTests
{
    private static readonly TraitDoseRepository Embedded = TraitDoseRepository.LoadEmbedded();

    [Fact]
    public void Embedded_HasThresholdsForEveryDosableTrait()
    {
        Assert.Equal(0.15m, Embedded.Thresholds[FoodTraits.Fructose]);
        Assert.Equal(0.2m, Embedded.Thresholds[FoodTraits.Sorbitol]);
        Assert.Equal(0.15m, Embedded.Thresholds[FoodTraits.Fructans]);
        Assert.Equal(TraitDoseRule.Dosable, Embedded.Thresholds.Keys.Aggregate(FoodTraits.None, (all, t) => all | t));
    }

    [Theory]
    [InlineData("Honig")]
    [InlineData("Äpfel")]
    [InlineData("Birne")]
    public void Embedded_KnowsTheStarterFoods(string name) =>
        Assert.True(Embedded.Lookup(name)!.GramsPer100G[FoodTraits.Fructose] > 0);

    [Theory]
    [InlineData("Apfelsaft")]
    [InlineData("Bio-Honig")]
    [InlineData("Avocado")]
    [InlineData("Agavendicksaft")]
    [InlineData("getrocknete Feigen")]
    public void Embedded_OtherNames_HaveNoData(string name) => Assert.Null(Embedded.Lookup(name));

    [Fact]
    public void Embedded_HoneyTeaspoon_InFourServings_IsSmall()
    {
        var classes = TraitDoseRule.Classify(
            FoodTraits.Fructose | FoodTraits.Honey, new Quantity(1, "TL"), 4, Embedded.Lookup("honig"), Embedded.Thresholds);

        Assert.Equal(DoseClass.Small, classes![FoodTraits.Fructose]);
    }

    [Fact]
    public void Embedded_AppleForTwo_IsLarge()
    {
        var classes = TraitDoseRule.Classify(
            FoodTraits.Fructose | FoodTraits.Sorbitol, new Quantity(1, ""), 2, Embedded.Lookup("Apfel"), Embedded.Thresholds);

        Assert.Equal(DoseClass.Large, classes![FoodTraits.Fructose]);
        Assert.Equal(DoseClass.Large, classes[FoodTraits.Sorbitol]);
    }

    [Theory]
    [InlineData("Birne")]
    [InlineData("Kirschen")]
    [InlineData("Zwetschgen")]
    [InlineData("Backpflaumen")]
    [InlineData("Aprikose")]
    [InlineData("getrocknete Aprikosen")]
    [InlineData("Pfirsich")]
    [InlineData("Nektarinen")]
    [InlineData("Brombeeren")]
    public void Embedded_KnowsSorbitolFoods(string name) =>
        Assert.True(Embedded.Lookup(name)!.GramsPer100G[FoodTraits.Sorbitol] > 0);

    [Theory]
    [InlineData("Mango")]
    [InlineData("Wassermelone")]
    [InlineData("Datteln")]
    [InlineData("Rosinen")]
    [InlineData("Sultaninen")]
    [InlineData("Korinthen")]
    public void Embedded_KnowsMoreFructoseFoods(string name) =>
        Assert.True(Embedded.Lookup(name)!.GramsPer100G[FoodTraits.Fructose] > 0);

    [Theory]
    [InlineData(20, "g", "Aprikosen", 4, DoseClass.Small)] // a garnish: 5 g apricot, 0.04 g sorbitol per serving
    [InlineData(500, "g", "Aprikosen", 4, DoseClass.Large)] // a tart: 125 g apricot, 1 g sorbitol per serving
    [InlineData(10, "g", "Brombeeren", 4, DoseClass.Small)] // 2.5 g berries, 0.12 g sorbitol per serving
    [InlineData(50, "g", "Brombeeren", 4, DoseClass.Large)] // 12.5 g berries, 0.6 g sorbitol per serving
    [InlineData(2, "", "Aprikosen", 4, DoseClass.Small)] // 17.5 g apricot, 0.14 g sorbitol per serving
    [InlineData(4, "", "Aprikosen", 4, DoseClass.Large)] // 35 g apricot, 0.28 g sorbitol per serving
    [InlineData(1, "Stück", "Aprikose", 2, DoseClass.Small)]
    [InlineData(1, "", "Zwetschge", 4, DoseClass.Large)] // 16.5 g plum, 0.45 g sorbitol per serving
    [InlineData(1, "", "Pfirsich", 8, DoseClass.Small)] // 18.75 g peach, 0.17 g sorbitol per serving
    [InlineData(1, "", "Nektarine", 4, DoseClass.Large)]
    [InlineData(10, "", "Kirschen", 4, DoseClass.Large)] // 17.5 g cherries, 0.30 g sorbitol per serving
    [InlineData(2, "", "Kirschen", 4, DoseClass.Small)] // 3.5 g cherries, 0.06 g sorbitol per serving
    [InlineData(1, "", "Dörrpflaume", 4, DoseClass.Small)] // 2.5 g prune, 0.17 g sorbitol per serving
    [InlineData(4, "", "Backpflaumen", 4, DoseClass.Large)]
    [InlineData(1, "", "Trockenaprikosen", 4, DoseClass.Small)] // 2.5 g dried apricot, 0.12 g sorbitol per serving
    [InlineData(4, "", "getrocknete Aprikosen", 4, DoseClass.Large)] // 10 g dried apricot, 0.46 g sorbitol per serving
    [InlineData(2, "", "Aprikosenhälften", 4, DoseClass.Small)] // 9 g apricot, 0.07 g sorbitol per serving
    [InlineData(8, "", "Aprikosenhälften", 4, DoseClass.Large)] // 36 g apricot, 0.29 g sorbitol per serving
    [InlineData(1, "Stück", "Marillenhälfte", 4, DoseClass.Small)]
    [InlineData(1, "", "Pfirsichhälfte", 4, DoseClass.Small)] // 18.75 g peach, 0.17 g sorbitol per serving
    [InlineData(4, "", "Pfirsichhälften", 4, DoseClass.Large)] // 75 g peach, 0.68 g sorbitol per serving
    [InlineData(1, "", "Nektarinenhälften", 4, DoseClass.Small)] // 17.75 g nectarine, 0.20 g sorbitol per serving
    [InlineData(4, "Bund", "Aprikosen", 4, DoseClass.Unknown)] // unknown unit
    public void Embedded_Sorbitol_PerServing(double amount, string unit, string name, int servings, DoseClass expected)
    {
        var classes = TraitDoseRule.Classify(
            FoodTraits.Sorbitol, new Quantity((decimal)amount, unit), servings, Embedded.Lookup(name), Embedded.Thresholds);

        Assert.Equal(expected, classes![FoodTraits.Sorbitol]);
    }

    [Theory]
    [InlineData("aprikose", "50 g Aprikosen, getrocknet", 50, FoodTraits.Sorbitol, DoseClass.Large)] // fresh: 0.10 g, dried: 0.58 g
    [InlineData("aprikose", "3 Aprikosen (getrocknet)", 50, FoodTraits.Sorbitol, DoseClass.Large)]
    [InlineData("pflaume", "20 g Pflaumen (getrocknet)", 20, FoodTraits.Sorbitol, DoseClass.Large)] // fresh: 0.14 g, dried: 0.33 g
    [InlineData("pflaume", "20 g Dörrpflaumen", 20, FoodTraits.Sorbitol, DoseClass.Large)]
    [InlineData("mango", "10 g Mango, getrocknet", 10, FoodTraits.Fructose, DoseClass.Unknown)] // no dried value: never the fresh one
    [InlineData("aprikose", "10 g kandierte Aprikosen", 10, FoodTraits.Sorbitol, DoseClass.Unknown)] // candied: no value at all
    [InlineData("dattel", "20 g Datteln, getrocknet", 20, FoodTraits.Fructose, DoseClass.Large)]
    [InlineData("trockenaprikosen", "50 g Trockenaprikosen", 50, FoodTraits.Sorbitol, DoseClass.Large)]
    [InlineData("aprikosen getrocknet", "50 g Aprikosen getrocknet", 50, FoodTraits.Sorbitol, DoseClass.Large)]
    [InlineData("aprikose", "50 g Aprikosen", 50, FoodTraits.Sorbitol, DoseClass.Small)] // fresh stays fresh
    public void Embedded_DriedLine_NeverTakesTheFreshValue(string canonical, string raw, double grams, FoodTraits trait, DoseClass expected)
    {
        var classes = TraitDoseRule.Classify(
            trait, new Quantity((decimal)grams, "g"), 4, Embedded.Lookup(canonical, raw), Embedded.Thresholds);

        Assert.Equal(expected, classes![trait]);
    }

    [Theory]
    [InlineData("knoblauch", "2 g Knoblauch", DoseClass.Small)] // fresh: 0.09 g per serving
    [InlineData("knoblauch", "2 g Knoblauch, gemahlen", DoseClass.Large)] // dry: 0.44 g
    [InlineData("knoblauch", "2 g Knoblauch (Pulver)", DoseClass.Large)]
    [InlineData("knoblauch", "2 g Knoblauch, granuliert", DoseClass.Large)]
    [InlineData("knoblauch", "2 g Knoblauch, getrocknet", DoseClass.Large)]
    [InlineData("knoblauch", "2 g Knoblauch, gefriergetrocknet", DoseClass.Large)]
    [InlineData("knoblauch", "2 g Knoblauch, feingemahlen", DoseClass.Large)]
    [InlineData("knoblauch-granulat", "2 g Knoblauch-Granulat", DoseClass.Large)]
    [InlineData("zwiebelpulver", "2 g Zwiebelpulver (getrocknet)", DoseClass.Large)]
    [InlineData("mehl", "2 g Mehl, fein gemahlen", DoseClass.Small)] // flour is ground anyway
    public void Embedded_GroundLine_NeverTakesTheFreshValue(string canonical, string raw, DoseClass expected)
    {
        var classes = TraitDoseRule.Classify(
            FoodTraits.Fructans, new Quantity(2, "g"), 4, Embedded.Lookup(canonical, raw), Embedded.Thresholds);

        Assert.Equal(expected, classes![FoodTraits.Fructans]);
    }

    [Fact]
    public void Embedded_PinchesOfGarlicAndOnionPowder_AddUp()
    {
        string[] powders = ["Knoblauchpulver", "Zwiebelpulver"];
        var lines = powders.Select(p => new DoseLine(FoodTraits.Fructans, new Quantity(1, "Prise"), Embedded.Lookup(p))).ToList();

        var classes = TraitDoseRule.ClassifyRecipe(lines, 4, Embedded.Thresholds);

        Assert.All(classes, c => Assert.Equal(DoseClass.Large, c![FoodTraits.Fructans]));
    }

    [Theory]
    [InlineData("pflaume", "Pflaumen, getrocknet", 6.6)]
    [InlineData("aprikosen getrocknet", "Aprikosen getrocknet", 4.6)]
    [InlineData("pflaumen getrocknet", "Pflaumen getrocknet", 6.6)]
    public void Embedded_DriedLine_TakesTheDriedEntry(string canonical, string raw, double sorbitol) =>
        Assert.Equal(sorbitol, (double)Embedded.Lookup(canonical, raw)!.GramsPer100G[FoodTraits.Sorbitol], 3);

    [Theory]
    [InlineData(5, "g", "Rosinen", 4, DoseClass.Small)] // 1.25 g raisins, 0.05 g excess fructose per serving
    [InlineData(50, "g", "Rosinen", 4, DoseClass.Large)] // 12.5 g raisins, 0.49 g per serving
    [InlineData(400, "g", "Mango", 4, DoseClass.Large)]
    [InlineData(1, "", "Mango", 4, DoseClass.Large)] // 84 g mango, 1.7 g excess fructose per serving
    [InlineData(1, "", "Dattel", 4, DoseClass.Large)] // 6 g date, 0.32 g per serving
    [InlineData(1, "", "Dattel", 10, DoseClass.Small)] // 2.4 g date, 0.13 g per serving
    [InlineData(4, "", "Rosinen", 4, DoseClass.Unknown)] // a bare count of raisins has no weight
    [InlineData(1, "Prise", "Honig", 8, DoseClass.Unknown)] // a pinch is a measure only for powders
    public void Embedded_Fructose_PerServing(double amount, string unit, string name, int servings, DoseClass expected)
    {
        var classes = TraitDoseRule.Classify(
            FoodTraits.Fructose, new Quantity((decimal)amount, unit), servings, Embedded.Lookup(name), Embedded.Thresholds);

        Assert.Equal(expected, classes![FoodTraits.Fructose]);
    }

    [Theory]
    [InlineData("Knoblauch")]
    [InlineData("Knoblauchzehen")]
    [InlineData("Mehl")]
    [InlineData("Weizenmehl")]
    [InlineData("Weißmehl")]
    [InlineData("Knoblauchpulver")]
    [InlineData("Knoblauch-Pulver")]
    [InlineData("Zwiebelpulver")]
    [InlineData("Zwiebelgranulat")]
    public void Embedded_KnowsFructanFoods(string name) =>
        Assert.True(Embedded.Lookup(name)!.GramsPer100G[FoodTraits.Fructans] > 0);

    [Theory]
    [InlineData("Knoblauchsalz")] // mostly salt, in varying shares
    [InlineData("Dinkelmehl")]
    [InlineData("Vollkornmehl")]
    [InlineData("Zwiebel")]
    public void Embedded_OtherFructanSources_HaveNoData(string name) => Assert.Null(Embedded.Lookup(name));

    [Theory]
    [InlineData(1, "EL", "Mehl", 4, DoseClass.Small)] // a sauce thickened for four: 2.5 g flour per serving
    [InlineData(250, "g", "Mehl", 4, DoseClass.Large)] // a dough: 62.5 g flour per serving
    [InlineData(0.5, "Zehe", "Knoblauch", 4, DoseClass.Small)]
    [InlineData(1, "Zehe", "Knoblauch", 6, DoseClass.Small)]
    [InlineData(1, "Zehe", "Knoblauch", 4, DoseClass.Large)]
    [InlineData(2, "", "Knoblauchzehen", 4, DoseClass.Large)]
    [InlineData(1, "", "Knoblauch", 4, DoseClass.Unknown)] // a bare "1 Knoblauch" may be a whole bulb
    [InlineData(1, "Prise", "Mehl", 4, DoseClass.Small)] // 0.4 g flour: next to no fructans
    [InlineData(1, "Prise", "Knoblauch", 4, DoseClass.Unknown)] // a pinch is a measure only for powders
    [InlineData(1, "Msp", "Mehl", 4, DoseClass.Small)]
    [InlineData(1, "Prise", "Knoblauchpulver", 4, DoseClass.Small)] // 0.5 g (upper bound) over 4: 0.11 g fructans
    [InlineData(1, "Prise", "Knoblauchpulver", 2, DoseClass.Large)] // 0.22 g per serving
    [InlineData(2, "Prise", "Knoblauchpulver", 4, DoseClass.Large)]
    [InlineData(1, "Msp", "Knoblauchpulver", 4, DoseClass.Small)]
    [InlineData(1, "TL", "Knoblauchpulver", 4, DoseClass.Large)] // 0.76 g per serving
    [InlineData(1, "Prise", "Zwiebelpulver", 4, DoseClass.Small)] // 0.4 g over 4: 0.09 g
    [InlineData(1, "Prise", "Zwiebelpulver", 2, DoseClass.Large)] // 0.17 g per serving
    [InlineData(1, "TL", "Zwiebelpulver", 4, DoseClass.Large)]
    [InlineData(1, "EL", "Zwiebelpulver", 12, DoseClass.Large)]
    [InlineData(1, "Prise", "Knoblauchgranulat", 4, DoseClass.Unknown)] // granules: no weight per pinch
    [InlineData(2, "g", "Zwiebelgranulat", 4, DoseClass.Large)]
    public void Embedded_Fructans_PerServing(double amount, string unit, string name, int servings, DoseClass expected)
    {
        var classes = TraitDoseRule.Classify(
            FoodTraits.Fructans | FoodTraits.Gluten, new Quantity((decimal)amount, unit), servings, Embedded.Lookup(name), Embedded.Thresholds);

        Assert.Equal(expected, classes![FoodTraits.Fructans]);
        Assert.False(classes.ContainsKey(FoodTraits.Gluten));
    }

    [Theory]
    [InlineData(1, "TL", "Xylit", 4, DoseClass.Large)] // 1.25 g xylitol per serving: a dessert for four
    [InlineData(100, "g", "Birkenzucker", 12, DoseClass.Large)] // a sugar-free cake: 8.3 g per serving
    [InlineData(1, "g", "Xylitol", 6, DoseClass.Small)] // 0.17 g per serving
    [InlineData(1, "TL", "Sorbit", 30, DoseClass.Small)] // a teaspoon in 30 pralines: 0.17 g each
    [InlineData(2, "EL", "Isomalt", 8, DoseClass.Large)]
    [InlineData(1, "EL", "Maltit", 4, DoseClass.Large)]
    [InlineData(1, "TL", "Lactit", 4, DoseClass.Large)]
    [InlineData(1, "Prise", "Xylit", 4, DoseClass.Small)] // 0.7 g (1/8 tsp, upper bound) over 4: 0.175 g
    [InlineData(1, "prise", "Birkenzucker", 2, DoseClass.Large)] // 0.35 g per serving
    [InlineData(2, "Prise", "Xylit", 4, DoseClass.Large)] // 0.35 g per serving
    [InlineData(1, "Msp", "Sorbit", 4, DoseClass.Small)] // 0.5 g (top of 0.1-0.5 g) over 4: 0.125 g
    [InlineData(1, "msp", "Isomalt", 2, DoseClass.Large)] // 0.25 g per serving
    [InlineData(2, "EL", "Maltitsirup", 4, DoseClass.Unknown)] // syrups hold water and other sugars: no value
    public void Embedded_Polyols_PerServing(double amount, string unit, string name, int servings, DoseClass expected)
    {
        var classes = TraitDoseRule.Classify(
            FoodTraits.Sorbitol, new Quantity((decimal)amount, unit), servings, Embedded.Lookup(name), Embedded.Thresholds);

        Assert.Equal(expected, classes![FoodTraits.Sorbitol]);
    }

    [Theory]
    // A range is stored with its lower end.
    [InlineData("knoblauchpulver", "1-2 Prisen Knoblauchpulver")]
    [InlineData("knoblauchpulver", "1 – 2 Prisen Knoblauchpulver")]
    [InlineData("knoblauch", "je 1-2 Zehen Knoblauch")]
    [InlineData("mehl", "0,5 bis 1 EL Mehl")]
    [InlineData("honig", "½ oder 1 TL Honig")]
    [InlineData("apfel", "1-2 Äpfel")]
    // More than the plain measure.
    [InlineData("knoblauchpulver", "1 große Prise Knoblauchpulver")]
    [InlineData("knoblauchpulver", "1 grosse Prise Knoblauchpulver")]
    [InlineData("knoblauchpulver", "1 kräftige Prise Knoblauchpulver")]
    [InlineData("honig", "1 gehäufter TL Honig")]
    [InlineData("honig", "gut 1 TL Honig")]
    [InlineData("honig", "gut 5 g Honig")]
    [InlineData("knoblauchzehe", "1 dicke Knoblauchzehe")]
    [InlineData("knoblauchzehe", "1 Knoblauchzehe, groß")]
    [InlineData("knoblauch", "1 Zehe Knoblauch (sehr groß)")]
    [InlineData("honig", "1 TL Honig, gehäuft")]
    [InlineData("honig", "1 TL Honig (gehäuft)")]
    [InlineData("honig", "1 TL Honig, reichlich")]
    [InlineData("honig", "1 TL Honig (reichlich)")]
    [InlineData("honig", "1 TL Honig, voll")]
    [InlineData("honig", "1 TL Honig, mindestens")]
    [InlineData("honig", "5 g Honig, mindestens")]
    [InlineData("honig", "1 gehaeufter TL Honig")]
    [InlineData("honig", "1 guter TL Honig")]
    [InlineData("honig", "1 TL Honig gehäuft")]
    [InlineData("mehl", "1 EL Mehl, gehäuft")]
    [InlineData("mehl", "1 EL Mehl (gehäuft)")]
    [InlineData("mehl", "1 EL Mehl, gut gehäuft")]
    [InlineData("knoblauchzehe", "1 Knoblauchzehe, eher groß")]
    [InlineData("knoblauchzehe", "1 Knoblauchzehe, extra groß")]
    // A second amount.
    [InlineData("knoblauchpulver", "1 Prise Knoblauchpulver, 1 Prise Zwiebelpulver")]
    [InlineData("knoblauchpulver", "1 Prise Knoblauchpulver, eine Prise Zwiebelpulver")]
    [InlineData("knoblauchpulver", "1 Prise Knoblauchpulver und etwas Zwiebelpulver")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, 1 Zwiebel")]
    [InlineData("honig", "1 TL Honig + Honig zum Beträufeln")]
    [InlineData("honig", "1 TL Honig (plus 1 TL für die Sauce)")]
    [InlineData("honig", "1 TL Honig für das Dressing, 1 TL Honig für die Sauce")]
    [InlineData("honig", "1 TL Honig (oder mehr)")]
    [InlineData("honig", "1 TL Honig pro Person")]
    [InlineData("honig", "1 TL (+ 1 TL) Honig")]
    [InlineData("honig", "1 TL (oder 2) Honig")]
    [InlineData("honig", "1 TL (bis 2 TL) Honig")]
    [InlineData("honig", "1 TL (evtl. mehr) Honig")]
    [InlineData("honig", "1 TL (pro Person) Honig")]
    [InlineData("honig", "1 TL + 1 TL Honig")]
    [InlineData("honig", "1 TL Honig (1-2)")]
    [InlineData("honig", "1 TL Honig, ggf. auch 2")]
    [InlineData("honig", "1 TL Honig (oder 2)")]
    [InlineData("honig", "1 TL Honig (ca. 1-2)")]
    [InlineData("honig", "1 TL Honig - gehäuft")]
    [InlineData("honig", "je 1 TL Honig für die Sauce und das Dressing")]
    [InlineData("honig", "1 TL Honig (10 g)")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, 1-2")]
    [InlineData("knoblauch", "1 Zehe Knoblauch (ca. 10 g)")]
    [InlineData("knoblauch", "1 Zehe (10 g) Knoblauch")]
    [InlineData("knoblauch", "3 Zehen Knoblauch (à 5 g)")]
    [InlineData("knoblauchzehe", "1 Knoblauchzehe (10 g)")]
    [InlineData("mehl", "1/2 EL Mehl (8 g)")]
    [InlineData("honig", "1 TL Honig (bis zu 2 TL)")]
    [InlineData("honig", "1 TL Honig, bis zu 2 TL")]
    [InlineData("honig", "1 TL (bis zu 2 TL) Honig")]
    [InlineData("honig", "1 TL Honig (bis zu 2)")]
    [InlineData("honig", "1 TL (bis zu 2) Honig")]
    [InlineData("honig", "1 TL Honig (max. 2)")]
    [InlineData("honig", "1 TL (max. 2) Honig")]
    [InlineData("honig", "1 TL Honig (maximal 2)")]
    [InlineData("honig", "1 TL Honig (höchstens 2)")]
    [InlineData("honig", "1 TL Honig, vielleicht 2")]
    [InlineData("honig", "1 TL Honig, knapp 2")]
    [InlineData("honig", "1 TL Honig (2x)")]
    [InlineData("honig", "1 TL Honig, extra zum Beträufeln")]
    [InlineData("honig", "1 TL Honig (großzügig bemessen)")]
    [InlineData("honig", "1 TL Honig, gehäuft und flüssig")]
    [InlineData("honig", "1 TL Honig (flüssig und gehäuft)")]
    [InlineData("honig", "1 TL Honig, je nach Geschmack auch 2")]
    [InlineData("honig", "1 TL Honig, je nach Süße 1-2")]
    [InlineData("honig", "je 1 TL Honig (Sauce und Dressing)")]
    [InlineData("mehl", "1 EL Mehl (bis zu 2 EL)")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, bis zu 2 Zehen")]
    [InlineData("knoblauch", "1 Zehe Knoblauch (bis zu 3 Stück)")]
    [InlineData("knoblauch", "1 Zehe Knoblauch (bis zu 2 kleine)")]
    [InlineData("knoblauch", "1 Zehe Knoblauch (bis zu 15)")]
    [InlineData("knoblauchpulver", "1 Prise Knoblauchpulver (bis zu 1 TL)")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, groß und gepresst")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, sehr groß und gepresst")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, ziemlich groß geraten")]
    [InlineData("knoblauchzehe", "1 Knoblauchzehe (groß und frisch)")]
    [InlineData("honig", "1 TL Honig (allerhöchstens 2)")]
    [InlineData("honig", "1 TL Honig, doppelte Menge")]
    [InlineData("honig", "1 TL Honig, zweimal")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, zwischen 1 und 2")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, bis zu einer Knolle")]
    [InlineData("knoblauch", "1 Zehe Knoblauch (bis zu einer halben Knolle)")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, groß & gepresst")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, groß bis sehr groß")]
    public void Embedded_LineThatLeavesTheAmountOpen_HasNoContent(string canonical, string raw)
    {
        Assert.NotNull(Embedded.Lookup(canonical));
        Assert.Null(Embedded.Lookup(canonical, raw));
    }

    [Theory]
    [InlineData("knoblauchpulver", "1 Prise Knoblauchpulver")]
    [InlineData("knoblauchpulver", "1 Prise(n) Knoblauchpulver")]
    [InlineData("honig", "1/2 TL Honig")]
    [InlineData("honig", "1 ½ TL flüssiger Honig")]
    [InlineData("honig", "1 TL Honig (ca. 7 g)")]
    [InlineData("honig", "Honig 3,5 %")] // a line of a product label
    [InlineData("mehl", "1 EL Mehl (Type 550)")]
    [InlineData("mehl", "1 EL Mehl für eine große Form")]
    [InlineData("knoblauch", "1 kleine Zehe Knoblauch, in 2-3 grosse Stücke geschnitten")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, 2 mm dünn geschnitten")]
    [InlineData("aprikose", "20 g große Aprikosen, in 4 Spalten geschnitten")]
    [InlineData("apfel", "2 mittelgroße Äpfel, geviertelt")]
    [InlineData("apfel", "2 m.-große Äpfel, in 2-3 cm Stücken")]
    [InlineData("honig", "1 TL guter Honig")]
    [InlineData("honig", "1 TL milder und flüssiger Honig")]
    [InlineData("honig", "je 1 TL Honig für das Dressing")]
    [InlineData("honig", "2 TL Honig (14 g)")]
    [InlineData("honig", "1 EL Honig (15 ml)")]
    [InlineData("knoblauchzehe", "1 Knoblauchzehe von mittlerer Größe")]
    [InlineData("aprikose", "20 g Aprikosen, in 4 Stücke geschnitten")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, in 4 Scheiben geschnitten")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, in dicke Scheiben geschnitten")]
    [InlineData("knoblauchzehe", "1 Knoblauchzehe, in 2 Stücke geschnitten")]
    [InlineData("knoblauchzehe", "1 Knoblauchzehe, in zwei Stücke geschnitten")]
    [InlineData("knoblauch", "2 Zehen Knoblauch (à 4 g)")]
    [InlineData("mehl", "1 EL Mehl (Vollkorn)")]
    [InlineData("mehl", "1 ½ EL Mehl (15 g)")]
    [InlineData("honig", "1 TL Honig, bis zu 5 Tage haltbar")]
    [InlineData("honig", "1 TL Honig, bis zu 15 Tage haltbar")]
    [InlineData("honig", "1 TL Honig, max. 2-3 Minuten erwärmt")]
    [InlineData("honig", "1 TL Honig, bis 40 °C erwärmt")]
    [InlineData("honig", "1 TL Honig, je nach Süße")]
    [InlineData("honig", "1 TL Honig (je nach Geschmack)")]
    [InlineData("honig", "1 TL Honig, erwärmt, bis eine glatte Masse entsteht")]
    [InlineData("honig", "1 TL Honig (knapp 7 g)")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, je nach Geschmack")]
    [InlineData("knoblauch", "1 Zehe Knoblauch (nicht zu groß)")]
    [InlineData("knoblauch", "1 Zehe Knoblauch, geschält und dick geschnitten")]
    [InlineData("mehl", "1 EL Mehl, zu 2 Kugeln geformt")]
    public void Embedded_LineWithOnePlainAmount_KeepsItsContent(string canonical, string raw) =>
        Assert.Same(Embedded.Lookup(canonical), Embedded.Lookup(canonical, raw));

    [Theory]
    [InlineData("""{ "thresholds": { "Gluten": 1 } }""")]
    [InlineData("""{ "thresholds": { "Fructose": 0 } }""")]
    [InlineData("""{ "thresholds": { "Fructose": 0.15 }, "foods": [ { "keys": ["x"], "contents": { "Sorbitol": 1 } } ] }""")]
    [InlineData("""{ "thresholds": { "Fructose": 0.15 }, "foods": [ { "keys": ["x"], "units": { "el": 0 } } ] }""")]
    [InlineData("""{ "thresholds": { "Fructose": 0.15 }, "foods": [ { "keys": ["x"] }, { "keys": ["X"] } ] }""")]
    [InlineData("""{ "foods": [ { "contents": {} } ] }""")]
    public void LoadFromJson_RejectsBadData(string json) =>
        Assert.Throws<InvalidOperationException>(() => TraitDoseRepository.LoadFromJson(json));
}
