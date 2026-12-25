using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Gluten-free swaps for finished bakes and breaded foods (sources.md, BSW). Most are baked or
/// breaded at home with a gluten-free mix, which may hold wheat starch, so only the swap "ohne
/// Weizenstärke" is offered for a wheat allergy.
/// </summary>
public class BakeSwapTests
{
    private const string WithoutStarch = " ohne Weizenstärke";

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Kuchen", "Glutenfreier Kuchen")]
    [InlineData("Schokoladenkuchen", "Glutenfreier Kuchen")]
    [InlineData("Milchreiskuchen", "Glutenfreier Kuchen")]
    [InlineData("Torte", "Glutenfreie Torte")]
    [InlineData("Nusstorte", "Glutenfreie Torte")]
    [InlineData("Obsttorten", "Glutenfreie Torte")]
    [InlineData("Linzertorte", "Glutenfreie Linzertorte")]
    [InlineData("Apfelstrudel", "Glutenfreier Strudel")]
    [InlineData("Nussgipfel", "Glutenfreie Gipfel")]
    [InlineData("Apfelwähe", "Glutenfreie Wähe")]
    [InlineData("Wähen", "Glutenfreie Wähe")]
    [InlineData("panierte Schnitzel", "Glutenfrei Paniertes")]
    [InlineData("paniertes Fischfilet", "Glutenfrei Paniertes")]
    [InlineData("Schnitzel, paniert", "Glutenfrei Paniertes")]
    [InlineData("Chicken Nuggets", "Glutenfreie Nuggets")]
    [InlineData("Tofu-Nuggets", "Glutenfreie Nuggets")]
    [InlineData("Fischnuggets", "Glutenfreie Nuggets")]
    [InlineData("Lachs-Nuggets", "Glutenfreie Nuggets")]
    public void GlutenAvoider_GetsTheSwap(string ingredient, string expected)
    {
        var (verdict, swap) = Rate(ingredient, FoodTraits.Gluten);

        Assert.Equal(Verdict.Yellow, verdict);
        Assert.Equal(expected, swap?.ToDisplay);
    }

    [Theory]
    [InlineData("Apfelkuchen", "Glutenfreier Kuchen")]
    [InlineData("Nusstorte", "Glutenfreie Torte")]
    [InlineData("Apfelstrudel", "Glutenfreier Strudel")]
    [InlineData("Nussgipfel", "Glutenfreie Gipfel")]
    [InlineData("Apfelwähe", "Glutenfreie Wähe")]
    [InlineData("panierte Schnitzel", "Glutenfrei Paniertes")]
    [InlineData("Chicken Nuggets", "Glutenfreie Nuggets")]
    public void WheatAvoider_GetsTheSwapWithoutWheatStarch(string ingredient, string swap)
    {
        Assert.Equal(swap + WithoutStarch, Rate(ingredient, FoodTraits.Wheat).Swap?.ToDisplay);
        Assert.Equal(swap + WithoutStarch, Rate(ingredient, FoodTraits.Gluten | FoodTraits.Wheat).Swap?.ToDisplay);
    }

    /// <summary>A cake the recipe already calls gluten-free may hold wheat starch: only the label tells.</summary>
    [Fact]
    public void GlutenFreeCake_IsFineForGlutenAndALabelCheckForWheat()
    {
        Assert.Equal(Verdict.Green, new RecipeScorer(Kb, Kb).Score([Line("glutenfreier Apfelkuchen")], Avoiding(FoodTraits.Gluten)).Verdict);
        Assert.True(Rate("glutenfreier Apfelkuchen", FoodTraits.Wheat).Swap?.LabelCheck);
    }

    /// <summary>The swap changes the dough or the coating, never the filling or the food inside.</summary>
    [Theory]
    [InlineData("Nussgipfel", FoodTraits.TreeNuts)]
    [InlineData("Nusstorte", FoodTraits.TreeNuts)]
    [InlineData("Pistazienkuchen", FoodTraits.Gos)]
    [InlineData("Quarkstrudel", FoodTraits.Milk)]
    [InlineData("Milchreiskuchen", FoodTraits.Milk)]
    [InlineData("paniertes Fischfilet", FoodTraits.Fish)]
    public void Filling_StaysAProblem(string ingredient, FoodTraits filling)
    {
        var swap = Rate(ingredient, FoodTraits.Gluten).Swap;

        Assert.True(swap!.Remaining!.Contains.HasFlag(filling));
        Assert.Null(Rate(ingredient, FoodTraits.Gluten | filling).Swap);
    }

