using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Meat, poultry and sausages as they really appear in recipes get a vegetarian substitute.
/// <see cref="SubstitutionInvariantTests"/> only checks that a substitute does not bring back
/// what it fixes; these tests check that there is one at all.
/// </summary>
public class MeatSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly IntoleranceSettings Vegetarian = new IntoleranceSettings(false, false, true) with { Diet = Diet.Vegetarian };

    [Theory]
    [InlineData("Hähnchen", "Fester Tofu")]
    [InlineData("Hähnchenbrustfilet", "Fester Tofu")]
    [InlineData("Hähnchenbrust", "Fester Tofu")]
    [InlineData("Hähnchenfilet", "Fester Tofu")]
    [InlineData("Hühnerbrust", "Fester Tofu")]
    [InlineData("Hühnchen", "Fester Tofu")]
    [InlineData("Hähnchenkeulen", "Fester Tofu")]
    [InlineData("Hähnchenschenkel", "Fester Tofu")]
    [InlineData("Putenbrust", "Fester Tofu")]
    [InlineData("Putenschnitzel", "Paniertes Tofuschnitzel")]
    [InlineData("Rindfleisch", "Fester Tofu")]
    [InlineData("Rinderfiletstreifen", "Fester Tofu")]
    [InlineData("Rinderhack", "Sojahack (Sojagranulat)")]
    [InlineData("Rindergulasch", "Sojaschnetzel")]
    [InlineData("Würstchen", "Vegetarische Würstchen")]
    [InlineData("Wiener Würstchen", "Vegetarische Würstchen")]
    [InlineData("Bratwurst", "Vegetarische Würstchen")]
    [InlineData("Leberwurst", "Vegetarischer Brotaufstrich")]
    [InlineData("Teewurst", "Vegetarischer Brotaufstrich")]
    public void RealisticMeat_GetsVegetarianSubstitute(string ingredient, string expected)
    {
        var first = Enum.GetValues<CookingContext>()
            .SelectMany(c => Kb.FindAll(ingredient, ingredient, c))
            .FirstOrDefault(s => !s.LabelCheck && s.Fixes?.Traits.HasFlag(FoodTraits.Meat) == true);

        Assert.NotNull(first);
        Assert.Equal(expected, first.ToDisplay);
    }

    [Theory]
    [InlineData("Rinderhack")]
    [InlineData("Hackfleisch")]
    [InlineData("Gehacktes")]
    public void Mince_OffersPoultryMince_ForMammalMeat(string ingredient)
    {
        var poultry = Kb.FindAll(ingredient, ingredient, CookingContext.Any)
            .FirstOrDefault(s => s.ToDisplay == "Geflügelhack (Pute oder Poulet)");

        Assert.NotNull(poultry);
        Assert.False(poultry.Fixes!.Traits.HasFlag(FoodTraits.Meat));
        Assert.True(poultry.Fixes.Traits.HasFlag(FoodTraits.MammalMeat));
    }

    [Theory]
    [InlineData("Hähnchenbrustfilet")]
    [InlineData("Hähnchenfilet")]
    [InlineData("Putenbrust")]
    [InlineData("Schweinefilet")]
    [InlineData("Würstchen")]
    public void MeatCuts_StillContainMeat(string ingredient) =>
        Assert.True(Kb.LookupProfile(ingredient, ingredient)!.Contains.HasFlag(FoodTraits.Meat));

    [Fact]
    public void FishFillet_GetsNoMeatSubstitute() =>
        Assert.DoesNotContain(Kb.FindAll("Lachsfilet", "Lachsfilet", CookingContext.Any), s => s.ToDisplay == "Fester Tofu");

    [Fact]
    public void ChickenCurry_IsYellowForVegetarian()
    {
        var verdict = Score(new RecipeIngredient("500 g Hähnchenbrustfilet", "Hähnchenbrustfilet", null, StructuralRole.Defining, CookingContext.Sauce));
        Assert.Equal(Verdict.Yellow, verdict);
    }

    [Fact]
    public void Salmon_IsRedForVegetarian()
    {
        var verdict = Score(new RecipeIngredient("2 Lachsfilets", "Lachsfilet", null, StructuralRole.Defining));
        Assert.Equal(Verdict.Red, verdict);
    }

    private static Verdict Score(RecipeIngredient ingredient) =>
        new RecipeScorer(Kb, Kb).Score([ingredient], Vegetarian).Verdict;
}
