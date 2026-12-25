using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Fruit bread is no plain bread: dried fruit makes up most of it, and nuts, sulphites and alcohol
/// depend on the product. Its gluten-free version keeps the fruit, so it settles the gluten only.
/// </summary>
public sealed class FruitBreadTests
{
    private const FoodTraits Fruit = FoodTraits.Fructose | FoodTraits.Sorbitol;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    private static IntoleranceProfile Profile(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical);
        Assert.NotNull(profile);
        return profile;
    }

    private static string[] SwapNames(string canonical, FoodTraits avoid) =>
    [
        .. Scorer.CollectFlags([new RecipeIngredient(canonical, canonical, null, StructuralRole.Supporting, CookingContext.Any)])
            .SelectMany(f => f.Candidates)
            .Where(s => s.Fixes?.Traits.HasFlag(avoid) == true)
            .Select(s => s.ToDisplay),
    ];

    [Theory]
    [InlineData("birnbrot")]
    [InlineData("glarner birnbrot")]
    [InlineData("birnenbrot")]
    [InlineData("birnen-brot")]
    [InlineData("birnweggen")]
    [InlineData("früchtebrot")]
    [InlineData("früchtebrote")]
    [InlineData("früchte-brot")]
    [InlineData("trockenfrüchtebrot")]
    [InlineData("dörrobstbrot")]
    [InlineData("kletzenbrot")]
    [InlineData("hutzelbrot")]
    [InlineData("schnitzbrot")]
    public void FruitBread_HoldsDriedFruit_AndMayHoldNutsAndSulphites(string name)
    {
        var profile = Profile(name);

        Assert.True(profile.Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat | Fruit));
        Assert.True(profile.MayContain.HasFlag(
            FoodTraits.TreeNuts | FoodTraits.Sulphites | FoodTraits.Alcohol | FoodTraits.Milk | FoodTraits.Egg));
    }

    [Theory]
    [InlineData("christbrot")]
    [InlineData("christ-brote")]
    [InlineData("weihnachtsbrot")]
    [InlineData("osterbrot")]
    [InlineData("oster-brot")]
    [InlineData("fränkisches osterbrot")]
    [InlineData("dinkel-osterbrot")]
    public void FestiveBread_MayHoldRaisinsNutsAndEgg(string name)
    {
        var profile = Profile(name);

        Assert.True(profile.Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat));
        Assert.True(profile.MayContain.HasFlag(
            Fruit | FoodTraits.TreeNuts | FoodTraits.Sulphites | FoodTraits.Alcohol | FoodTraits.Milk | FoodTraits.Egg));
    }

    [Theory]
    [InlineData("früchtenussbrot")]
    [InlineData("früchte-nuss-brot")]
    [InlineData("früchte-nuss-brote")]
    [InlineData("früchte-nussbrot")]
    [InlineData("fruchtnussbrot")]
    [InlineData("trockenfrüchte-nuss-brot")]
    [InlineData("birnennussbrot")]
    [InlineData("birnen-nuss-brot")]
    public void FruitBreadThatNamesItsNuts_HoldsBoth(string name)
    {
        var profile = Profile(name);

        Assert.True(profile.Contains.HasFlag(FoodTraits.Gluten | FoodTraits.TreeNuts | FoodTraits.Nickel | Fruit));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Sulphites | FoodTraits.Alcohol | FoodTraits.Milk | FoodTraits.Egg));
    }

    [Theory]
    [InlineData("früchtebrötchen")]
    [InlineData("früchte-brötchen")]
    [InlineData("fruchtbrötchen")]
    [InlineData("trockenfrüchtebrötchen")]
    [InlineData("früchtebrötli")]
    public void FruitRoll_HoldsDriedFruit_AndMayHoldNutsAndSulphites(string name)
    {
        var profile = Profile(name);

        Assert.True(profile.Contains.HasFlag(FoodTraits.Gluten | Fruit));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.TreeNuts | FoodTraits.Sulphites | FoodTraits.Milk | FoodTraits.Egg));
    }

    [Theory]
    [InlineData("früchtenussbrötchen")]
    [InlineData("früchte-nuss-brötchen")]
    [InlineData("frucht-nussbrötchen")]
    [InlineData("trockenfrüchtenussbrötchen")]
    [InlineData("früchte-nuss-brötli")]
    public void FruitRollThatNamesItsNuts_HoldsBoth(string name)
    {
        var profile = Profile(name);

        Assert.True(profile.Contains.HasFlag(FoodTraits.Gluten | FoodTraits.TreeNuts | FoodTraits.Nickel | Fruit));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Sulphites | FoodTraits.Milk | FoodTraits.Egg));
    }

    [Theory]
    [InlineData("weihnachtsbrotzeit")]
    [InlineData("osterbrotzeit")]
    [InlineData("christbrotzeit")]
    [InlineData("klosterbrotzeit")]
    [InlineData("weihnachtsbrotaufstrich")]
    [InlineData("fruchtnussbrotaufstrich")]
    [InlineData("birnnussbrotaufstrich")]
    [InlineData("butter", "Butter für das Osterbrot")]
    public void WhatOnlyBorrowsTheName_IsNoBread(string name, string? line = null) =>
        Assert.False(Kb.LookupProfile(name, line ?? name)?.Contains.HasFlag(FoodTraits.Gluten) ?? false);

    [Theory]
    [InlineData("früchtenussbrotaufstrich")]
    [InlineData("fruchtnussbrotaufstrich")]
    [InlineData("trockenfrüchtenussbrotaufstrich")]
    [InlineData("birnennussbrotaufstrich")]
    [InlineData("birnnussbrotaufstrich")]
    public void SpreadOfFruitAndNuts_KeepsBothWithoutTheBread(string name)
    {
        var profile = Profile(name);

        Assert.True(profile.Contains.HasFlag(FoodTraits.TreeNuts | Fruit));
        Assert.False((profile.Contains | profile.MayContain).HasFlag(FoodTraits.Gluten));
    }

    [Theory]
    [InlineData("brot")]
    [InlineData("bauernbrot")]
    [InlineData("klosterbrot")]
    [InlineData("kloster-brot")]
    [InlineData("birne und brot")]
    public void PlainBread_StaysWithoutNuts(string name)
    {
        var profile = Profile(name);

        Assert.False((profile.Contains | profile.MayContain).HasFlag(FoodTraits.TreeNuts));
    }

    [Fact]
    public void WithoutNuts_ClearsTheNutsOnly()
    {
        var profile = Profile("früchtebrot ohne nüsse");

        Assert.False(profile.MayContain.HasFlag(FoodTraits.TreeNuts));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Sulphites));
        Assert.True(profile.Contains.HasFlag(FoodTraits.Gluten | Fruit));
    }

    [Theory]
    [InlineData("früchtebrotgewürz")]
    [InlineData("birnbrotgewürz")]
    [InlineData("kletzenbrotgewürz")]
    [InlineData("klötzenbrotgewürz")]
    [InlineData("dörrobstbrotgewürz")]
    [InlineData("trockenfrüchtebrotgewürz")]
    [InlineData("christbrotgewürz")]
    [InlineData("weihnachtsbrotgewürz")]
    [InlineData("osterbrotgewürz")]
    [InlineData("früchtenussbrotgewürz")]
    [InlineData("trockenfrüchtenussbrotgewürz")]
    [InlineData("birnnussbrotgewürz")]
    public void TheSpiceMix_IsNoBread(string name) =>
        Assert.False(Kb.LookupProfile(name, name)?.Contains.HasFlag(FoodTraits.Gluten) ?? false);

    [Theory]
    [InlineData("christbrot", "Glutenfreies Weihnachtsbrot")]
    [InlineData("osterbrot", "Glutenfreies Osterbrot")]
    [InlineData("früchtebrötchen", "Glutenfreie Früchtebrötchen")]
    [InlineData("früchtenussbrot", "Glutenfreies Früchtebrot")]
    public void TheGlutenFreeOne_KeepsItsFruit(string name, string swap)
    {
        Assert.Contains(swap, SwapNames(name, FoodTraits.Gluten));
        Assert.Contains($"{swap} ohne Weizenstärke", SwapNames(name, FoodTraits.Wheat));
        Assert.DoesNotContain(
            SwapNames(name, FoodTraits.Fructans), n => n.StartsWith("Glutenfrei", StringComparison.Ordinal));
    }

    [Fact]
    public void GlutenFreeFruitBread_SettlesTheGluten_NotTheFructansOfTheFruit()
    {
        Assert.Contains("Glutenfreies Früchtebrot", SwapNames("birnbrot", FoodTraits.Gluten));
        Assert.Contains("Glutenfreies Früchtebrot ohne Weizenstärke", SwapNames("birnbrot", FoodTraits.Wheat));
        Assert.DoesNotContain(
            SwapNames("birnbrot", FoodTraits.Fructans), n => n.StartsWith("Glutenfrei", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("glutenfreies früchtebrot")]
    [InlineData("glutenfreie früchtebrote")]
    [InlineData("glutenfreies früchte-brot")]
    [InlineData("glutenfreies fruchtbrot")]
    [InlineData("glutenfreies schnitzbrot")]
    [InlineData("glutenfreies dörrobstbrot")]
    [InlineData("glutenfreies trockenfrüchtebrot")]
    [InlineData("glutenfreie birnweggen")]
    [InlineData("glutenfreie früchtebrötchen")]
    [InlineData("früchtebrot", "Früchtebrot, glutenfrei")]
    [InlineData("früchtebrot", "2 Früchtebrote (glutenfrei)")]
    public void EveryWordingOfTheGlutenFreeOne_LeavesTheFructansOpen(string name, string? line = null)
    {
        var profile = Kb.LookupProfile(name, line ?? name);

        Assert.NotNull(profile);
        Assert.False((profile.Contains | profile.MayContain).HasFlag(FoodTraits.Gluten));
        Assert.True(profile.Contains.HasFlag(Fruit));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Fructans | FoodTraits.Wheat | FoodTraits.TreeNuts));
    }

    [Theory]
    [InlineData("glutenfreies christbrot")]
    [InlineData("glutenfreies osterbrot")]
    [InlineData("osterbrot", "1 Osterbrot (glutenfrei)")]
    public void AGlutenFreeFestiveBread_LeavesTheFructansOfItsRaisinsOpen(string name, string? line = null)
    {
        var profile = Kb.LookupProfile(name, line ?? name);

        Assert.NotNull(profile);
        Assert.False((profile.Contains | profile.MayContain).HasFlag(FoodTraits.Gluten));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Fructans | FoodTraits.Wheat | FoodTraits.TreeNuts));
    }

    [Theory]
    [InlineData("glutenfreies brot")]
    [InlineData("glutenfreier kuchen")]
    [InlineData("glutenfreie apfelschnecken")]
    public void AGlutenFreeBakeWithoutDriedFruit_HoldsNoFructans(string name)
    {
        var profile = Profile(name);

        Assert.False((profile.Contains | profile.MayContain).HasFlag(FoodTraits.Fructans));
    }
}
