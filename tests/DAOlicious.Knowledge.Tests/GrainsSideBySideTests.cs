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
    [InlineData("nudeln", "200 g Nudeln (mit Butter oder Öl und Paniermehl)")]
    [InlineData("nudeln", "200 g Nudeln (mit Paniermehl im Topf gekocht)")]
    [InlineData("nudeln", "200 g Nudeln, am besten frisch, mit Paniermehl")]
    [InlineData("nudeln", "250 g Nudeln (mit Ei), für 4 Personen, mit Paniermehl")]
    [InlineData("couscous mit dinkel", "200 g Couscous mit Dinkel")]
    [InlineData("brot", "1 Brot, gefüllt mit Grünkern")]
    [InlineData("nudeln", "200 g Nudeln (mit Ei), gefüllt mit Grieß")]
    [InlineData("nudeln und brotwürfel", "200 g Nudeln und Brotwürfel")]
    [InlineData("nudeln plus paniermehl", "200 g Nudeln plus Paniermehl")]
    [InlineData("nudeln sowie paniermehl", "200 g Nudeln sowie Paniermehl")]
    [InlineData("nudeln", "200 g Nudeln + Paniermehl")]
    [InlineData("nudeln", "200 g Nudeln (dazu Paniermehl)")]
    [InlineData("brot mit käse und grünkern", "1 Brot mit Käse und Grünkern")]
    [InlineData("brot mit käse und paniermehl", "1 Brot mit Käse und Paniermehl")]
    [InlineData("sojasauce mit honig und weizenmehl", "2 EL Sojasauce mit Honig und Weizenmehl")]
    [InlineData("nudeln mit gemüse und dinkel", "200 g Nudeln mit Gemüse und Dinkel")]
    [InlineData("nudeln mit geröstetem brot", "200 g Nudeln mit geröstetem Brot")]
    [InlineData("mehl und pizzateig", "200 g Mehl und Pizzateig")]
    [InlineData("nudeln", "200 g Nudeln, mit Paniermehl zubereiten")]
    [InlineData("brot und brötchen", "1 Brot, Brötchen")]
    [InlineData("mehl mit dinkelsauerteig", "200 g Mehl mit Dinkelsauerteig")]
    [InlineData("panierte schnitzel mit paniermehl und salat aus grünkern", "2 panierte Schnitzel mit Paniermehl und Salat aus Grünkern")]
    [InlineData("panierte schnitzel mit paniermehl", "2 panierte Schnitzel mit Paniermehl (dazu Grünkern)")]
    [InlineData("panierte schnitzel mit paniermehl", "2 panierte Schnitzel mit Paniermehl (plus Grünkern)")]
    [InlineData("paniermehl und etwas nudelwasser", "50 g Paniermehl und etwas Nudelwasser")]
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
    [InlineData("panierte schnitzel mit paniermehl", "Glutenfrei Paniertes")]
    [InlineData("schnitzel paniert mit mehl und paniermehl", "Glutenfrei Paniertes")]
    [InlineData("panierte schnitzel mit paniermehl aus dinkel", "Glutenfrei Paniertes")]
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
    [InlineData("nudeln und wahlweise paniermehl", "200 g Nudeln, mit Ei, wahlweise Paniermehl", "Glutenfreie Nudeln")]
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
    [InlineData("brot mit sonnenblumenkernen und roggenmehl", "1 Brot mit Sonnenblumenkernen und Roggenmehl", "Glutenfreies Brot")]
    [InlineData("brot mit nüssen und dinkelmehl", "1 Brot mit Nüssen und Dinkelmehl", "Glutenfreies Brot")]
    [InlineData("brot mit buttermilch und roggenmehl", "1 Brot mit Buttermilch und Roggenmehl", "Glutenfreies Brot")]
    [InlineData("vollkornbrot mit leinsamen und roggenschrot", "200 g Vollkornbrot mit Leinsamen und Roggenschrot", "Glutenfreies Brot")]
    [InlineData("brötchen mit sesam und roggen", "2 Brötchen mit Sesam und Roggen", "Glutenfreie Brötchen")]
    [InlineData("brot", "1 Brot (mit Natursauerteig und Roggenmehl)", "Glutenfreies Brot")]
    [InlineData("sojasauce", "2 EL Sojasauce (mit Sojabohnen und Weizen)", "Tamari ohne Weizen")]
    [InlineData("nudeln mit spinat und hartweizengrieß", "200 g Nudeln mit Spinat und Hartweizengrieß", "Glutenfreie Nudeln")]
    [InlineData("mehl", "500 g Mehl, mit Wasser verrühren, Nudelteig herstellen", "Glutenfreie Mehlmischung")]
    [InlineData("mehl und pizzateig", "500 g Mehl, mit Hefe, Pizzateig", "Glutenfreie Mehlmischung")]
    [InlineData("brötchen", "2 Brötchen, mit Milch eingeweicht, Semmelknödel formen", "Glutenfreie Brötchen")]
    [InlineData("nudeln", "200 g Nudeln (mit Ei), am besten Spaghetti", "Glutenfreie Nudeln")]
    [InlineData("nudeln", "200 g Nudeln (mit Ei), ersatzweise Spätzle", "Glutenfreie Nudeln")]
    [InlineData("nudeln", "500 g Nudeln (mit Ei), laut Nudelpackung gekocht", "Glutenfreie Nudeln")]
    [InlineData("brot", "4 Scheiben Brot, mit Öl beträufelt und im Toaster geröstet", "Glutenfreies Brot")]
    [InlineData("mehl", "500 g Mehl, mit Hefe im Brotbackautomaten verknetet", "Glutenfreie Mehlmischung")]
    [InlineData("brötchen", "2 Brötchen, mit Butter bestrichen, in Brotwürfel geschnitten", "Glutenfreie Brötchen")]
    [InlineData("couscous", "200 g Couscous (mit Hartweizen)", "Hirse")]
    [InlineData("couscous mit hartweizengrieß", "200 g Couscous mit Hartweizengrieß", "Hirse")]
    [InlineData("bulgur", "200 g Bulgur (mit Weizen)", "Quinoa")]
    [InlineData("panierte schnitzel mit paniermehl", "2 panierte Schnitzel mit Paniermehl aus Dinkel", "Glutenfrei Paniertes")]
    [InlineData("panierte schnitzel mit paniermehl", "2 panierte Schnitzel mit Paniermehl (Dinkel)", "Glutenfrei Paniertes")]
    public void WordsOfTheOneFood_KeepTheSwap(string name, string line, string expected) =>
        Assert.Equal(expected, Swap(name, line, FoodTraits.Gluten)?.ToDisplay);

    /// <summary>A later word that only takes up the food again brings no gluten of its own.</summary>
    [Theory]
    [InlineData("nudeln und etwas nudelwasser", "500 g Nudeln und etwas Nudelwasser", "Glutenfreie Nudeln")]
    [InlineData("nudeln", "250 g Nudeln (mit Ei), für Nudelauflauf", "Glutenfreie Nudeln")]
    [InlineData("nudeln und nudelsauce", "300 g Nudeln und Nudelsauce", "Glutenfreie Nudeln")]
    [InlineData("spaghetti und etwas nudelwasser", "300 g Spaghetti und etwas Nudelwasser", "Glutenfreie Spaghetti")]
    [InlineData("spaghetti und nudelsauce", "300 g Spaghetti und Nudelsauce", "Glutenfreie Spaghetti")]
    [InlineData("brot", "4 Scheiben Brot (mit Rinde), Brotscheiben halbiert", "Glutenfreies Brot")]
    [InlineData("mehl", "200 g Mehl (mit Hefe), Mehlmenge anpassen", "Glutenfreie Mehlmischung")]
    public void WordOfTheFoodAgain_KeepsTheSwap(string name, string line, string expected) =>
        Assert.Equal(expected, Swap(name, line, FoodTraits.Gluten)?.ToDisplay);

    /// <summary>A general word and its kind are one food; the parser joins them with "und".</summary>
    [Theory]
    [InlineData("nudeln und spaghetti", "500 g Nudeln, Spaghetti")]
    [InlineData("nudeln und penne", "200 g Nudeln, Penne")]
    [InlineData("pasta und penne", "400 g Pasta, Penne")]
    [InlineData("nudeln", "200 g Nudeln (mit Ei; Spaghetti)")]
    [InlineData("nudeln und fusilli", "200 g Nudeln, Fusilli")]
    [InlineData("kekse und butterkekse", "200 g Kekse, Butterkekse")]
    [InlineData("brot und baguette", "1 Brot, Baguette")]
    [InlineData("brot und toast", "4 Scheiben Brot, Toast")]
    [InlineData("brötchen und baguette", "2 Brötchen, Baguette")]
    public void KindOfTheFood_KeepsTheSwap(string name, string line) =>
        Assert.NotNull(Swap(name, line, FoodTraits.Gluten));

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
