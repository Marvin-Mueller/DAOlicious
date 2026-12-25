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
    [InlineData("haferflocken-kekse")]
    [InlineData("haferflocken kekse")]
    [InlineData("haferkleie-kekse")]
    [InlineData("haferflocken-brot")]
    [InlineData("haferflocken-brötchen")]
    [InlineData("haferkleie-brot")]
    [InlineData("haferkleie-brötchen")]
    [InlineData("haferkleie-knäckebrot")]
    [InlineData("haferkleie-zwieback")]
    [InlineData("haferkern-brot")]
    [InlineData("haferkorn-brot")]
    [InlineData("haferkorn-brötchen")]
    [InlineData("haferflocken-mehl")]
    [InlineData("haferflocken-pfannkuchen")]
    [InlineData("haferkleie-pfannkuchen")]
    [InlineData("haferflocken-waffeln")]
    [InlineData("haferkleie-pizzateig")]
    [InlineData("haferflocken-cookies")]
    [InlineData("hafer-kekse")]
    [InlineData("hafer-brot")]
    [InlineData("hafer-waffeln")]
    [InlineData("hafer-pfannkuchen")]
    [InlineData("haferflocken-drink")]
    [InlineData("hafer drink")]
    [InlineData("haferflocken-riegel")]
    [InlineData("haferflocken-bratlinge")]
    [InlineData("porridge-riegel")]
    [InlineData("bratlinge mit haferflocken")]
    [InlineData("drink aus hafer")]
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
    [InlineData("brot", "1 Brot (Haferflocken)")]
    [InlineData("haferflocken-dinkelflocken-mischung", "100 g Haferflocken-Dinkelflocken-Mischung")]
    [InlineData("haferflocken-weizen-mischung", "100 g Haferflocken-Weizen-Mischung")]
    [InlineData("haferkleie-weizenkleie-mischung", "100 g Haferkleie-Weizenkleie-Mischung")]
    [InlineData("haferflocken", "100 g Haferflocken, in Hafermilch gekocht")]
    [InlineData("haferflocken", "100 g Haferflocken, in Bier eingeweicht")]
    [InlineData("hafermehl", "100 g Hafermehl (gemahlene Haferflocken)")]
    public void OatsNextToAnotherGrain_DoNotSettleItsGluten(string name, string line) =>
        Assert.DoesNotContain(GlutenSwaps(name, line), s => s.ToDisplay is Flakes or Bran or Porridge);

    /// <summary>What says something of the oats, is only a choice or holds no gluten does not take the swap away.</summary>
    [Theory]
    [InlineData("haferflocken kernige", "100 g Haferflocken Kernige")]
    [InlineData("haferflocken typ großblatt", "100 g Haferflocken Typ Großblatt")]
    [InlineData("haferflocken extra zart", "100 g Haferflocken extra zart")]
    [InlineData("haferflocken", "100 g Haferflocken zum Bestreuen des Brotes")]
    [InlineData("haferflocken", "100 g Haferflocken (alternativ Dinkelflocken)")]
    [InlineData("haferflocken", "100 g Haferflocken, geröstet in Butter")]
    [InlineData("joghurt mit haferflocken", "200 g Joghurt mit Haferflocken")]
    public void OatsWithoutAnotherGluten_KeepTheirSwap(string name, string line) =>
        Assert.Contains(GlutenSwaps(name, line), s => s.ToDisplay == Flakes);

    [Theory]
    [InlineData("porridge-brot", "Glutenfreies Brot")]
    [InlineData("porridge-kekse", "Glutenfreie Kekse")]
    public void BakeNamedAfterPorridge_KeepsItsOwnSwap(string name, string expected) =>
        Assert.Contains(GlutenSwaps(name), s => s.ToDisplay == expected);

    [Theory]
    [InlineData("porridge mit milch")]
    [InlineData("haferbrei mit milch")]
    public void MilkOfThePorridge_CanBeReplaced(string name) =>
        Assert.Contains(Kb.FindAll(name, $"200 g {name}", CookingContext.Any),
            s => s.ToDisplay == "Sojadrink" && s.Fixes!.Traits.HasFlag(FoodTraits.Milk));

    /// <summary>A mix often holds milk powder, so another milk poured on it settles nothing.</summary>
    [Fact]
    public void MilkOnAPorridgeMix_LeavesWhatTheMixMayHold() =>
        Assert.DoesNotContain(Kb.FindAll("porridge-mischung mit milch", "200 g Porridge-Mischung mit Milch", CookingContext.Any),
            s => !s.LabelCheck && s.Fixes!.Traits.HasFlag(FoodTraits.Milk));

    /// <summary>Two forms of one grain take one swap.</summary>
    [Theory]
    [InlineData("roggen und roggenflocken")]
    [InlineData("roggen und roggenschrot")]
    public void FormsOfRye_ShareTheirSwap(string name) =>
        Assert.Contains(Kb.FindAll(name, $"100 g {name}", CookingContext.Any),
            s => s.ToDisplay == "Dinkel" && s.Fixes!.Traits.HasFlag(FoodTraits.Rye));

    [Theory]
    [InlineData("Porridge", FoodTraits.Milk)]
    [InlineData("Beeren-Porridge", FoodTraits.Milk | FoodTraits.LtpFoods)]
    [InlineData("Porridge-Mischung", FoodTraits.Milk)]
    public void Porridge_IsOats(string name, FoodTraits mayContain)
    {
        var match = Traits.Match(name, $"200 g {name}");

        Assert.Equal(FoodTraits.Gluten | FoodTraits.Nickel, match.Contains);
        Assert.Equal(mayContain, match.MayContain);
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
    [InlineData("Hirseflocken-Porridge")]
    [InlineData("Teff-Porridge")]
    [InlineData("Porridge aus Reis")]
    [InlineData("Porridge aus feinen Hirseflocken")]
    [InlineData("Porridge (Hirse)")]
    [InlineData("Hirse als Porridge")]
    [InlineData("Reisflocken, zu Porridge gekocht")]
    public void PorridgeWithoutGluten_StaysWithoutIt(string name)
    {
        var match = Traits.Match(name, $"200 g {name}");

        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Gluten));
    }

    /// <summary>The gluten is that of the other grain, and nobody knows of oats rich in nickel.</summary>
    [Theory]
    [InlineData("Dinkel-Porridge")]
    [InlineData("Gersten-Porridge")]
    [InlineData("Grieß-Porridge")]
    [InlineData("Porridge aus Dinkelflocken")]
    public void PorridgeOfAnotherGlutenGrain_HoldsNoOats(string name)
    {
        var match = Traits.Match(name, $"200 g {name}");

        Assert.True(match.Contains.HasFlag(FoodTraits.Gluten));
        Assert.False(match.Contains.HasFlag(FoodTraits.Nickel));
    }

    /// <summary>A second grain takes the oats away only when the porridge is made of it.</summary>
    [Theory]
    [InlineData("Porridge mit Reis")]
    [InlineData("Reis, Porridge")]
    [InlineData("Porridge mit Reisdrink")]
    [InlineData("Porridge (Hirse, Hafer)")]
    [InlineData("Hirse-Porridge oder Porridge")]
    public void PorridgeNextToAnotherGrain_StaysOats(string name) =>
        Assert.True(Traits.Match(name, $"200 g {name}").Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Nickel));
}