    /// <summary>Onion, leek or artichoke bring fructans of their own; the dough is not the only source.</summary>
    [Theory]
    [InlineData("Zwiebelkuchen")]
    [InlineData("Lauchkuchen")]
    [InlineData("Zwiebelwähe")]
    [InlineData("Lauchwähe")]
    [InlineData("Zwiebelstrudel")]
    [InlineData("Lauchstrudel")]
    [InlineData("panierte Zwiebelringe")]
    [InlineData("panierte Artischocken")]
    [InlineData("Zwiebelbrot")]
    public void FillingWithFructans_IsSolvedForGlutenOnly(string ingredient)
    {
        Assert.Null(Rate(ingredient, FoodTraits.Fructans).Swap);
        Assert.Null(Rate(ingredient, FoodTraits.Gluten | FoodTraits.Fructans).Swap);

        var swap = Rate(ingredient, FoodTraits.Gluten).Swap;
        Assert.NotNull(swap);
        Assert.True(swap.Remaining!.Contains.HasFlag(FoodTraits.Fructans));
        Assert.NotNull(Rate(ingredient, FoodTraits.Wheat).Swap);
    }

    /// <summary>The spring onion greens replace the onion, not its breading.</summary>
    [Fact]
    public void SwapForTheFood_LeavesTheFructansOfTheBreading()
    {
        var greens = Kb.FindAll("panierte Zwiebelringe", "panierte Zwiebelringe", CookingContext.Any)
            .Single(s => s.ToDisplay == "Frühlingszwiebelgrün");

        Assert.False(greens.Fixes!.Traits.HasFlag(FoodTraits.Fructans));
        Assert.Equal("Frühlingszwiebelgrün", Rate("Zwiebeln", FoodTraits.Fructans).Swap?.ToDisplay);
    }

    [Theory]
    [InlineData("Apfelkuchen")]
    [InlineData("Quarkstrudel")]
    [InlineData("panierte Schnitzel")]
    [InlineData("Roggenbrot")]
    public void FillingWithoutFructans_IsSolvedForFructans(string ingredient) =>
        Assert.False(Rate(ingredient, FoodTraits.Fructans).Swap!.Remaining!.Contains.HasFlag(FoodTraits.Fructans));

    /// <summary>A breaded food is dipped in egg, so the swap says nothing for who avoids egg too.</summary>
    [Fact]
    public void Breaded_IsNoSwapForGlutenAndEgg() =>
        Assert.Null(Rate("panierte Schnitzel", FoodTraits.Gluten | FoodTraits.Egg).Swap);

    /// <summary>A food inside with gluten of its own keeps it: only the dough or the breading is swapped.</summary>
    [Theory]
    [InlineData("panierter Seitan")]
    [InlineData("Seitan, paniert")]
    [InlineData("panierte Seitanschnitzel")]
    [InlineData("panierte Tortellini")]
    [InlineData("panierte Maultaschen")]
    [InlineData("panierte Spätzle")]
    [InlineData("panierte Dinkelbratlinge")]
    [InlineData("Couscous-Nuggets")]
    [InlineData("panierte Nudeln")]
    [InlineData("Seitanstrudel")]
    [InlineData("Nudelstrudel")]
    [InlineData("Griessstrudel")]
    [InlineData("Couscous-Kuchen")]
    [InlineData("Strudel mit Grünkern")]
    [InlineData("Gemüsestrudel mit Grünkern")]
    [InlineData("Grünkern-Gemüse-Strudel")]
    [InlineData("Grünkernwähe")]
    [InlineData("Wähe mit Dinkel")]
    [InlineData("Strudel mit Weizenkörnern")]
    [InlineData("Dinkelkörner-Strudel")]
    [InlineData("Zartweizen-Strudel")]
    [InlineData("Emmerbratlinge, paniert")]
    [InlineData("200 g Seitan, mit Paniermehl paniert")]
    [InlineData("panierte Nudeln mit Paniermehl")]
    [InlineData("Strudel mit Spinat, Dinkel und Feta")]
    [InlineData("Strudel mit Spinat, Weizen und Feta")]
    [InlineData("Strudel mit Feta (und Dinkel)")]
    [InlineData("Strudel mit Linsen aus der Dose, Dinkel und Feta")]
    [InlineData("Wähe mit Lauch, Dinkel und Käse")]
    [InlineData("Strudel gefüllt Dinkel")]
    [InlineData("Strudel, gefüllt: Dinkel, Lauch")]
    [InlineData("panierte vegane Schnitzel")]
    [InlineData("Vegane Schnitzel, paniert")]
    [InlineData("panierte Veggie-Schnitzel")]
    [InlineData("paniertes veganes Cordon bleu")]
    [InlineData("Wähe mit veganem Speck")]
    [InlineData("Strudel mit Füllung aus Dinkel")]
    [InlineData("Strudel mit Apfelfüllung aus feinem Dinkel")]
    [InlineData("Strudel mit Bratlingen aus Dinkel")]
    [InlineData("Strudel mit Bratlingen aus Dinkelmehl")]
    [InlineData("Strudel mit Füllung aus Dinkelmehl")]
    [InlineData("Strudel mit Bratlingen aus Mehl")]
    [InlineData("Strudel mit Kartoffelpuffern aus Dinkel")]
    [InlineData("Strudel mit Hackfleisch aus Weizen")]
    [InlineData("Strudel mit Kochsahne aus Dinkel")]
    [InlineData("Strudel (Füllung Dinkel)")]
    [InlineData("Strudel (Dinkelfüllung)")]
    [InlineData("Strudel, Füllung: Dinkel und Lauch")]
    [InlineData("Wähe mit Belag aus Dinkel")]
    [InlineData("Strudel mit Linsen aus der Dose und Dinkel")]
    [InlineData("Strudel mit Äpfeln aus Dinkel mit Grünkern")]
    [InlineData("Strudel mit Linsen aus der Dose und Bratlingen aus Dinkelmehl")]
    [InlineData("Strudel mit Teig aus der Packung und Dinkel")]
    [InlineData("Mit Bratlingen aus Dinkel gefüllter Strudel")]
    [InlineData("Mit Puffern aus Dinkel gefüllter Strudel")]
    [InlineData("Torte mit Biskuits aus Dinkel")]
    [InlineData("Torte mit Löffelbiskuit aus Dinkel")]
    [InlineData("Biskuit für die Torte mit Butterkeksen")]
    [InlineData("Biskuit für die Torte und Butterkekse")]
    [InlineData("panierte Knödel mit Paniermehl")]
    [InlineData("panierte Grünkernbratlinge mit Paniermehl")]
    public void FoodInsideWithGluten_GetsNoSwap(string ingredient)
    {
        Assert.Null(Rate(ingredient, FoodTraits.Gluten).Swap);
        Assert.Null(Rate(ingredient, FoodTraits.Wheat).Swap);
    }

