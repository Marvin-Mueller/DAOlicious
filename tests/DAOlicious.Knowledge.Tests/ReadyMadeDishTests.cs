using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Ready-made gratins, salads, pasta dishes and sauces (gratin-salad-names, sources.md RMD). The names themselves are in the golden set.</summary>
public class ReadyMadeDishTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("Kartoffelgratin", FoodTraits.Milk)]
    [InlineData("Nudelauflauf", FoodTraits.Milk)]
    [InlineData("Lasagne", FoodTraits.Milk)]
    [InlineData("Kartoffelsalat", FoodTraits.Egg)]
    [InlineData("Kartoffelsalat", FoodTraits.Mustard)]
    [InlineData("Kartoffelsalat", FoodTraits.Celery)]
    [InlineData("Cocktailsauce", FoodTraits.Egg)]
    [InlineData("Knoblauchsauce", FoodTraits.Egg)]
    [InlineData("Knoblauchsauce", FoodTraits.Milk)]
    public void ADishOnALine_IsNotTolerableAsItIs(string dish, FoodTraits avoid)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = avoid };
        var line = new RecipeIngredient("200 g " + dish, dish, null, StructuralRole.Supporting, CookingContext.Any);

        Assert.NotEqual(Verdict.Green, new RecipeScorer(Kb, Kb).Score([line], settings).Verdict);
    }

    [Theory]
    [InlineData("Lasagneblätter")]
    [InlineData("Lasagne-Blätter")]
    [InlineData("Lasagne Platten")]
    [InlineData("Lasagnenudeln")]
    [InlineData("Vollkorn-Lasagneblätter")]
    [InlineData("Blätter Lasagne")]
    public void TheSheets_AreOnlyPasta(string name)
    {
        var match = Matcher.Match(name, "12 " + name);

        Assert.True(match.Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat));
        Assert.Equal(FoodTraits.Egg, match.MayContain);
    }

    [Theory]
    [InlineData("kartoffeln", "1 kg Kartoffeln für den Kartoffelsalat")]
    [InlineData("kartoffeln", "1 kg Kartoffeln für Kartoffelgratin")]
    [InlineData("ketchup", "2 EL Ketchup für die Cocktailsauce")]
    [InlineData("knoblauch", "2 Zehen Knoblauch für die Knoblauchsauce")]
    [InlineData("käse", "200 g Käse für die Lasagne")]
    public void ADishNamedAsThePurpose_AddsNothing(string canonical, string line)
    {
        var food = Matcher.Match(canonical, string.Empty);
        var match = Matcher.Match(canonical, line);

        Assert.Equal((food.Contains, food.MayContain), (match.Contains, match.MayContain));
    }

    [Theory]
    [InlineData("Süsskartoffelgratin")]
    [InlineData("Süsskartoffelauflauf")]
    [InlineData("Süsskartoffelsalat")]
    public void SweetPotato_IsNoNightshade(string name) =>
        Assert.False((Matcher.Match(name, name) is var m ? m.Contains | m.MayContain : default).HasFlag(FoodTraits.Nightshades));
}
