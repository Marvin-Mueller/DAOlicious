using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "X mit Y": when a swap for X and one for Y would both solve the problem, the one for X comes first,
/// because X is what is bought. Which foods the line needs a swap for does not change.
/// </summary>
public class HeadFirstSwapTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static string? ChosenFor(string canonical, string raw, IntoleranceSettings settings)
    {
        var line = new RecipeIngredient(raw, canonical, null, StructuralRole.Supporting, CookingContext.Any);
        var flag = new RecipeScorer(Kb, Kb).Score([line], settings).Flags.Single();
        return VerdictRule.ChooseSubstitution(flag, [settings])?.ToDisplay;
    }

    private static IntoleranceSettings Avoiding(FoodTraits traits) =>
        new IntoleranceSettings(false, false, true) with { Avoid = traits };

    [Theory]
    [InlineData("quark mit butter", "200 g Quark mit Butter", "Pflanzliche Quark-Alternative")]
    [InlineData("butter mit quark", "200 g Butter mit Quark", "Pflanzenbutter (Block)")]
    [InlineData("quark", "200 g Quark (mit Butter)", "Pflanzliche Quark-Alternative")]
    public void MilkInBothFoods_SwapsTheFoodInFront(string canonical, string raw, string expected) =>
        Assert.Equal(expected, ChosenFor(canonical, raw, Avoiding(FoodTraits.Milk)));

    /// <summary>Only where the swap in front settles the whole line; for two foods with gluten see GrainsSideBySideTests.</summary>
    [Theory]
    [InlineData("brot mit weizenmehl", "1 Brot mit Weizenmehl", "Glutenfreies Brot")]
    [InlineData("nudeln mit hartweizengriess", "200 g Nudeln mit Hartweizengriess", "Glutenfreie Nudeln")]
    [InlineData("panierte schnitzel mit paniermehl", "2 panierte Schnitzel mit Paniermehl", "Glutenfrei Paniertes")]
    public void GlutenInBothFoods_SwapsTheFoodInFront(string canonical, string raw, string expected) =>
        Assert.Equal(expected, ChosenFor(canonical, raw, Avoiding(FoodTraits.Gluten)));

    [Fact]
    public void OnlyTheFoodBehindHasTheProblem_ItsSwapIsStillChosen() =>
        Assert.Equal("Pflanzenbutter (Block)", ChosenFor("nudeln mit butter", "200 g Nudeln mit Butter", Avoiding(FoodTraits.Milk)));

    /// <summary>Butter is no problem with the default lactose settings, so its swap would leave the lactose in the dish.</summary>
    [Theory]
    [InlineData("butter mit joghurt", "200 g Butter mit Joghurt", "Laktosefreier Joghurt")]
    [InlineData("butter mit schmand", "200 g Butter mit Schmand", "Laktosefreier Schmand")]
    [InlineData("butter mit frischkäse", "200 g Butter mit Frischkäse", "Laktosefreier Frischkäse")]
    [InlineData("butter mit mozzarella", "200 g Butter mit Mozzarella", "Laktosefreier Mozzarella")]
    public void MoreLactoseBehind_ItsSwapIsStillChosen(string canonical, string raw, string expected) =>
        Assert.Equal(expected, ChosenFor(canonical, raw, new IntoleranceSettings(false, true, true)));

    /// <summary>Only one of the swaps for the bacon fixes histamine too, which must not change their order.</summary>
    [Theory]
    [InlineData("nudeln mit speck", "200 g Nudeln mit Speck")]
    [InlineData("kartoffeln mit speck", "200 g Kartoffeln mit Speck")]
    public void HeadWithoutTheProblem_KeepsTheOrderOfTheSwapsBehind(string canonical, string raw) =>
        Assert.Equal("Hähnchenbrust", ChosenFor(canonical, raw, Avoiding(FoodTraits.Pork)));

    /// <summary>Only the cheese may hold animal rennet, so its swap still beats "check the label".</summary>
    [Theory]
    [InlineData("sahne mit käse", "200 g Sahne mit Käse")]
    [InlineData("salami mit käse", "100 g Salami mit Käse")]
    public void OnlyTheFoodBehindIsOpen_ItsSwapComesBeforeTheLabelCheck(string canonical, string raw) =>
        Assert.Equal("Vegetarischer Käse (mikrobielles Lab)", ChosenFor(canonical, raw, Avoiding(FoodTraits.AnimalRennet)));

    /// <summary>"und" joins equals, so there the better swap leads wherever its food stands.</summary>
    [Fact]
    public void JoinedByUnd_KeepsTheOrderByQuality()
    {
        var swaps = Kb.FindAll("quark und butter", "200 g Quark und Butter", CookingContext.Any);

        Assert.Equal(swaps.OrderBy(s => (int)s.Quality), swaps);
    }

    [Fact]
    public void SwapsOfTheFoodInFront_LeadEvenWithLowerQuality()
    {
        var swaps = Kb.FindAll("quark mit butter", "200 g Quark mit Butter", CookingContext.Any).Select(s => s.ToDisplay).ToList();

        Assert.True(swaps.IndexOf("Pflanzliche Quark-Alternative") < swaps.IndexOf("Laktosefreie Butter"));
    }
}
