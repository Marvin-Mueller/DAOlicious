using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Beaten egg white gets aquafaba, which whips to the same foam: in meringue and mousse the
/// white defines the dish, yet the dish turns Yellow for an egg allergy instead of Red (a role
/// exception, unlike the whole-egg swaps). Only baked or raw: an egg-white omelette keeps no swap.
/// </summary>
public class EggWhiteSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly IntoleranceSettings EggAllergy = new IntoleranceSettings(false, false, true) with { Avoid = FoodTraits.Egg };

    [Theory]
    [InlineData("Eiweiss", CookingContext.Baking)]
    [InlineData("Eiweiß", CookingContext.Baking)]
    [InlineData("Eiklar", CookingContext.RawTopping)]
    [InlineData("Eischnee", CookingContext.RawTopping)]
    [InlineData("Eiweiss", CookingContext.RawTopping)]
    public void EggWhite_GetsAquafaba(string ingredient, CookingContext context)
    {
        var swap = Assert.Single(Kb.FindAll(ingredient, ingredient, context), s => !s.LabelCheck);

        Assert.Equal("Aquafaba (Kichererbsenwasser)", swap.ToDisplay);
        Assert.Equal(context, swap.Context);
        Assert.Equal(SubstitutionQuality.Noticeable, swap.Quality);
        Assert.Equal(FoodTraits.Egg, swap.Fixes!.Traits);
        Assert.False(swap.NotWhenDefining);
        Assert.StartsWith("Pro Eiweiss 2 EL", swap.Note, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CookingContext.Any)]
    [InlineData(CookingContext.Searing)]
    [InlineData(CookingContext.Sauce)]
    public void EggWhite_OutsideBakingAndRaw_GetsNoSwap(CookingContext context) =>
        Assert.DoesNotContain(Kb.FindAll("Eiweiss", "Eiweiss", context), s => !s.LabelCheck);

    [Fact]
    public void ProteinPowder_DoesNotInheritTheSwap() =>
        Assert.DoesNotContain(Kb.FindAll("Eiweisspulver", "Eiweisspulver", CookingContext.Baking),
            s => s.Fixes?.Traits.HasFlag(FoodTraits.Egg) == true && !s.LabelCheck);

    [Theory]
    [InlineData(CookingContext.Baking)]
    [InlineData(CookingContext.RawTopping)]
    public void MeringueOrMousse_WithDefiningWhite_IsYellow(CookingContext context)
    {
        var whites = new RecipeIngredient("4 Eiweiss", "Eiweiss", null, StructuralRole.Defining, context);
        var assessment = new RecipeScorer(Kb, Kb).Score([whites], EggAllergy);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Aquafaba (Kichererbsenwasser)", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void Aquafaba_CarriesLegumes()
    {
        var whites = new RecipeIngredient("2 Eiweiss", "Eiweiss", null, StructuralRole.Defining, CookingContext.Baking);
        var swap = new RecipeScorer(Kb, Kb).CollectFlags([whites]).Single().SuggestedSubstitution!;

        Assert.True(swap.Remaining!.Contains.HasFlag(FoodTraits.Legumes));
        Assert.Equal(FoodTraits.None, swap.Remaining.Contains & FoodTraits.Egg);
    }

    [Fact]
    public void EggWhiteOmelette_StaysRed()
    {
        var whites = new RecipeIngredient("4 Eiweiss", "Eiweiss", null, StructuralRole.Defining, CookingContext.Searing);
        Assert.Equal(Verdict.Red, new RecipeScorer(Kb, Kb).Score([whites], EggAllergy).Verdict);
    }
}
