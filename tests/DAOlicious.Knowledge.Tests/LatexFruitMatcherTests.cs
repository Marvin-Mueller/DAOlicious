using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Latex-fruit syndrome at ingest: banana, avocado, kiwi and chestnut carry the trait in every
/// form, foods that only borrow their name do not, and mixed fruit "depends on the product".
/// </summary>
public class LatexFruitMatcherTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("2 reife Bananen")]
    [InlineData("50 g Bananenchips")]
    [InlineData("2 Kochbananen")]
    [InlineData("1 Avocado")]
    [InlineData("1 Avokado")]
    [InlineData("200 g Guacamole")]
    [InlineData("100 g Guacamol")]
    [InlineData("2 Kiwis")]
    [InlineData("100 g Kiwibeeren")]
    [InlineData("200 g Kastanien, vorgekocht")]
    [InlineData("200 g Kastanienmehl")]
    [InlineData("200 g Maronen")]
    [InlineData("200 g gekochte Maroni")]
    [InlineData("1 Pack Marronipüree")]
    [InlineData("1 Portion Vermicelles")]
    [InlineData("2 bananas")]
    [InlineData("200 g chestnuts")]
    public void LatexFruits_CarryTheTrait(string line) =>
        Assert.True(Matcher.Match(line, line).Contains.HasFlag(FoodTraits.LatexFruits));

    [Theory]
    [InlineData("2 Bananenschalotten")]
    [InlineData("1 Bananenpeperoni")]
    [InlineData("200 g Wasserkastanien")]
    [InlineData("200 g water chestnuts")]
    [InlineData("200 g Kastanienchampignons")]
    [InlineData("2 EL Kastanienhonig")]
    [InlineData("200 g Maronen-Röhrlinge")]
    [InlineData("100 g Vermicelles de riz")]
    [InlineData("100 ml Amarone")]
    [InlineData("200 g Camarones")]
    [InlineData("1 Kiwano")]
    [InlineData("1 Apfel")]
    public void OtherFoods_DoNot(string line)
    {
        var match = Matcher.Match(line, line);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.LatexFruits));
    }

    [Theory]
    [InlineData("Müesli")]
    [InlineData("Trockenfrüchte")]
    [InlineData("Fruchtsaft")]
    [InlineData("Smoothie")]
    [InlineData("Obstsalat")]
    [InlineData("Sushi")]
    [InlineData("Avocadoöl")]
    public void MixedFruit_DependsOnTheProduct(string line)
    {
        var match = Matcher.Match(line, line);
        Assert.False(match.Contains.HasFlag(FoodTraits.LatexFruits));
        Assert.True(match.MayContain.HasFlag(FoodTraits.LatexFruits));
    }

    [Theory]
    [InlineData("Avocado")]
    [InlineData("Banane")]
    [InlineData("Kiwi")]
    [InlineData("Kastanie")]
    public void Cooking_LiftsNoLatexCrossReaction(string line) =>
        Assert.False(Matcher.Match(line, line).HeatLabile.HasFlag(FoodTraits.LatexFruits));

    [Theory]
    [InlineData("Bananenmehl")]
    [InlineData("Mehlbananen")]
    [InlineData("Kastanien-Mehl")]
    public void BananaAndChestnutFlour_IsNoCereal(string line) =>
        Assert.False(Matcher.Match(line, line).Contains.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("Bananenshake")]
    [InlineData("Maronensuppe")]
    [InlineData("Obstsalat")]
    [InlineData("Smoothie")]
    public void ADishNamedAfterTheFruit_StaysUnchecked(string line) =>
        Assert.NotEqual(KnowledgeGap.None, Kb.GapOf(line, line));

    [Theory]
    [InlineData("banane", "Heidelbeeren")]
    [InlineData("kiwi", "Rote Johannisbeeren")]
    public void Swaps_FixTheTrait(string fruit, string swap)
    {
        var found = Assert.Single(Kb.FindAll(fruit, fruit, CookingContext.Any), s => s.ToDisplay == swap);
        Assert.True(found.Fixes!.Traits.HasFlag(FoodTraits.LatexFruits));
    }

    [Fact]
    public void CookingBanana_GetsNoBerries() => Assert.Empty(Kb.FindAll("kochbanane", "2 Kochbananen", CookingContext.Any));
}
