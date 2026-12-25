using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Cheeses and milk products that long had no milk-free swap (sources.md DFC): the swap fixes Milk and
/// Lactose, never Histamine, and brings its own base (nuts, soy, barley, pulses) along.
/// </summary>
public class MilkFreeCheeseSwapTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static readonly CookingContext[] Contexts = Enum.GetValues<CookingContext>();

    private static List<Substitution> MilkFree(string ingredient, CookingContext context) =>
        [.. Kb.FindAll(ingredient, ingredient, context)
            .Where(s => !s.LabelCheck && s.Fixes?.Traits.HasFlag(FoodTraits.Milk) == true && s.Fixes.Lactose)];

    [Theory]
    [InlineData("pecorino", CookingContext.RawTopping, "Hefeflocken")]
    [InlineData("grana padano", CookingContext.RawTopping, "Hefeflocken")]
    [InlineData("parmigiano reggiano", CookingContext.RawTopping, "Hefeflocken")]
    [InlineData("sbrinz", CookingContext.RawTopping, "Hefeflocken")]
    [InlineData("halloumi", CookingContext.Searing, "Pflanzlicher Grillkäse")]
    [InlineData("halloumi", CookingContext.Any, "Fester Tofu, gewürzt")]
    [InlineData("camembert", CookingContext.Baking, "Pflanzlicher Camembert")]
    [InlineData("brie", CookingContext.Any, "Pflanzlicher Camembert")]
    [InlineData("gorgonzola", CookingContext.Sauce, "Pflanzlicher Blauschimmelkäse")]
    [InlineData("roquefort", CookingContext.RawTopping, "Pflanzlicher Blauschimmelkäse")]
    [InlineData("schafskäse", CookingContext.RawTopping, "Pflanzlicher Feta (Block)")]
    [InlineData("burrata", CookingContext.RawTopping, "Pflanzliche Burrata")]
    [InlineData("hüttenkäse", CookingContext.Any, "Tofu mit Sojajoghurt")]
    [InlineData("skyr", CookingContext.Any, "Pflanzliche Skyr-Alternative")]
    [InlineData("kondensmilch", CookingContext.Sauce, "Kokosmilch (vollfett)")]
    [InlineData("ghee", CookingContext.Searing, "Pflanzenöl (z. B. Rapsöl)")]
    [InlineData("butterschmalz", CookingContext.Searing, "Pflanzenöl (z. B. Rapsöl)")]
    [InlineData("vanilleeis", CookingContext.Any, "Veganes Vanilleeis")]
    public void MilkProduct_GetsAMilkFreeSwap_WithoutAHistamineClaim(string ingredient, CookingContext context, string expected)
    {
        var swaps = MilkFree(ingredient, context);

        Assert.Contains(expected, swaps.Select(s => s.ToDisplay));
        Assert.All(swaps, s => Assert.False(s.Fixes!.Histamine));
    }

    [Theory]
    [InlineData("skyr", "Laktosefreier Skyr")]
    [InlineData("burrata", "Laktosefreie Burrata")]
    [InlineData("burratina", "Laktosefreie Burrata")]
    [InlineData("vanilleeis", "Laktosefreies Vanilleeis")]
    public void LactoseFreeVersion_LeavesTheMilk(string ingredient, string expected)
    {
        var swap = Assert.Single(Kb.FindAll(ingredient, ingredient, CookingContext.Any), s => s.ToDisplay == expected);

        Assert.True(swap.Fixes!.Lactose);
        Assert.Equal(FoodTraits.None, swap.Fixes.Traits);
    }

    [Theory]
    [InlineData("pecorino")]
    [InlineData("grana padano")]
    public void HardCheese_GetsYeastFlakes_OnlyOverADish(string ingredient) =>
        Assert.Empty(MilkFree(ingredient, CookingContext.Baking));

    [Fact]
    public void YeastFlakes_AlsoTakeOutTheEggOfGranaPadano() =>
        Assert.All(MilkFree("grana padano", CookingContext.RawTopping), s => Assert.True(s.Fixes!.Traits.HasFlag(FoodTraits.Egg)));

    [Theory]
    [InlineData("pflanzengrillkäse", FoodTraits.Gluten | FoodTraits.Soy | FoodTraits.TreeNuts)]
    [InlineData("pflanzenblauschimmelkäse", FoodTraits.Pea | FoodTraits.Soy | FoodTraits.TreeNuts)]
    [InlineData("veganes vanilleeis", FoodTraits.Gluten | FoodTraits.Soy | FoodTraits.TreeNuts)]
    public void PlantProduct_SaysWhatItMayBeMadeOf(string substitute, FoodTraits may)
    {
        var profile = Kb.LookupProfile(substitute, substitute)!;

        Assert.False((profile.Contains | profile.MayContain).HasFlag(FoodTraits.Milk));
        Assert.Equal(may, profile.MayContain & may);
    }

    [Theory]
    [InlineData("paneer und ghee")]
    [InlineData("ghee und paneer")]
    [InlineData("halloumi mit paneer")]
    [InlineData("vanilleeis und schokoladeneis")]
    [InlineData("butter und paneer")]
    public void Swap_DoesNotSettleTheLactoseOfAFoodWithoutASwap(string line) =>
        Assert.DoesNotContain(Kb.FindAll(line, line, CookingContext.Any), s => s.Fixes is { Lactose: true });

    [Theory]
    [InlineData("halloumi und sahne", "Laktosefreie Sahne")]
    [InlineData("vanilleeis und milch", "Laktosefreies Vanilleeis")]
    [InlineData("burrata und tomaten", "Laktosefreie Burrata")]
    public void Swap_KeepsSettlingTheLactose_NextToFoodsThatHaveOne(string line, string expected) =>
        Assert.Contains(Kb.FindAll(line, line, CookingContext.Any), s => s.ToDisplay == expected && s.Fixes is { Lactose: true });

    [Theory]
    [InlineData("ghee und raclette")]
    [InlineData("camembert und appenzeller")]
    [InlineData("halloumi und manchego")]
    [InlineData("butter und raclette")]
    public void Swap_DoesNotSettleTheLittleLactoseOfACheeseWithoutASwap(string line) =>
        Assert.DoesNotContain(Kb.FindAll(line, line, CookingContext.Any), s => s.Fixes is { Lactose: true });

    [Theory]
    [InlineData("milch und raclette", "Laktosefreie Milch")]
    [InlineData("mozzarella und manchego", "Laktosefreier Mozzarella")]
    [InlineData("vanilleeis und raclette", "Veganes Vanilleeis")]
    public void Swap_TakesOutTheHighLactose_AndLeavesTheLittleOfTheCheese(string line, string swap)
    {
        var fixes = Assert.Single(Kb.FindAll(line, line, CookingContext.Any), s => s.ToDisplay == swap).Fixes!;

        Assert.True(fixes.Lactose);
        Assert.Equal(LactoseLoad.Low, fixes.Brings?.Lactose);
    }

    [Fact]
    public void Swap_KeepsWhatElseItFixes_WhenTheLactoseIsThatOfTheOtherFood()
    {
        var swap = Assert.Single(
            Kb.FindAll("rohmilch", "Rohmilch, laktosefrei, mit oder ohne Sahne", CookingContext.Any),
            s => s.ToDisplay == "Laktosefreie (pasteurisierte) Milch");

        Assert.True(swap.Fixes!.Histamine);
        Assert.False(swap.Fixes.Lactose);
    }

    [Theory]
    [InlineData("mürbeteig mit butter", "Veganer Mürbeteig")]
    [InlineData("feiner mürbeteig mit butter", "Veganer Mürbeteig")]
    public void Swap_OfAnEntryThatNamesBothFoods_SettlesBoth(string line, string expected) =>
        Assert.Contains(Kb.FindAll(line, line, CookingContext.Any), s => s.ToDisplay == expected && s.Fixes is { Lactose: true, Brings: null });

    [Fact]
    public void CrumbledTofu_ForCottageCheese_IsRatedNoMilderThanTofu()
    {
        var swap = Assert.Single(MilkFree("hüttenkäse", CookingContext.Any), s => s.ToDisplay == "Tofu mit Sojajoghurt");
        var own = Kb.LookupProfile(swap.Fixes!.SubstituteKey!, swap.ToDisplay)!;
        var tofu = Kb.LookupProfile("tofu", "tofu")!;

        Assert.True(own.Histamine.Class >= tofu.Histamine.Class);
        Assert.True((own.Contains | own.MayContain).HasFlag(tofu.Contains | FoodTraits.Gos));
    }

    [Theory]
    [InlineData("parmesan")]
    [InlineData("pecorino")]
    [InlineData("sbrinz")]
    public void VegetarianHardCheese_MayHoldEgg(string ingredient)
    {
        var swap = Assert.Single(Kb.FindAll(ingredient, ingredient, CookingContext.Any), s => s.ToDisplay.StartsWith("Vegetarischer Hartkäse", StringComparison.Ordinal));
        var own = Kb.LookupProfile(swap.Fixes!.SubstituteKey!, swap.ToDisplay)!;

        Assert.True(own.MayContain.HasFlag(FoodTraits.Egg));
        Assert.False((own.Contains | own.MayContain).HasFlag(FoodTraits.AnimalRennet));
    }

    /// <summary>Here the name holds only the first food, the other one stands behind a comma or in a bracket.</summary>
    [Theory]
    [InlineData("paneer", "250 g Paneer, in Ghee gebraten")]
    [InlineData("paneer", "250 g Paneer, Ghee zum Braten")]
    [InlineData("paneer", "Paneer (in Ghee gebraten)")]
    [InlineData("paneer", "250 g Paneer, in Butterschmalz gebraten")]
    [InlineData("paneer", "Paneer, in Butter gebraten")]
    [InlineData("tomaten und paneer", "Tomaten und Paneer, in Ghee gebraten")]
    [InlineData("raclettekäse", "Raclettekäse, z. B. mit Camembert")]
    [InlineData("raclettekäse", "Raclettekäse, dazu Gorgonzola")]
    [InlineData("schokoladeneis", "Schokoladeneis, mit Vanilleeis")]
    [InlineData("raclette", "Raclette, Halloumi")]
    [InlineData("halloumi", "Halloumi, in Ghee gebraten")]
    [InlineData("gouda", "Gouda (mit Butter bestrichen)")]
    [InlineData("manchego", "Manchego (Butter)")]
    [InlineData("käse", "Käse, z. B. mit Camembert")]
    [InlineData("käse", "Käse, dazu Gorgonzola")]
    [InlineData("camembert", "Camembert (Brie, Gorgonzola)")]
    [InlineData("raclettekäse; dazu halloumi", "Raclettekäse; dazu Halloumi")]
    [InlineData("raclette; ghee", "Raclette; Ghee")]
    [InlineData("butter-camembert", "Butter-Camembert")]
    [InlineData("butter; paneer", "Butter; Paneer")]
    [InlineData("butter", "Butter, dazu Paneer")]
    [InlineData("gorgonzola-mascarpone", "Gorgonzola-Mascarpone")]
    [InlineData("gorgonzola-sahne", "Gorgonzola-Sahne")]
    [InlineData("butter für 1 käsekuchen und sahne", "Butter für 1 Käsekuchen und Sahne")]
    [InlineData("hüttenkäse", "Hüttenkäse, geriebener Käse")]
    [InlineData("hüttenkäse", "Hüttenkäse, zerbröselter Schafskäse")]
    [InlineData("hüttenkäse", "Hüttenkäse (Schafskäse)")]
    [InlineData("camembert", "Camembert, Bergkäse")]
    [InlineData("bergkäse", "Bergkäse, Camembert")]
    [InlineData("halloumi", "Halloumi, Schafskäse")]
    [InlineData("schafskäse", "Schafskäse, Halloumi")]
    [InlineData("burrata", "Burrata, etwas Schafskäse")]
    [InlineData("gorgonzola", "Gorgonzola, geriebener Käse")]
    [InlineData("geriebener käse", "geriebener Käse, Gorgonzola")]
    [InlineData("ziegenkäse", "Ziegenkäse, Halloumi")]
    [InlineData("paneer", "Paneer (Halloumi)")]
    [InlineData("paneer – ghee", "Paneer – Ghee zum Braten")]
    [InlineData("paneer – dazu ghee", "Paneer – dazu Ghee")]
    [InlineData("raclettekäse", "Raclettekäse – dazu Camembert")]
    [InlineData("raclette - camembert - gorgonzola", "Raclette - Camembert - Gorgonzola")]
    [InlineData("halloumi - schafskäse", "Halloumi - Schafskäse")]
    [InlineData("skyr +50 ml sahne", "Skyr +50 ml Sahne")]
    [InlineData("raclette [gorgonzola]", "Raclette [Gorgonzola]")]
    [InlineData("camembert. gorgonzola", "Camembert. Gorgonzola")]
    [InlineData("schokoladeneis auf vanilleeis", "Schokoladeneis auf Vanilleeis")]
    [InlineData("raclette • halloumi", "Raclette • Halloumi")]
    public void Swap_LeavesTheMilk_OfTheOtherFoodInTheLine(string name, string line) =>
        Assert.All(Contexts, context => Assert.DoesNotContain(
            Kb.FindAll(name, line, context), s => !s.LabelCheck && s.Fixes?.Traits.HasFlag(FoodTraits.Milk) == true));

    [Theory]
    [InlineData("paneer", "250 g Paneer, in Ghee gebraten")]
    [InlineData("raclette", "Raclette, z. B. mit Camembert")]
    [InlineData("schokoladeneis", "Schokoladeneis, mit Vanilleeis")]
    [InlineData("raclette", "Raclette, Halloumi")]
    public void Swap_LeavesTheLactose_OfTheOtherFoodInTheLine(string name, string line) =>
        Assert.All(Contexts, context => Assert.DoesNotContain(Kb.FindAll(name, line, context), s => s.Fixes is { Lactose: true }));

    [Theory]
    [InlineData("reis", "Reis, in Ghee gebraten", "Pflanzenöl (z. B. Rapsöl)")]
    [InlineData("kartoffel", "Kartoffeln (in Butter gebraten)", "Pflanzenbutter (Block)")]
    [InlineData("käse", "Käse (z. B. Camembert)", "Pflanzlicher Camembert")]
    [InlineData("weichkäse", "Weichkäse (Brie)", "Pflanzlicher Camembert")]
    [InlineData("joghurt", "Joghurt (Skyr)", "Sojajoghurt (natur)")]
    [InlineData("hüttenkäse", "Hüttenkäse (körniger Frischkäse)", "Tofu mit Sojajoghurt")]
    [InlineData("ghee", "Ghee (geklärte Butter)", "Pflanzenbutter (Block)")]
    [InlineData("halloumi", "Halloumi, statt Feta", "Pflanzlicher Grillkäse")]
    public void Swap_KeepsSettlingTheMilk_NextToAHarmlessFoodOrAnotherNameOfIt(string name, string line, string expected) =>
        Assert.Contains(
            Contexts.SelectMany(context => Kb.FindAll(name, line, context)),
            s => s.ToDisplay == expected && s.Fixes is { Lactose: true, Brings: null } fixes && fixes.Traits.HasFlag(FoodTraits.Milk));

    [Theory]
    [InlineData("käse: raclette und camembert", "Käse: Raclette und Camembert")]
    [InlineData("käse: raclette", "Käse: Raclette, Camembert, Gorgonzola")]
    [InlineData("käse", "Käse: Raclette, Camembert, Gorgonzola")]
    [InlineData("camembert und käse", "Camembert, Käse zum Überbacken")]
    public void SwapForOneKind_LeavesTheMilkOfTheOtherKinds_PlantCheeseSettlesAll(string name, string line)
    {
        var swaps = Contexts.SelectMany(context => Kb.FindAll(name, line, context))
            .Where(s => !s.LabelCheck && s.Fixes?.Traits.HasFlag(FoodTraits.Milk) == true)
            .Select(s => s.ToDisplay).Distinct();

        Assert.Equal(["Pflanzlicher Reibkäse"], swaps);
    }

    /// <summary>What the food is for and how much fat it has are no further foods, in any spelling of the line.</summary>
    [Theory]
    [InlineData("butter für 1 kuchen", "100 g Butter für 1 Kuchen", "butter")]
    [InlineData("butter für 12 muffins", "Butter für 12 Muffins", "butter")]
    [InlineData("quark für 1 käsekuchen", "200 g Quark für 1 Käsekuchen", "quark")]
    [InlineData("butter", "Butter für 1/2 Käsekuchen", "butter")]
    [InlineData("milch", "500 ml Milch (3,5 % Fett)", "milch")]
    [InlineData("milch", "500 ml Milch, 3,5 % Fett", "milch")]
    [InlineData("magerquark", "500 g Magerquark, 0,2 % Fett", "quark")]
    [InlineData("skyr", "200 g Skyr (0,2 % Fett)", "skyr")]
    [InlineData("camembert", "200 g Camembert (45 % Fett i. Tr.)", "camembert")]
    [InlineData("halloumi", "Halloumi, 43 % Fett", "halloumi")]
    [InlineData("sahne-joghurt", "Sahne-Joghurt", "joghurt")]
    [InlineData("camembert-käse", "Camembert-Käse", "camembert")]
    [InlineData("butter", "Butter, gebräunt (Nussbutter)", "butter")]
    [InlineData("butter - zimmerwarm", "Butter - zimmerwarm", "butter")]
    [InlineData("milch", "Milch – Zimmertemperatur", "milch")]
    [InlineData("skyr [cremig]", "Skyr [cremig]", "skyr")]
    [InlineData("doppelrahm-frischkäse", "Doppelrahm-Frischkäse", "frischkäse")]
    [InlineData("grillkäse", "Grillkäse (Halloumi)", "halloumi")]
    public void Swap_KeepsSettlingTheMilk_NextToWhatIsNoFurtherFood(string name, string line, string plain)
    {
        var expected = MilkFree(plain, CookingContext.Any).ConvertAll(s => s.ToDisplay);
        var actual = Kb.FindAll(name, line, CookingContext.Any)
            .Where(s => s.Fixes is { Lactose: true, Brings: null } fixes && fixes.Traits.HasFlag(FoodTraits.Milk))
            .Select(s => s.ToDisplay).ToList();

        Assert.NotEmpty(expected);
        Assert.Subset(actual.ToHashSet(), expected.ToHashSet());
    }

    [Fact]
    public void VegetarianHardCheese_KeepsThePlantGratedCheese_InABake() =>
        Assert.Contains("Pflanzlicher Reibkäse", MilkFree("vegetarischer hartkäse", CookingContext.Baking).Select(s => s.ToDisplay));
}
