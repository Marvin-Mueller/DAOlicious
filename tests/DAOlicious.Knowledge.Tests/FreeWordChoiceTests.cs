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
    [InlineData("vegan oder laktosefreie butter", "200 g vegan oder laktosefreie Butter")]
    [InlineData("vegan/laktosefreie sahne", "200 g vegan/laktosefreie Sahne")]
    [InlineData("entweder vegan oder laktosefreie sahne", "200 ml entweder vegan oder laktosefreie Sahne")]
    public void LactoseFreePick_IsMadeOfMilk_AndHasNoLactose(string name, string line)
    {
        var profile = Knowledge.LookupProfile(name, line)!;

        Assert.True(profile.Contains.HasFlag(FoodTraits.Milk), line);
        Assert.Equal(LactoseLoad.None, profile.Lactose.Load);
    }

    [Theory]
    [InlineData("butter", "Butter, vegan oder laktosearm")]
    [InlineData("butter", "Butter, vegan oder lactosearm")]
    [InlineData("butter", "Butter, vegan oder lactosereduziert")]
    [InlineData("butter", "Butter, vegan oder normal")]
    [InlineData("butter", "Butter, vegan oder nicht")]
    [InlineData("butter", "Butter (vegan oder nicht)")]
    [InlineData("vegane oder tierische butter", "200 g vegane oder tierische Butter")]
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

    /// <summary>"Check the label" of the gluten-free kind is called like the swap, but is no twin of it.</summary>
    [Theory]
    [InlineData("glutenfreie oder vegane nudeln", "200 g glutenfreie oder vegane Nudeln", "Glutenfreie Nudeln")]
    [InlineData("glutenfreie oder normale nudeln", "200 g glutenfreie oder normale Nudeln", "Glutenfreie Nudeln")]
    [InlineData("vegane oder glutenfreie nudeln", "200 g vegane oder glutenfreie Nudeln", "Glutenfreie Nudeln")]
    [InlineData("gluten- oder milchfreie kekse", "gluten- oder milchfreie Kekse", "Glutenfreie Kekse")]
    [InlineData("gluten- oder laktosefreie kekse", "gluten- oder laktosefreie Kekse", "Glutenfreie Kekse")]
    public void KindTheLineNames_StaysItsSwap(string name, string line, string swap) =>
        Assert.Contains(
            Knowledge.FindAll(name, line, CookingContext.Any),
            s => s.ToDisplay == swap && !s.LabelCheck && s.Fixes!.Traits.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("glutenfreie nudeln", "glutenfreie Nudeln, vegan oder eifrei", Gluten)]
    [InlineData("glutenfreie nudeln", "glutenfreie Nudeln, milchfrei oder normal", Gluten)]
    [InlineData("glutenfreie kekse", "glutenfreie Kekse, vegan oder laktosefrei", FoodTraits.Gluten)]
    [InlineData("glutenfreies mehl", "glutenfreies Mehl, vegan oder laktosefrei", FoodTraits.Gluten)]
    [InlineData("vegane butter", "vegane Butter, laktosefrei oder glutenfrei", FoodTraits.Milk)]
    [InlineData("vegane sahne", "vegane Sahne, laktosefrei oder glutenfrei", FoodTraits.Milk)]
    [InlineData("veganes hack", "veganes Hack, glutenfrei oder sojafrei", FoodTraits.Meat)]
    [InlineData("vegane würstchen", "vegane Würstchen, milchfrei oder normal", FoodTraits.Meat)]
    public void WordInFrontOfTheFood_HoldsForEveryKindBehindTheComma(string name, string line, FoodTraits gone) =>
        Assert.Equal(FoodTraits.None, (Knowledge.LookupProfile(name, line)?.Contains ?? FoodTraits.None) & gone);

    [Theory]
    [InlineData("hackfleisch oder vegetarisches/veganes hack", "Hackfleisch oder vegetarisches/veganes Hack")]
    [InlineData("wurst oder vegetarische/vegane wurst", "Wurst oder vegetarische/vegane Wurst")]
    public void AlternativeWithTwoKinds_SolvesWhatBothAreFreeOf(string name, string line)
    {
        var picks = Knowledge.FindAll(name, line, CookingContext.Any).Where(s => s.Note == KnowledgeBase.EitherOrNote).ToList();

        Assert.Equal(2, picks.Count);
        Assert.False(picks[1].Fixes!.Brings!.AnyTraits.HasFlag(FoodTraits.Meat), line);
        Assert.True(picks[1].Fixes!.Traits.HasFlag(FoodTraits.Meat), line);
        Assert.True(picks[1].Fixes!.Brings!.MayContain.HasFlag(FoodTraits.Milk), line);
    }

    [Fact]
    public void MilkFreeKind_BringsNoLactose_AndKeepsTheLactoseFreeSwap()
    {
        Assert.Equal(LactoseLoad.None, Knowledge.LookupProfile("butter", "Butter, vegan oder milchfrei")!.Lactose.Load);
        Assert.Contains(
            Knowledge.FindAll("milchfreie oder eifreie joghurt", "200 g milchfreie oder eifreie Joghurt", CookingContext.Any),
            s => s.ToDisplay == "Laktosefreier Joghurt" && s.Fixes!.Lactose);
    }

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