    /// <summary>Whether a dumpling holds wheat depends on the product, also without its breading.</summary>
    [Fact]
    public void FoodInsideThatMayHoldGluten_IsNotSolved() =>
        Assert.Null(Rate("panierte Knödel", FoodTraits.Gluten).Swap);

    /// <summary>The swap for nuggets replaces the whole product, so nothing of the vegan one stays.</summary>
    [Fact]
    public void VeganNuggets_KeepTheirSwap() =>
        Assert.Equal("Glutenfreie Nuggets", Rate("vegane Nuggets", FoodTraits.Gluten).Swap?.ToDisplay);

    /// <summary>The celery, carrot or soy under the breading, or the apple in the bread, still cross-reacts.</summary>
    [Theory]
    [InlineData("panierter Sellerie")]
    [InlineData("panierte Selleriescheiben")]
    [InlineData("panierte Karotten")]
    [InlineData("panierter Tofu")]
    [InlineData("Tofu-Nuggets")]
    [InlineData("Karotten-Nuggets")]
    [InlineData("Apfelstrudel")]
    [InlineData("Apfelbrot")]
    public void FoodInside_KeepsItsPollenKinds(string ingredient)
    {
        Assert.Null(Rate(ingredient, FoodTraits.BirchPollenFoods).Swap);
        Assert.Null(Rate(ingredient, FoodTraits.Gluten | FoodTraits.BirchPollenFoods).Swap);
        Assert.NotNull(Rate(ingredient, FoodTraits.Gluten).Swap);
    }

    /// <summary>Bread without rye is still a bread with apple.</summary>
    [Fact]
    public void AppleInTheBread_StaysWithTheRyeFreeSwap()
    {
        Assert.NotNull(Rate("Apfelbrot", FoodTraits.Rye).Swap);
        Assert.Null(Rate("Apfelbrot", FoodTraits.Rye | FoodTraits.BirchPollenFoods).Swap);
    }

    /// <summary>Oats count as gluten but are no wheat, so the patty inside only matters without gluten.</summary>
    [Fact]
    public void OatsInside_AreNoWheat()
    {
        Assert.Null(Rate("panierte Haferbratlinge", FoodTraits.Gluten).Swap);
        Assert.Equal("Glutenfrei Paniertes" + WithoutStarch, Rate("panierte Haferbratlinge", FoodTraits.Wheat).Swap?.ToDisplay);
    }

