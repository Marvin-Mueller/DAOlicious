using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Gluten-free swaps for doughs (sources.md, GFT). A bought one often holds chicory fibre, so it fixes gluten but not
/// fructans; one mixed at home fixes both, and wheat with a flour mix without wheat starch.
/// </summary>
public class GlutenFreeDoughSwapTests
{
    private const string Pizza = "Pizzateig aus glutenfreier Mehlmischung";
    private const string QuarkPuff = "Quark-Blätterteig aus glutenfreier Mehlmischung";
    private const string Tart = "Kuchenteig aus glutenfreier Mehlmischung";
    private const string Shortcrust = "Mürbeteig aus glutenfreier Mehlmischung";
    private const string Yeast = "Hefeteig aus glutenfreier Mehlmischung";
    private const string Strudel = "Strudelteig aus glutenfreier Mehlmischung";
    private const string WithoutStarch = " ohne Weizenstärke";
    private const FoodTraits GrainOnly = FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Fructans;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("Pizzateig", "Glutenfreier Pizzateig", Pizza)]
    [InlineData("Dinkel-Pizzateig", "Glutenfreier Pizzateig", Pizza)]
    [InlineData("Pizzaboden", "Glutenfreier Pizzateig", Pizza)]
    [InlineData("Blätterteig", "Glutenfreier Blätterteig", QuarkPuff)]
    [InlineData("Butterblätterteig", "Glutenfreier Blätterteig", QuarkPuff)]
    [InlineData("Pizzateigrolle", "Glutenfreier Pizzateig", Pizza)]
    [InlineData("Blätterteigböden", "Glutenfreier Blätterteig", QuarkPuff)]
    [InlineData("Blätterteigplatten", "Glutenfreier Blätterteig", QuarkPuff)]
    [InlineData("Kuchenteig", "Glutenfreier Kuchenteig", Tart)]
    [InlineData("Butterkuchenteig", "Glutenfreier Kuchenteig", Tart)]
    public void BoughtDough_FixesGluten_AndTheHomeMadeOneFructansAndWheat(string ingredient, string bought, string homeMade)
    {
        Assert.Equal(bought, Choose(ingredient, FoodTraits.Gluten));
        Assert.Equal(homeMade, Choose(ingredient, FoodTraits.Gluten | FoodTraits.Fructans));
        Assert.Equal(homeMade + WithoutStarch, Choose(ingredient, GrainOnly));
    }

    [Theory]
    [InlineData("Mürbeteig", Shortcrust)]
    [InlineData("Buttermürbeteig", Shortcrust)]
    [InlineData("Quicheteig", Shortcrust)]
    [InlineData("Tarteboden", Shortcrust)]
    [InlineData("Mürbeteigboden", Shortcrust)]
    [InlineData("Hefeteig", Yeast)]
    [InlineData("Strudelteig", Strudel)]
    [InlineData("Strudelteigblätter", Strudel)]
    [InlineData("Filoteig", Strudel)]
    [InlineData("Yufkateig", Strudel)]
    [InlineData("Phyllo", Strudel)]
    [InlineData("Phylloteigblätter", Strudel)]
    [InlineData("Yufkateigblätter", Strudel)]
    [InlineData("Fillo Teig", Strudel)]
    [InlineData("Hefeteigrolle", Yeast)]
    public void DoughHardlySoldGlutenFree_IsMadeAtHome(string ingredient, string expected)
    {
        Assert.Equal(expected, Choose(ingredient, FoodTraits.Gluten | FoodTraits.Fructans));
        Assert.Equal(expected + WithoutStarch, Choose(ingredient, GrainOnly));
    }

    /// <summary>The joined word had no entry, so these lines named no gluten at all.</summary>
    [Theory]
    [InlineData("Blätterteigtaschen")]
    [InlineData("Blätterteigpastete")]
    [InlineData("Pizza Teig")]
    [InlineData("Filo")]
    public void WordMadeWithADough_NamesTheWheat(string ingredient)
    {
        var contains = Matcher.Match(ingredient).Contains;

        Assert.True(contains.HasFlag(GrainOnly), ingredient);
    }

    [Fact]
    public void QuarkDough_IsNoSwapForSomeoneWithoutMilk()
    {
        Assert.Null(Choose("Blätterteig", FoodTraits.Fructans | FoodTraits.Milk));
        Assert.Contains(Kb.FindAll("Blätterteig", "1 Blätterteig", CookingContext.Any), s => s.ToDisplay == QuarkPuff);
    }

    public static TheoryData<string> DoughNames =>
    [
        "Pizzateig", "Pizza-Teig", "Pizza Teig", "Pizzateige", "Pizzateigrolle", "Pizzateigboden",
        "Blätterteig", "Blätterteigplatten", "Blätterteigblätter", "Blätterteigscheiben", "Blätterteigquadrate", "Blätterteigrolle",
        "Blätterteigtaschen", "Blätterteigböden", "Butterblätterteig", "Butter-Blätterteig",
        "Kuchenteig", "Butterkuchenteig", "Mürbeteig", "Buttermürbeteig", "Mürbeteigboden", "Quicheteig", "Quiche-Teig", "Tarteboden",
        "Hefeteig", "Hefeteigrolle", "Strudelteig", "Strudelteigblätter", "Strudelblätter", "Filo", "Filoteig", "Filoteigblätter",
        "Filoblätter", "Fillo Teig", "Phyllo", "Phylloteig", "Phylloteigblätter", "Yufka", "Yufkateig", "Yufkateigblätter", "Nudelteig",
    ];

    [Theory]
    [MemberData(nameof(DoughNames))]
    public void DoughLabelledGlutenFree_LeavesWheatAndFructansToTheLabel(string dough)
    {
        string[] lines =
        [
            $"glutenfreier {dough}", $"glutenfreie {dough}", $"1 Rolle glutenfreien {dough}", $"{dough}, glutenfrei",
            $"{dough} (glutenfrei)", $"{dough}, frisch, glutenfrei", $"{dough} ausgerollt (glutenfrei)",
        ];
        Assert.All(lines, line =>
        {
            var match = Matcher.Match(line);

            Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Gluten), line);
            Assert.True(match.MayContain.HasFlag(FoodTraits.Wheat | FoodTraits.Fructans), line);
        });
    }

    /// <summary>Mixed at home there is no chicory fibre in it, the flour mix may still hold wheat starch.</summary>
    [Theory]
    [InlineData("Pizzateig aus glutenfreier Mehlmischung")]
    [InlineData("Pizza-Teig mit glutenfreiem Mehl")]
    public void DoughFromGlutenFreeFlour_LeavesOnlyTheWheatOpen(string line)
    {
        var may = Matcher.Match(line).MayContain;

        Assert.True(may.HasFlag(FoodTraits.Wheat), line);
        Assert.False(may.HasFlag(FoodTraits.Fructans), line);
    }

    [Fact]
    public void DoughWithoutTheWord_IsNotReadAsGlutenFree() =>
        Assert.False(Matcher.Match("Blätterteig").MayContain.HasFlag(FoodTraits.Buckwheat));

    private static string? Choose(string ingredient, FoodTraits avoid)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = avoid };
        var line = new RecipeIngredient("1 " + ingredient, ingredient, null, StructuralRole.Supporting, CookingContext.Any);
        return VerdictRule.ChooseSubstitution(new RecipeScorer(Kb, Kb).Score([line], settings).Flags.Single(), [settings])?.ToDisplay;
    }
}
