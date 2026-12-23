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

    [Theory]
    [InlineData("brot mit nudeln", "1 Brot mit Nudeln", "Glutenfreies Brot")]
    [InlineData("nudeln mit paniermehl", "200 g Nudeln mit Paniermehl", "Glutenfreie Nudeln")]
    [InlineData("nudeln gefüllt mit paniermehl", "200 g Nudeln, gefüllt mit Paniermehl", "Glutenfreie Nudeln")]
    public void GlutenInBothFoods_SwapsTheFoodInFront(string canonical, string raw, string expected) =>
        Assert.Equal(expected, ChosenFor(canonical, raw, Avoiding(FoodTraits.Gluten)));

    [Fact]
    public void OnlyTheFoodBehindHasTheProblem_ItsSwapIsStillChosen() =>
        Assert.Equal("Pflanzenbutter (Block)", ChosenFor("nudeln mit butter", "200 g Nudeln mit Butter", Avoiding(FoodTraits.Milk)));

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
