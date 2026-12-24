using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Spelt patties in rolls: gluten-free rolls leave the spelt, and rice for the couscous leaves the starch in the crumbs.</summary>
public class GrainFillingsTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("brötchen mit bratlingen aus dinkel")]
    [InlineData("brötchen mit bratlingen aus dinkelmehl")]
    [InlineData("brötchen mit bratlingen vom dinkel")]
    [InlineData("brötchen mit bratlingen auf basis von dinkel")]
    [InlineData("brötchen mit bratlingen aus linsen und dinkel")]
    [InlineData("brötchen mit käse und bratlingen aus dinkel")]
    [InlineData("brötchen mit dinkelbratlingen")]
    [InlineData("brötchen mit dinkel-gemüse-bratlingen")]
    [InlineData("brötchen mit dinkel bratlingen")]
    [InlineData("brot mit füllung aus dinkel")]
    [InlineData("brot mit füllung: dinkel")]
    [InlineData("brot mit füllung mit dinkel")]
    [InlineData("brötchen mit bratlingen mit dinkel")]
    [InlineData("brötchen mit dinkel-weizen-bratlingen")]
    [InlineData("brot mit dinkelaufstrich")]
    [InlineData("toastbrot mit bratlingen aus grünkern")]
    [InlineData("zwieback mit creme aus dinkel")]
    [InlineData("nudeln mit bällchen aus dinkel")]
    [InlineData("nudeln mit tofu aus dinkel")]
    [InlineData("mehl mit bratlingen aus dinkel")]
    public void FoodMadeOfGrain_KeepsItsGluten(string name)
    {
        Assert.Empty(Swaps(name, name, FoodTraits.Gluten));
        Assert.Empty(Swaps(name, name, FoodTraits.Wheat));
    }

    /// <summary>The parser leaves brackets and notes out of the name.</summary>
    [Theory]
    [InlineData("brötchen", "4 Brötchen (mit Bratlingen aus Dinkel)")]
    [InlineData("brötchen", "4 Brötchen (mit Bratlingen aus Linsen und Dinkel)")]
    [InlineData("brötchen", "4 Brötchen, mit Bratlingen aus Dinkel")]
    [InlineData("brötchen mit bratlingen", "4 Brötchen mit Bratlingen (Dinkel)")]
    [InlineData("brötchen mit bratlingen", "4 Brötchen mit Bratlingen (aus Dinkel)")]
    [InlineData("brötchen mit bratlingen", "4 Brötchen mit Bratlingen, aus Dinkel")]
    [InlineData("brötchen mit bratlingen", "4 Brötchen mit Bratlingen (Linsen, Dinkel)")]
    [InlineData("brötchen mit bratlingen", "4 Brötchen mit Bratlingen (Linsen, altes Brot und Ei)")]
    [InlineData("brötchen mit bratlingen", "4 Brötchen mit Bratlingen (enthält Dinkel)")]
    [InlineData("brötchen mit bratlingen", "4 Brötchen mit Bratlingen (zu 50 % aus Dinkel)")]
    [InlineData("brötchen mit bratlingen", "4 Brötchen mit Bratlingen (ohne Ei, mit Dinkel)")]
    public void GrainOnlyInTheLine_CountsToo(string name, string line) =>
        Assert.Empty(Swaps(name, line, FoodTraits.Gluten));

    [Theory]
    [InlineData("brötchen mit bratlingen aus roggen")]
    [InlineData("brot mit roggenbratlingen")]
    public void RyeFreeBread_LeavesTheRyeInItsFilling(string name) =>
        Assert.Empty(Swaps(name, name, FoodTraits.Rye));

    /// <summary>What the bread is baked of or with, and grain behind a food nobody makes of it, goes with the bread.</summary>
    [Theory]
    [InlineData("brötchen aus dinkel", "Brötchen aus Dinkel")]
    [InlineData("brötchen mit bratlingen", "Brötchen (aus Dinkel) mit Bratlingen")]
    [InlineData("brötchen aus dinkel mit füllung aus spinat", "Brötchen aus Dinkel mit Füllung aus Spinat")]
    [InlineData("brötchen mit käse aus dinkel", "Brötchen mit Käse aus Dinkel")]
    [InlineData("brötchen mit sesam aus dinkel", "Brötchen mit Sesam aus Dinkel")]
    [InlineData("brötchen mit körnern aus dinkel", "Brötchen mit Körnern aus Dinkel")]
    [InlineData("brötchen mit kernen", "Brötchen mit Kernen (Dinkel)")]
    [InlineData("brötchen mit teig aus dinkel", "Brötchen mit Teig aus Dinkel")]
    [InlineData("brötchen mit dinkelkruste", "Brötchen mit Dinkelkruste")]
    [InlineData("brötchen mit dinkelflocken", "Brötchen mit Dinkelflocken")]
    [InlineData("brötchen mit dinkel aus österreich", "Brötchen mit Dinkel aus Österreich")]
    [InlineData("brötchen mit weizenmehl typ 550", "Brötchen mit Weizenmehl Typ 550")]
    [InlineData("brötchen mit wurst vom metzger und roggenmehl", "Brötchen mit Wurst vom Metzger und Roggenmehl")]
    [InlineData("brötchen mit füllung aus käse", "Brötchen mit Füllung aus Käse")]
    [InlineData("brötchen mit bratlingen", "Brötchen mit Bratlingen (ohne Weizen)")]
    [InlineData("brötchen mit bratlingen", "Brötchen mit Bratlingen (weizenfrei)")]
    [InlineData("brötchen mit bratlingen", "Brötchen mit Bratlingen (weizen- und dinkelfrei)")]
    [InlineData("brötchen mit bratlingen", "Brötchen mit Bratlingen (kein Dinkel)")]
    [InlineData("brötchen mit bratlingen", "Brötchen mit Bratlingen (frei von Weizen, Roggen und Dinkel)")]
    [InlineData("brötchen mit bratlingen", "Brötchen mit Bratlingen (passen auch in Fladenbrot)")]
    [InlineData("brötchen mit bratlingen", "Brötchen mit Bratlingen (passen auch zu Dinkelbrot)")]
    [InlineData("brötchen mit weizenfreien bratlingen", "Brötchen mit weizenfreien Bratlingen")]
    [InlineData("brötchen mit roggen-weizen", "Brötchen mit Roggen-Weizen")]
    [InlineData("brötchen mit khorasanweizen", "Brötchen mit Khorasanweizen")]
    [InlineData("brötchen mit weizenmehl-type 550", "Brötchen mit Weizenmehl-Type 550")]
    [InlineData("brötchen mit roggenmehltype 1150", "Brötchen mit Roggenmehltype 1150")]
    [InlineData("brötchen mit dinkelkochstück", "Brötchen mit Dinkelkochstück")]
    [InlineData("brötchen mit roggenbrühstück", "Brötchen mit Roggenbrühstück")]
    [InlineData("brötchen mit roggenanstellgut", "Brötchen mit Roggenanstellgut")]
    [InlineData("brötchen mit salz aus dem meer und weizenmehl", "Brötchen mit Salz aus dem Meer und Weizenmehl")]
    [InlineData("brötchen mit gewürzen aus indien und weizenmehl", "Brötchen mit Gewürzen aus Indien und Weizenmehl")]
    [InlineData("brötchen mit kichererbsen aus der dose und weizenmehl", "Brötchen mit Kichererbsen aus der Dose und Weizenmehl")]
    [InlineData("brötchen mit salz mit dinkel", "Brötchen mit Salz mit Dinkel")]
    public void GrainOfTheBread_IsSwappedWithIt(string name, string line) =>
        Assert.Contains("Glutenfreie Brötchen", Swaps(name, line, FoodTraits.Gluten));

    /// <summary>Gluten-free crumbs may be made of wheat starch, which stays when only the couscous is swapped.</summary>
    [Theory]
    [InlineData("glutenfreies paniermehl und couscous", "Glutenfreies Paniermehl und Couscous")]
    [InlineData("couscous und glutenfreies paniermehl", "Couscous und glutenfreies Paniermehl")]
    [InlineData("paniermehl und couscous", "Paniermehl (glutenfrei) und Couscous")]
    [InlineData("glutenfreies brot und couscous", "Glutenfreies Brot und Couscous")]
    public void GlutenFreeFoodBeside_KeepsItsWheatStarchOpen(string name, string line)
    {
        Assert.Contains("Hirse", Swaps(name, line, FoodTraits.Gluten));
        Assert.Empty(Swaps(name, line, FoodTraits.Wheat));
    }

    [Theory]
    [InlineData("glutenfreie nudeln und couscous")]
    [InlineData("couscous und butter")]
    [InlineData("couscous und glutenfreie brühe")]
    public void FoodWithoutStarch_LeavesTheSwapWhole(string name) =>
        Assert.Contains("Hirse", Swaps(name, name, FoodTraits.Wheat));

    /// <summary>One gluten-free flour stands in for the ordinary one and its gluten-free kind.</summary>
    [Theory]
    [InlineData("weizenmehl und glutenfreies mehl", "200 g Weizenmehl und 100 g glutenfreies Mehl", "Glutenfreie Mehlmischung ohne Weizenstärke")]
    [InlineData("mehl und glutenfreies mehl", "200 g Mehl und 100 g glutenfreies Mehl", "Glutenfreie Mehlmischung ohne Weizenstärke")]
    [InlineData("glutenfreies mehl und weizenmehl", "Glutenfreies Mehl und Weizenmehl", "Glutenfreie Mehlmischung ohne Weizenstärke")]
    [InlineData("glutenfreies paniermehl und semmelbrösel", "Glutenfreies Paniermehl und Semmelbrösel", "Glutenfreies Paniermehl ohne Weizenstärke")]
    [InlineData("semmelbrösel und glutenfreies paniermehl", "Semmelbrösel und glutenfreies Paniermehl", "Glutenfreies Paniermehl ohne Weizenstärke")]
    public void GlutenFreeKindBeside_IsSwappedAlong(string name, string line, string swap) =>
        Assert.Contains(swap, Swaps(name, line, FoodTraits.Wheat));

    /// <summary>The swaps that settle all of the trait in the line.</summary>
    private static List<string> Swaps(string name, string line, FoodTraits trait) =>
        [.. Kb.FindAll(name, line, CookingContext.Any)
            .Where(s => !s.LabelCheck && s.Fixes?.Traits.HasFlag(trait) == true)
            .Select(s => s.ToDisplay)];
}