    /// <summary>A word for the grain, the dough or the breading itself is no second food.</summary>
    [Theory]
    [InlineData("Dinkelkuchen", "Glutenfreier Kuchen")]
    [InlineData("Kuchen aus Mürbeteig", "Glutenfreier Kuchen")]
    [InlineData("Biskuittorte", "Glutenfreie Torte")]
    [InlineData("Blätterteigstrudel", "Glutenfreier Strudel")]
    [InlineData("Kuchen mit Mürbeteig", "Glutenfreier Kuchen")]
    [InlineData("Kuchen mit Dinkelvollkornmehl", "Glutenfreier Kuchen")]
    [InlineData("Strudel mit Äpfeln aus Dinkel", "Glutenfreier Strudel")]
    [InlineData("Strudel mit Äpfeln aus Dinkelmehl", "Glutenfreier Strudel")]
    [InlineData("Kuchen mit Streuseln aus Butter und Mehl", "Glutenfreier Kuchen")]
    [InlineData("Strudel mit Linsen aus der Dose und Teig aus Dinkelmehl", "Glutenfreier Strudel")]
    [InlineData("Mit Äpfeln gefüllter Strudel aus Dinkel", "Glutenfreier Strudel")]
    [InlineData("Mit Äpfeln gefüllter Strudel aus Dinkelmehl", "Glutenfreier Strudel")]
    [InlineData("Torte mit Biskuit aus Dinkel", "Glutenfreie Torte")]
    [InlineData("Torte mit Biskuit aus Dinkelmehl", "Glutenfreie Torte")]
    [InlineData("paniertes Schnitzel mit Panade aus Mehl", "Glutenfrei Paniertes")]
    [InlineData("paniertes Schnitzel mit Panade aus Paniermehl", "Glutenfrei Paniertes")]
    [InlineData("Schnitzel paniert mit Panierung aus Mehl", "Glutenfrei Paniertes")]
    [InlineData("Strudel mit Füllung aus Äpfeln und Teig aus Dinkel", "Glutenfreier Strudel")]
    [InlineData("Strudel mit Füllung aus Äpfeln und Teig aus Dinkelmehl", "Glutenfreier Strudel")]
    [InlineData("Kuchen mit Streuseln aus Butter und Dinkel", "Glutenfreier Kuchen")]
    [InlineData("Wähe mit Boden aus Kartoffeln und Dinkel", "Glutenfreie Wähe")]
    [InlineData("Strudel mit Zwetschgen aus Bio-Dinkel", "Glutenfreier Strudel")]
    [InlineData("Strudel mit Zucchini aus Dinkel und Roggen", "Glutenfreier Strudel")]
    [InlineData("Kuchen mit Quark, aus Dinkel", "Glutenfreier Kuchen")]
    [InlineData("Strudel mit Lauch und Teig aus Dinkel", "Glutenfreier Strudel")]
    [InlineData("Wähe mit Boden aus Dinkel", "Glutenfreie Wähe")]
    [InlineData("Strudel aus Dinkel mit Apfelfüllung", "Glutenfreier Strudel")]
    [InlineData("Strudel, Füllung: Äpfel, Teig: Dinkel", "Glutenfreier Strudel")]
    [InlineData("Apfelstrudel mit Semmelbröseln", "Glutenfreier Strudel")]
    [InlineData("Emmerkuchen", "Glutenfreier Kuchen")]
    [InlineData("Schnitzel, mit Mehl paniert", "Glutenfrei Paniertes")]
    [InlineData("Schnitzel, mit Weizenmehl paniert", "Glutenfrei Paniertes")]
    [InlineData("paniertes Cordon bleu", "Glutenfrei Paniertes")]
    [InlineData("Hafer-Cookies", "Glutenfreie Cookies")]
    [InlineData("gefüllter Dinkelstrudel", "Glutenfreier Strudel")]
    [InlineData("Strudel mit Äpfeln, Dinkelmehl", "Glutenfreier Strudel")]
    [InlineData("Laugengipfel", "Glutenfreie Gipfel")]
    public void WordForTheDoughOrBreading_KeepsTheSwap(string ingredient, string expected) =>
        Assert.Equal(expected, Rate(ingredient, FoodTraits.Gluten).Swap?.ToDisplay);

    /// <summary>The recipe needs a dough there, so the finished bake is no swap for it.</summary>
    [Theory]
    [InlineData("1 Pck. Strudelteig für Apfelstrudel")]
    [InlineData("Blätterteig für den Strudel")]
    [InlineData("1 Kuchenteig für die Wähe")]
    [InlineData("1 Mürbeteig für Linzertorte")]
    public void DoughForABake_GetsNoBakeSwap(string ingredient) =>
        Assert.DoesNotContain(Kb.FindAll(ingredient, ingredient, CookingContext.Any),
            s => !s.LabelCheck && !IsDough(s) && (s.ToDisplay.Contains("Strudel", StringComparison.Ordinal)
                || s.ToDisplay.Contains("Wähe", StringComparison.Ordinal)
                || s.ToDisplay.Contains("torte", StringComparison.Ordinal)));

    [Theory]
    [InlineData("Kuchenteig für Quiche oder Wähe")]
    [InlineData("Blätterteig für Wähe oder Strudel")]
    [InlineData("Blätterteig für den Strudel oder die Wähe")]
    [InlineData("Hefeteig für Brötchen oder Brot")]
    [InlineData("Hefeteig für Brötchen")]
    public void DoughForEitherOfTwoBakes_GetsAGlutenFreeDoughAndNoBake(string ingredient)
    {
        Assert.True(Rate(ingredient, FoodTraits.Gluten).Swap is { } swap && IsDough(swap));
        Assert.NotEqual(Verdict.Green, Rate(ingredient, FoodTraits.Gluten).Verdict);
        Assert.DoesNotContain(Kb.FindAll(ingredient, ingredient, CookingContext.Any), s => s.Note == KnowledgeBase.EitherOrNote);
    }

