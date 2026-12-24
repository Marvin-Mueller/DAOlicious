using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Every form of oats offers its gluten-free version, whatever the spelling; what is made of oats does not.</summary>
public class OatSwapTests
{
    private const string Flakes = "Glutenfreie Haferflocken";
    private const string Bran = "Glutenfreie Haferkleie";
    private const string Porridge = "Glutenfreies Porridge";

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly TraitMatcher Traits = TraitMatcher.LoadEmbedded();

    private static IEnumerable<Substitution> GlutenSwaps(string name, string? line = null) =>
        Kb.FindAll(name, line ?? $"100 g {name}", CookingContext.Any)
            .Where(s => !s.LabelCheck && s.Fixes is { } fixes && fixes.Traits.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("hafer", Flakes)]
    [InlineData("hafer-flocken", Flakes)]
    [InlineData("haferflocken", Flakes)]
    [InlineData("zarte haferflocken", Flakes)]
    [InlineData("vollkorn-haferflocken", Flakes)]
    [InlineData("hafervollkornflocken", Flakes)]
    [InlineData("haferflöckli", Flakes)]
    [InlineData("haferkörner", Flakes)]
    [InlineData("haferkerne", Flakes)]
    [InlineData("hafergrütze", Flakes)]
    [InlineData("haferschrot", Flakes)]
    [InlineData("haferkleie", Bran)]
    [InlineData("hafer-kleie", Bran)]
    [InlineData("haferkleieflocken", Bran)]
    [InlineData("haferbrei", Porridge)]
    [InlineData("hafer-brei", Porridge)]
    [InlineData("porridge", Porridge)]
    [InlineData("haferporridge", Porridge)]
    [InlineData("hafer-porridge", Porridge)]
    public void Oats_OfferTheirGlutenFreeVersion(string name, string expected)
    {
        var swap = Assert.Single(GlutenSwaps(name));

        Assert.Equal(expected, swap.ToDisplay);
        // Gluten-free oats are still oats, and rich in nickel.
        Assert.False(swap.Fixes!.Traits.HasFlag(FoodTraits.Nickel));
    }

    [Theory]
    [InlineData("haferdrink")]
    [InlineData("haferkekse")]
    [InlineData("haferflockenkekse")]
    [InlineData("haferbratlinge")]
    [InlineData("haferriegel")]
    public void WhatIsMadeOfOats_GetsNoOatsAsSwap(string name) =>
        Assert.DoesNotContain(GlutenSwaps(name), s => s.ToDisplay is Flakes or Bran or Porridge);

    /// <summary>Gluten-free oats settle only their own part, also next to a drink or biscuits made of oats.</summary>
    [Theory]
    [InlineData("haferflocken und mehl", "50 g Haferflocken und Mehl")]
    [InlineData("haferflocken und haferkleie", "50 g Haferflocken und Haferkleie")]
    [InlineData("haferflocken mit haferdrink", "50 g Haferflocken mit Haferdrink")]
    [InlineData("hafer mit haferdrink", "50 g Hafer mit Haferdrink")]
    [InlineData("haferflocken und haferkekse", "50 g Haferflocken und Haferkekse")]
    [InlineData("porridge mit haferdrink", "50 g Porridge mit Haferdrink")]
    [InlineData("porridge mit dinkelflocken", "50 g Porridge mit Dinkelflocken")]
    public void OatsNextToAnotherGrain_DoNotSettleItsGluten(string name, string line) =>
        Assert.DoesNotContain(GlutenSwaps(name, line), s => s.ToDisplay is Flakes or Bran or Porridge);

    [Theory]
    [InlineData("Porridge")]
    [InlineData("Beeren-Porridge")]
    [InlineData("Porridge-Mischung")]
    public void Porridge_IsOats(string name)
    {
        var match = Traits.Match(name, $"200 g {name}");

        Assert.Equal(FoodTraits.Gluten | FoodTraits.Nickel, match.Contains);
        Assert.Equal(FoodTraits.Milk, match.MayContain);
    }

    [Theory]
    [InlineData("blaubeeren", "100 g Blaubeeren für das Porridge")]
    [InlineData("apfel", "1 Apfel fürs Porridge")]
    [InlineData("milch", "200 ml Milch für den Haferbrei")]
    public void WhatIsMeantForThePorridge_HoldsNoOats(string name, string line) =>
        Assert.False(Traits.Match(name, line).Contains.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("glutenfreies Porridge")]
    [InlineData("Hirse-Porridge")]
    [InlineData("Reis-Porridge")]
    [InlineData("Quinoa Porridge")]
    [InlineData("Buchweizen-Porridge")]
    [InlineData("Porridge-Gewürz")]
    public void PorridgeWithoutGluten_StaysWithoutIt(string name)
    {
        var match = Traits.Match(name, $"200 g {name}");

        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Gluten));
    }
}
