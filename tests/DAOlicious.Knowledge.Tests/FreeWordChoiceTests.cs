using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>"Butter, vegan oder laktosefrei": one word per kind, so only what every kind is free of is gone.</summary>
public sealed class FreeWordChoiceTests
{
    private const FoodTraits Gluten = FoodTraits.Gluten | FoodTraits.Wheat;

    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("butter", "Butter, vegan oder laktosefrei")]
    [InlineData("butter", "Butter, laktosefrei oder vegan")]
    [InlineData("butter", "Butter, vegan/laktosefrei")]
    [InlineData("butter", "Butter, vegan bzw. laktosefrei")]
    [InlineData("butter", "Butter, vegan o. laktosefrei")]
    [InlineData("butter", "Butter, vegan, alternativ laktosefrei")]
    [InlineData("butter", "Butter, vegan und/oder laktosefrei")]
    [InlineData("butter", "Butter, vegan oder zumindest laktosefrei")]
    [InlineData("butter", "Butter, entweder vegan oder laktosefrei")]
    [InlineData("butter", "Butter, vegan (oder laktosefrei)")]
    [InlineData("butter", "200 g Butter, zimmerwarm, vegan oder laktosefrei, in Stücken")]
    [InlineData("vegane butter", "vegane Butter (oder laktosefrei)")]
    [InlineData("vegane oder laktosefreie butter", "vegane oder laktosefreie Butter")]
    [InlineData("sahne", "Sahne, pflanzlich oder laktosefrei")]
    [InlineData("joghurt", "Joghurt, vegan oder laktosefrei")]
    [InlineData("vegan sahne und speck", "Sahne, vegan oder laktosefrei, und Speck")]
    public void LactoseFreePick_IsMadeOfMilk_AndHasNoLactose(string name, string line)
    {
        var profile = Knowledge.LookupProfile(name, line)!;

        Assert.True(profile.Contains.HasFlag(FoodTraits.Milk), line);
        Assert.Equal(LactoseLoad.None, profile.Lactose.Load);
    }

    [Theory]
    [InlineData("butter", "Butter, vegan oder laktosearm")]
    [InlineData("butter", "Butter, vegan oder normal")]
    [InlineData("butter", "Butter, vegan, laktosefrei oder glutenfrei")]
    public void PickWithLactose_KeepsMilkAndLactose(string name, string line)
    {
        var profile = Knowledge.LookupProfile(name, line)!;

        Assert.True(profile.Contains.HasFlag(FoodTraits.Milk), line);
        Assert.NotEqual(LactoseLoad.None, profile.Lactose.Load);
    }

    [Theory]
    [InlineData("kekse", "Kekse, glutenfrei oder vegan")]
    [InlineData("kekse", "Kekse, glutenfrei/laktosefrei")]
    [InlineData("kekse", "Kekse, laktose- und glutenfrei oder vegan")]
    [InlineData("laktose- oder glutenfreie kekse", "laktose- oder glutenfreie Kekse")]
    [InlineData("glutenfreie oder vegane kekse", "glutenfreie oder vegane Kekse")]
    public void OnlyOnePickIsGlutenFree_KeepsTheGluten(string name, string line)
    {
        var profile = Knowledge.LookupProfile(name, line)!;

        Assert.True(profile.Contains.HasFlag(Gluten), line);
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Egg), line);
    }

    [Theory]
    [InlineData("sahne", "Sahne, vegan und laktosefrei", FoodTraits.Milk)]
    [InlineData("kekse", "Kekse, laktose- und glutenfrei", Gluten)]
    [InlineData("hack", "Hack, vegetarisch oder vegan", FoodTraits.Meat)]
    [InlineData("nudeln", "Nudeln ohne Ei/ohne Gluten", FoodTraits.Egg)]
    public void WhatEveryPickIsFreeOf_IsGone(string name, string line, FoodTraits gone)
    {
        var profile = Knowledge.LookupProfile(name, line);

        Assert.Equal(FoodTraits.None, ((profile?.Contains ?? FoodTraits.None) | (profile?.MayContain ?? FoodTraits.None)) & gone);
    }

    [Fact]
    public void SwapForTheMilk_IsOffered() =>
        Assert.Contains(
            Knowledge.FindAll("butter", "Butter, vegan oder laktosefrei", CookingContext.Any),
            s => s.ToDisplay == "Pflanzenbutter (Block)" && s.Fixes!.Traits.HasFlag(FoodTraits.Milk));

    [Fact]
    public void WordOfAnotherFood_IsNoKindOfTheFirst() =>
        Assert.False(Knowledge.LookupProfile("vegane butter oder glutenfreie kekse", "vegane Butter oder glutenfreie Kekse")!.Contains.HasFlag(FoodTraits.Milk));

    [Fact]
    public void WithoutLactose_IsAKindOfItsOwn() =>
        Assert.True(Knowledge.LookupProfile("butter", "Butter, vegan oder ohne Laktose")!.Contains.HasFlag(FoodTraits.Milk));

    [Fact]
    public void Choice_OpensNoGap() =>
        Assert.Equal(KnowledgeGap.None, Knowledge.GapOf("butter", "Butter, vegan oder laktosefrei"));

    [Theory]
    [InlineData("vegan, ")]
    [InlineData("laktose- und ")]
    [InlineData("vegan oder ")]
    [InlineData("vegane butter ")]
    [InlineData(" ")]
    public void LongLines_AreReadQuickly(string part)
    {
        ArgumentNullException.ThrowIfNull(part);
        var line = "Butter, vegan" + string.Concat(Enumerable.Repeat(part, 20_000 / part.Length)) + "x";
        var watch = System.Diagnostics.Stopwatch.StartNew();

        _ = Knowledge.LookupProfile("butter", line);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"{part}: {watch.Elapsed}");
    }
}