    /// <summary>A bread with an entry of its own is baked from the flour like any other, so the line stays one flour.</summary>
    [Theory]
    [InlineData("Glutenfreies Mehl für Weihnachtsbrot oder Brötchen")]
    [InlineData("Glutenfreies Mehl für Brot oder Weihnachtsbrot")]
    [InlineData("Glutenfreies Mehl für Weihnachtsbrot oder Kuchen")]
    [InlineData("Glutenfreies Mehl für Brot oder Christbrot")]
    [InlineData("Glutenfreies Mehl für Brot oder Osterbrot")]
    [InlineData("Glutenfreies Mehl für Klosterbrot oder Brötchen")]
    [InlineData("Glutenfreies Mehl für Weihnachts-Brot oder Brötchen")]
    [InlineData("Glutenfreies Mehl für Brot oder Weihnachts-Brot")]
    [InlineData("Glutenfreies Mehl für Weihnachts-Brote oder Brötchen")]
    [InlineData("Glutenfreies Mehl für Brot oder Weihnachts-Brote")]
    [InlineData("Glutenfreies Mehl für Christ-Brot oder Brötchen")]
    [InlineData("Glutenfreies Mehl für Brot oder Christ-Brote")]
    [InlineData("Glutenfreies Mehl für Oster-Brot oder Brötchen")]
    [InlineData("Glutenfreies Mehl für Brot oder Oster-Brote")]
    [InlineData("Glutenfreies Mehl für Brot oder Christbrote")]
    public void GlutenFreeFlourForAFestiveBread_StaysGlutenFree(string ingredient) =>
        Assert.False(Kb.LookupProfile(ingredient, ingredient)?.Contains.HasFlag(FoodTraits.Gluten) ?? true);

    [Theory]
    [InlineData("Mehl für Weihnachtsbrot oder Brötchen")]
    [InlineData("Mehl für Brot oder Weihnachtsbrot")]
    [InlineData("Mehl für Brot oder Osterbrot")]
    [InlineData("Mehl für Weihnachts-Brot oder Brötchen")]
    [InlineData("Mehl für Brot oder Weihnachts-Brote")]
    [InlineData("Mehl für Christ-Brot oder Brötchen")]
    [InlineData("Mehl für Brot oder Oster-Brot")]
    public void FlourForAFestiveBread_IsNoChoice(string ingredient) =>
        Assert.DoesNotContain(Kb.FindAll(ingredient, ingredient, CookingContext.Any), s => s.Note == KnowledgeBase.EitherOrNote);

    private static bool IsDough(Substitution swap) => swap.ToDisplay.Contains("teig", StringComparison.Ordinal);

    /// <summary>Behind the "oder" stands a food to take instead of the dough, so the line keeps both to pick from.</summary>
    [Theory]
    [InlineData("Kuchenteig für die Wähe oder Blätterteig")]
    [InlineData("Mehl für den Kuchen oder fertige Linzertorte")]
    public void FoodInsteadOfTheDough_StaysAChoice(string ingredient) =>
        Assert.Contains(Kb.FindAll(ingredient, ingredient, CookingContext.Any), s => s.Note == KnowledgeBase.EitherOrNote);

