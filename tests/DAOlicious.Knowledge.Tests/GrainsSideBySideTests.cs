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
    [InlineData("brot mit dinkel")]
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
    public void OneFoodWithGluten_KeepsItsSwap(string name, string expected) =>
        Assert.Equal(expected, Swap(name, "200 g " + name, FoodTraits.Gluten)?.ToDisplay);

    /// <summary>A choice or an example names no further food.</summary>
    [Theory]
    [InlineData("nudeln mit ei oder spaghetti", "200 g Nudeln mit Ei oder Spaghetti", "Glutenfreie Nudeln")]
    [InlineData("brot mit kernen oder brötchen", "1 Brot mit Kernen (oder Brötchen)", "Glutenfreies Brot")]
    [InlineData("mehl mit type 405", "200 g Mehl mit Type 405, z.B. Dinkelmehl", "Glutenfreie Mehlmischung")]
    [InlineData("nudeln mit ei", "200 g Nudeln mit Ei (z. B. Spaghetti)", "Glutenfreie Spaghetti")]
    [InlineData("mehl", "200 g Mehl (mit Hefe oder Spätzle)", "Glutenfreie Mehlmischung")]
    [InlineData("schnitzel", "2 Schnitzel, mit Mehl und Paniermehl paniert", "Glutenfrei Paniertes")]
    public void WordThatIsNoSecondFood_KeepsTheSwap(string name, string line, string expected) =>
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
