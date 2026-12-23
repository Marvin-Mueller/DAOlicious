using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>A gluten-free swap settles only its own food: the other food with gluten in the line keeps it.</summary>
public class GrainsSideBySideTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("nudeln mit paniermehl")]
    [InlineData("paniermehl und nudeln")]
    [InlineData("brot mit nudeln")]
    [InlineData("brötchen & bier")]
    [InlineData("mehl und paniermehl")]
    [InlineData("couscous mit salz und grünkern")]
    [InlineData("nudeln in olivenöl und dinkel")]
    [InlineData("nudeln mit grünkern")]
    [InlineData("nudeln mit dinkelkörnern")]
    [InlineData("nudeln mit butter und weizenmehl")]
    [InlineData("nudeln mit mehl")]
    [InlineData("brot mit dinkelmehl bestäubt")]
    [InlineData("strudel und dinkel")]
    [InlineData("strudel in spinat und dinkel")]
    [InlineData("weizenmehl mit strudel")]
    [InlineData("panierte schnitzel und paniermehl")]
    [InlineData("panierte knödel mit paniermehl")]
    [InlineData("panierte grünkernbratlinge mit paniermehl")]
    public void TwoFoodsWithGluten_GetNoSwapForOne(string name)
    {
        Assert.Null(Swap(name, "200 g " + name, FoodTraits.Gluten));
        Assert.Null(Swap(name, "200 g " + name, FoodTraits.Wheat));
    }

    /// <summary>The parser leaves the second food out of these names, so only the line tells.</summary>
    [Theory]
    [InlineData("nudeln", "200 g Nudeln (mit Paniermehl)")]
    [InlineData("brot", "1 Brot, gefüllt mit Couscous")]
    [InlineData("weizenmehl", "200 g Weizenmehl (mit Spätzle)")]
    [InlineData("mehl mit haferflocken", "200 g Mehl mit Haferflocken")]
    [InlineData("nudeln", "200 g Nudeln (mit etwa 50 g Paniermehl)")]
    [InlineData("nudeln", "etwa 200 g Nudeln (mit Paniermehl)")]
    [InlineData("brot", "1 Brot, wie gewohnt gefüllt mit Couscous")]
    [InlineData("nudeln", "200 g Nudeln (Mit Paniermehl)")]
    [InlineData("nudeln", "200 g Nudeln (und Paniermehl)")]
    [InlineData("brot", "1 Brot (gefüllt mit Couscous oder Bulgur)")]
    [InlineData("brötchen", "2 Brötchen, mit dem Brotmesser halbiert, mit Paniermehl")]
    public void SecondFoodOnlyInTheLine_CountsToo(string name, string line) =>
        Assert.Null(Swap(name, line, FoodTraits.Gluten));

    [Theory]
    [InlineData("mehl und weizenmehl", "Glutenfreie Mehlmischung")]
    [InlineData("mehl und backpulver", "Glutenfreie Mehlmischung")]
    [InlineData("mehl für kuchen und spätzle", "Glutenfreie Mehlmischung")]
    [InlineData("fett und paniermehl", "Glutenfreies Paniermehl")]
    [InlineData("butter und brot", "Glutenfreies Brot")]
    [InlineData("brötchen mit wurst", "Glutenfreie Brötchen")]
    [InlineData("kuchen mit mürbeteig", "Glutenfreier Kuchen")]
    [InlineData("kuchen mit äpfeln und dinkelmehl", "Glutenfreier Kuchen")]
    [InlineData("panierte schnitzel mit paniermehl", "Glutenfreies Paniermehl")]
    [InlineData("schnitzel paniert mit mehl und paniermehl", "Glutenfrei Paniertes")]
    [InlineData("panierte schnitzel mit paniermehl aus dinkel", "Glutenfreies Paniermehl")]
    [InlineData("nudeln mit hartweizengriess", "Glutenfreie Nudeln")]
    [InlineData("nudeln mit ei und hartweizengriess", "Glutenfreie Nudeln")]
    [InlineData("brot mit weizenmehl", "Glutenfreies Brot")]
    [InlineData("brot mit weizenmehl und roggenmehl", "Glutenfreies Brot")]
    [InlineData("brot mit dinkelkörnern", "Glutenfreies Brot")]
    [InlineData("brot mit dinkel", "Glutenfreies Brot")]
    [InlineData("bier mit gerstenmalz", "Glutenfreies Bier")]
    public void OneFoodWithGluten_KeepsItsSwap(string name, string expected) =>
        Assert.Equal(expected, Swap(name, "200 g " + name, FoodTraits.Gluten)?.ToDisplay);

    /// <summary>A choice or an example names no further food.</summary>
    [Theory]
    [InlineData("nudeln mit ei oder spaghetti", "200 g Nudeln mit Ei oder Spaghetti", "Glutenfreie Nudeln")]
    [InlineData("brot mit kernen oder brötchen", "1 Brot mit Kernen (oder Brötchen)", "Glutenfreies Brot")]
    [InlineData("mehl mit type 405", "200 g Mehl mit Type 405, z.B. Dinkelmehl", "Glutenfreie Mehlmischung")]
    [InlineData("nudeln mit ei", "200 g Nudeln mit Ei (z. B. Spaghetti)", "Glutenfreie Nudeln")]
    [InlineData("mehl", "200 g Mehl, mit Backpulver gemischt (z. B. Weizenmehl, Dinkel)", "Glutenfreie Mehlmischung")]
    [InlineData("nudeln", "200 g Nudeln, mit Ei, wahlweise Paniermehl", "Glutenfreie Nudeln")]
    [InlineData("nudeln", "200 g Nudeln (nicht mit Paniermehl)", "Glutenfreie Nudeln")]
    [InlineData("mehl", "200 g Mehl (mit Hefe oder Spätzle)", "Glutenfreie Mehlmischung")]
    [InlineData("schnitzel", "2 Schnitzel, mit Mehl und Paniermehl paniert", "Glutenfrei Paniertes")]
    public void WordThatIsNoSecondFood_KeepsTheSwap(string name, string line, string expected) =>
        Assert.Equal(expected, Swap(name, line, FoodTraits.Gluten)?.ToDisplay);

    /// <summary>Tools and what is made of the food are no foods beside it, nor is the grain it is made of.</summary>
    [Theory]
    [InlineData("brötchen", "2 Brötchen, mit dem Brotmesser halbiert", "Glutenfreie Brötchen")]
    [InlineData("toastbrot", "4 Scheiben Toastbrot, mit dem Nudelholz flach gerollt", "Glutenfreies Brot")]
    [InlineData("brot", "4 Scheiben Brot, mit Butter bestrichen und getoastet", "Glutenfreies Brot")]
    [InlineData("brot", "1 Brot (mit Sauerteig und Roggenmehl)", "Glutenfreies Brot")]
    [InlineData("mehl", "200 g Mehl (mit Weizen und Roggen)", "Glutenfreie Mehlmischung")]
    [InlineData("mehl", "200 g Mehl, mit Ei zu Nudelteig verarbeitet", "Glutenfreie Mehlmischung")]
    [InlineData("mehl", "200 g Mehl, mit Ei zu einem glatten Nudelteig verknetet", "Glutenfreie Mehlmischung")]
    [InlineData("nudeln", "500 g Nudeln (mit Hartweizengrieß)", "Glutenfreie Nudeln")]
    [InlineData("nudeln", "500 g Nudeln mit Hartweizengrieß", "Glutenfreie Nudeln")]
    [InlineData("sojasauce", "2 EL Sojasauce (mit Weizen)", "Tamari ohne Weizen")]
    [InlineData("brot", "1 Brot mit Weizenmehl", "Glutenfreies Brot")]
    [InlineData("panierte schnitzel mit paniermehl", "2 panierte Schnitzel mit Paniermehl aus Dinkel", "Glutenfreies Paniermehl")]
    [InlineData("panierte schnitzel mit paniermehl", "2 panierte Schnitzel mit Paniermehl (Dinkel)", "Glutenfreies Paniermehl")]
    public void WordsOfTheOneFood_KeepTheSwap(string name, string line, string expected) =>
        Assert.Equal(expected, Swap(name, line, FoodTraits.Gluten)?.ToDisplay);

    /// <summary>Beer brings no fructans, so the bread swap still settles them.</summary>
    [Fact]
    public void OtherFoodWithoutFructans_LeavesTheFructansSettled() =>
        Assert.Equal("Glutenfreie Brötchen", Swap("brötchen und bier", "2 Brötchen und Bier", FoodTraits.Fructans)?.ToDisplay);

    private static Substitution? Swap(string name, string line, FoodTraits avoid)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = avoid };
        var assessment = new RecipeScorer(Kb, Kb).Score([new(line, name, null, StructuralRole.Supporting)], settings);
        return VerdictRule.ChooseSubstitution(assessment.Flags.Single(), [settings]);
    }
}