    /// <summary>Nobody makes these from the flour before them, so "glutenfrei" does not clear them.</summary>
    [Theory]
    [InlineData("glutenfreies Mehl für Kuchen oder Couscous")]
    [InlineData("glutenfreies Mehl für Kuchen oder Bulgur")]
    [InlineData("glutenfreies Mehl für Kuchen oder Grieß")]
    [InlineData("glutenfreies Mehl für Kuchen oder Seitan")]
    [InlineData("glutenfreies Mehl für Brot oder Graupen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Ebly")]
    [InlineData("glutenfreies Mehl für Kuchen oder Zwieback")]
    [InlineData("glutenfreies Mehl für Kuchen oder Croutons")]
    [InlineData("glutenfreies Mehl für Kuchen oder Nudeln")]
    [InlineData("glutenfreies Mehl für Kuchen oder Nuggets")]
    [InlineData("glutenfreies Mehl für Kuchen oder Brotwürfel")]
    [InlineData("glutenfreies Mehl für Kuchen oder Semmelwürfel")]
    [InlineData("glutenfreies Mehl für Kuchen oder Croissantwürfel")]
    [InlineData("glutenfreies Mehl für Kuchen oder Knäckebrot")]
    [InlineData("glutenfreies Mehl für Kuchen oder Salzstangen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Eiswaffeln")]
    [InlineData("glutenfreies Mehl für Kuchen oder Reiswaffeln")]
    [InlineData("glutenfreies Mehl für Kuchen oder Altbrot")]
    [InlineData("glutenfreies Mehl für Kuchen oder Fertigkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Köttbullar")]
    [InlineData("glutenfreies Mehl für Kuchen oder Yufka")]
    [InlineData("glutenfreies Mehl für Brotwürfel oder Kuchen")]
    [InlineData("glutenfreier Mürbeteig für Kuchen oder Knäckebrot")]
    [InlineData("glutenfreies Butter Weizenmehl für Kuchen oder Brot")]
    [InlineData("glutenfreier Kuchenteig für Quiche oder Couscous")]
    [InlineData("glutenfreies Mehl für Kuchen oder Dinkelbrot")]
    [InlineData("glutenfreies Mehl für Kuchen oder Weizenbrot")]
    [InlineData("glutenfreies Mehl für Kuchen oder Weizenbrötchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Roggenbrot")]
    [InlineData("glutenfreies Mehl für Kuchen oder Roggenbrötchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Weizentortillas")]
    [InlineData("glutenfreies Mehl für Kuchen oder Dinkelwaffeln")]
    [InlineData("glutenfreies Mehl für Kuchen oder Dinkelkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Emmerkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Grießkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Zwiebacktorte")]
    [InlineData("glutenfreies Mehl für Kuchen oder Waffelhörnchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Grahamkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Cornflakeskuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Dinkel-Brot")]
    [InlineData("glutenfreies Mehl für Dinkelbrot oder Kuchen")]
    [InlineData("glutenfreies Mehl für Brot oder Dinkelbrot")]
    [InlineData("glutenfreier Mürbeteig für Quiche oder Dinkelbrot")]
    [InlineData("glutenfreies Mehl für Kuchen oder Haferflockenkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Haferkleiekuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Hafersahnetorte")]
    [InlineData("glutenfreies Mehl für Kuchen oder Getreideflockenkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Müsliriegelkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Malzkaffeekuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Keksbodenkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Mischbrot")]
    [InlineData("glutenfreies Mehl für Kuchen oder Bauernmischbrot")]
    [InlineData("glutenfreies Mehl für Kuchen oder Kartoffelmischbrot")]
    [InlineData("glutenfreies Mehl für Kuchen oder Mehrkornkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Urkorntorte")]
    [InlineData("glutenfreies Mehl für Kuchen oder Oreotorte")]
    [InlineData("glutenfreies Mehl für Haferflockenkuchen oder Brot")]
    [InlineData("glutenfreier Mürbeteig für Quiche oder Mischbrot")]
    public void GrainProductBehindThePurpose_KeepsItsGluten(string ingredient)
    {
        Assert.True(Kb.LookupProfile(ingredient, ingredient)!.Contains.HasFlag(FoodTraits.Gluten));
        Assert.NotEqual(Verdict.Green, Rate(ingredient, FoodTraits.Gluten).Verdict);
    }

    [Theory]
    [InlineData("glutenfreies Mehl für Kuchen oder Brot")]
    [InlineData("glutenfreies Mehl für Kuchen oder Vollkornbrot")]
    [InlineData("glutenfreies Mehl für Kuchen oder Toastbrot")]
    [InlineData("glutenfreies Mehl für Kuchen oder Waffeln")]
    [InlineData("glutenfreies Mehl für Kuchen oder Pizzaboden")]
    [InlineData("glutenfreies Mehl für Kuchen oder Brötchen")]
    [InlineData("glutenfreies Mehl für Apfelkuchen oder Zimtschnecken")]
    [InlineData("glutenfreies Mehl für Kuchen oder Biskuittorte")]
    [InlineData("glutenfreies Mehl für Kuchen oder Schokoladenkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Käsekuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Buchweizenkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Marmorkuchen")]
    [InlineData("glutenfreies Mehl für Kuchen oder Geburtstagstorte")]
    [InlineData("glutenfreies Mehl für Kuchen oder Apfelstrudel")]
    [InlineData("glutenfreier Kuchenteig für Quiche oder Wähe")]
    public void GlutenFreeDoughForEitherOfTwoBakes_IsFine(string ingredient) =>
        Assert.Equal(Verdict.Green, new RecipeScorer(Kb, Kb).Score([Line(ingredient)], Avoiding(FoodTraits.Gluten)).Verdict);

    /// <summary>A bare "Teig" has no entry of its own, so only the choice between the bakes tells its gluten.</summary>
    [Fact]
    public void BareDoughForEitherOfTwoBakes_KeepsItsGluten() =>
        Assert.True(Kb.LookupProfile("Teig für Quiche oder Wähe", "Teig für Quiche oder Wähe")!.Contains.HasFlag(FoodTraits.Gluten));

    /// <summary>A finished biscuit is no swap for the flour it is baked from.</summary>
    [Theory]
    [InlineData("Mehl für Butterkekse")]
    [InlineData("Mehl für Butterkekse oder Kuchen")]
    public void FlourForABiscuit_GetsNoFinishedBiscuit(string ingredient) =>
        Assert.DoesNotContain(Kb.FindAll(ingredient, ingredient, CookingContext.Any), s => s.ToDisplay == "Vegane Butterkekse");

    /// <summary>"glutenfrei" and "vegan" are said of the first food only, also when the line then names two bakes.</summary>
    [Theory]
    [InlineData("glutenfreies Mehl oder Weizenmehl für Kuchen oder Brot", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("glutenfreier Mürbeteig oder Blätterteig für Quiche oder Wähe", FoodTraits.Gluten)]
    [InlineData("glutenfreies Mehl und Weizenmehl für Kuchen oder Brot", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("glutenfreies Mehl sowie Weizenmehl für Kuchen oder Brot", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("glutenfreies Mehl mit Weizenmehl für Kuchen oder Brot", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("veganer Blätterteig oder Butterblätterteig für Quiche oder Wähe", FoodTraits.Milk)]
    [InlineData("veganer Mürbeteig oder Butterteig für Quiche oder Wähe", FoodTraits.Milk)]
    public void SecondDoughBeforeThePurpose_KeepsItsTraits(string ingredient, FoodTraits traits)
    {
        Assert.Equal(traits, Kb.LookupProfile(ingredient, ingredient)!.Contains & traits);
        Assert.NotEqual(Verdict.Green, Rate(ingredient, traits).Verdict);
    }

    [Theory]
    [InlineData("Reismehl oder Weizenmehl für Kuchen oder Brot", "Reismehl")]
    [InlineData("Maismehl oder Mehl für Kuchen oder Quiche", "Maismehl")]
    [InlineData("Mandelmehl für Kuchen oder Brot", "Mandelmehl")]
    [InlineData("Butter oder Kuchenteig für Quiche oder Wähe", "Butter")]
    public void SafeFoodBeforeThePurpose_StaysThePick(string ingredient, string expected) =>
        Assert.StartsWith(expected, Rate(ingredient, FoodTraits.Gluten).Swap?.ToDisplay, StringComparison.Ordinal);

    /// <summary>The flour takes away only the gluten-free swaps of what stands in its purpose.</summary>
    [Theory]
    [InlineData("2 EL Mehl für die Form und 100 g Butter", "Pflanzenbutter (Block)")]
    [InlineData("Mehl für den Hefeteig mit Milch", "Haferdrink")]
    public void FoodBehindThePurposeOfFlour_KeepsItsSwap(string ingredient, string expected) =>
        Assert.Equal(expected, Rate(ingredient, FoodTraits.Milk).Swap?.ToDisplay);

    /// <summary>What the flour is for or the crumbs are made of is no second food in the line.</summary>
    [Theory]
    [InlineData("200 g Mehl für den Zwiebelkuchen", "Glutenfreie Mehlmischung")]
    [InlineData("Mehl für Spätzle", "Glutenfreie Mehlmischung")]
    [InlineData("Pizzamehl", "Glutenfreie Mehlmischung")]
    [InlineData("Spätzle-Mehl", "Glutenfreie Mehlmischung")]
    [InlineData("Gersten-Mehl", "Glutenfreie Mehlmischung")]
    [InlineData("Mehl für Kuchen und Spätzle", "Glutenfreie Mehlmischung")]
    [InlineData("500 g Mehl für Pizza und Brot", "Glutenfreie Mehlmischung")]
    [InlineData("Mehl für Nudeln", "Glutenfreie Mehlmischung")]
    [InlineData("Mehl für die Brötchen", "Glutenfreie Mehlmischung")]
    [InlineData("200 g Mehl mit 1 TL Backpulver", "Glutenfreie Mehlmischung")]
    [InlineData("Mehl und Backpulver", "Glutenfreie Mehlmischung")]
    [InlineData("Gersten- und Weizenmehl", "Glutenfreie Mehlmischung")]
    [InlineData("Mehl aus Grünkern", "Glutenfreie Mehlmischung")]
    [InlineData("Paniermehl aus alten Brötchen", "Glutenfreies Paniermehl")]
    [InlineData("Paniermehl aus dem alten Brot", "Glutenfreies Paniermehl")]
    [InlineData("Semmelbrösel, selbst gemacht aus altem Brot", "Glutenfreies Paniermehl")]
    [InlineData("Paniermehl (oder Zwieback)", "Glutenfreies Paniermehl")]
    public void WordAboutTheFlour_KeepsItsSwap(string ingredient, string expected)
    {
        Assert.Equal(expected, Rate(ingredient, FoodTraits.Gluten).Swap?.ToDisplay);
        Assert.Equal(expected, Rate(ingredient, FoodTraits.Fructans).Swap?.ToDisplay);
    }

    /// <summary>Without flour in the line the bread it is for is the only thing to swap.</summary>
    [Fact]
    public void ButterForTheBread_KeepsTheSwapOfTheBread() =>
        Assert.Equal("Glutenfreies Brot", Rate("Butter für Brot", FoodTraits.Gluten).Swap?.ToDisplay);

    /// <summary>Onion flour is onion, not flour for onions.</summary>
    [Fact]
    public void OnionCrumbs_KeepTheirFructans() =>
        Assert.Null(Rate("Zwiebel-Paniermehl", FoodTraits.Fructans).Swap);

    /// <summary>Emmer is wheat in compounds too; "Schlemmer" only holds the letters.</summary>
    [Theory]
    [InlineData("Emmerbratlinge", true)]
    [InlineData("Schlemmertopf", false)]
    public void Emmer_CountsAtTheStartOfAWord(string ingredient, bool wheat) =>
        Assert.Equal(wheat, TraitMatcher.LoadEmbedded().Match(ingredient, string.Empty).Contains.HasFlag(FoodTraits.Wheat));

    /// <summary>"Glutenfrei" took the fructans of the grain, so the swap for the food solves the rest.</summary>
    [Theory]
    [InlineData("Knoblauch-Baguette, glutenfrei", "Knoblauchöl")]
    [InlineData("glutenfreie panierte Zwiebelringe", "Frühlingszwiebelgrün")]
    public void GlutenFreeLine_GetsTheSwapForTheFood(string ingredient, string expected) =>
        Assert.Equal(expected, Rate(ingredient, FoodTraits.Fructans).Swap?.ToDisplay);

    [Theory]
    [InlineData("Reiskuchen")]
    [InlineData("Butter für den Kuchen")]
    [InlineData("unpanierte Schnitzel")]
    public void LineWithoutGlutenOfABake_GetsNoBakeSwap(string ingredient) =>
        Assert.DoesNotContain(Kb.FindAll(ingredient, ingredient, CookingContext.Any),
            s => s.Fixes?.Traits.HasFlag(FoodTraits.Gluten) == true && !s.LabelCheck);

    /// <summary>The soy sauce brings gluten, but no fructans: the pasta swap still settles those.</summary>
    [Theory]
    [InlineData("Nudeln in Sojasauce", "Glutenfreie Nudeln")]
    [InlineData("Brot in Bier", "Glutenfreies Brot")]
    public void MediumWithGluten_LeavesTheSwapForFructans(string ingredient, string expected)
    {
        Assert.Equal(expected, Rate(ingredient, FoodTraits.Fructans).Swap?.ToDisplay);
        Assert.Null(Rate(ingredient, FoodTraits.Gluten).Swap);
    }

    [Theory]
    [InlineData("Tofu-Nuggets in Tomatensauce")]
    [InlineData("Lachs-Nuggets in Tomatensauce")]
    [InlineData("Chicken Nuggets in Tomatensauce")]
    public void NuggetsInASauce_KeepTheirSwap(string ingredient)
    {
        Assert.Equal("Glutenfreie Nuggets", Rate(ingredient, FoodTraits.Gluten).Swap?.ToDisplay);
        Assert.Equal("Glutenfreie Nuggets" + WithoutStarch, Rate(ingredient, FoodTraits.Wheat).Swap?.ToDisplay);
    }

    /// <summary>What an "ohne … mit" adds is a food inside: with gluten of its own it stays.</summary>
    [Theory]
    [InlineData("Strudel ohne Zucker mit Dinkel")]
    [InlineData("Strudel ohne Ei mit Nudeln")]
    [InlineData("Wähe ohne Käse mit veganem Speck")]
    [InlineData("Strudel ohne Ei mit Nudeln und glutenfreiem Brot")]
    public void AddedFoodWithGluten_GetsNoSwap(string ingredient)
    {
        Assert.Null(Rate(ingredient, FoodTraits.Gluten).Swap);
        Assert.Null(Rate(ingredient, FoodTraits.Wheat).Swap);
    }

    /// <summary>A qualifier of the added food clears that food, so only the dough is left to swap.</summary>
    [Theory]
    [InlineData("Strudel ohne Ei mit glutenfreien Nudeln", "Glutenfreier Strudel")]
    [InlineData("Kuchen ohne Zucker mit Mandeln", "Glutenfreier Kuchen")]
    [InlineData("Kuchen ohne Zucker mit Dinkelmehl", "Glutenfreier Kuchen")]
    public void AddedFoodWithoutGluten_KeepsTheSwap(string ingredient, string expected) =>
        Assert.Equal(expected, Rate(ingredient, FoodTraits.Gluten).Swap?.ToDisplay);

    private static RecipeIngredient Line(string ingredient) =>
        new("4 " + ingredient, ingredient, null, StructuralRole.Supporting, CookingContext.Any);

    private static IntoleranceSettings Avoiding(FoodTraits avoid) =>
        new IntoleranceSettings(false, false, true) with { Avoid = avoid };

    private static (Verdict Verdict, Substitution? Swap) Rate(string ingredient, FoodTraits avoid)
    {
        var settings = Avoiding(avoid);
        var assessment = new RecipeScorer(Kb, Kb).Score([Line(ingredient)], settings);
        return (assessment.Verdict, VerdictRule.ChooseSubstitution(assessment.Flags.Single(), [settings]));
    }
}
