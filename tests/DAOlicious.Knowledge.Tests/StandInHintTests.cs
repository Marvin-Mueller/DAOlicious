using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>"Butter (vegan: Margarine)": the word introduces the stand-in, the butter in front is still made of milk.</summary>
public sealed class StandInHintTests
{
    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Butter (vegan: Margarine)")]
    [InlineData("Butter (vegan: 80 g Margarine)")]
    [InlineData("Butter (vegan: weglassen)")]
    [InlineData("Butter (vegan: ohne)")]
    [InlineData("Butter (vegan: vegane Butter)")]
    [InlineData("Butter (vegan: Margarine), weich")]
    [InlineData("Butter (weich, vegan: Margarine)")]
    [InlineData("Butter (vegan: Margarine (Block))")]
    [InlineData("Butter (vegan, laktosefrei: Margarine)")]
    [InlineData("Butter (vegan = Margarine)")]
    [InlineData("Butter (vegan -> Margarine)")]
    [InlineData("Butter (vegan->Margarine)")]
    [InlineData("Butter (vegan => Margarine)")]
    [InlineData("Butter (vegan → Margarine)")]
    [InlineData("Butter (vegan – Margarine)")]
    [InlineData("Butter (vegan - Margarine)")]
    [InlineData("Butter (vegan/Margarine)")]
    [InlineData("Butter [vegan: Margarine]")]
    [InlineData("Butter (vegane Variante: Margarine)")]
    [InlineData("Butter (vegane Variante Margarine)")]
    [InlineData("Butter (Vegan-Option: Margarine)")]
    [InlineData("Butter (für eine vegane Variante Margarine)")]
    [InlineData("Butter (für Veganer Margarine)")]
    [InlineData("Butter (für Veganer: Margarine)")]
    [InlineData("Butter (für Veganer:innen Margarine)")]
    [InlineData("Butter (Veganer nehmen Margarine)")]
    [InlineData("Butter (wenn vegan, Margarine)")]
    [InlineData("Butter (vegan auch Margarine)")]
    [InlineData("Butter (vegan durch Margarine ersetzen)")]
    [InlineData("Butter (Margarine für vegan)")]
    [InlineData("Butter, vegan: vegane Butter")]
    [InlineData("Butter - vegane Version: vegane Butter")]
    public void ButterWithAStandIn_KeepsMilkAndLactose(string line)
    {
        var profile = Knowledge.LookupProfile("butter", line)!;

        Assert.True(profile.Contains.HasFlag(FoodTraits.Milk), line);
        Assert.NotEqual(LactoseLoad.None, profile.Lactose.Load);
    }

    [Theory]
    [InlineData("ei", "Eier (vegane Variante: Apfelmus)", FoodTraits.Egg)]
    [InlineData("mehl", "Mehl (glutenfrei: Reismehl)", FoodTraits.Gluten)]
    [InlineData("mehl", "Mehl (glutenfrei: glutenfreies Mehl)", FoodTraits.Gluten)]
    [InlineData("spaghetti", "Spaghetti (glutenfrei: Maisspaghetti)", FoodTraits.Gluten)]
    [InlineData("couscous", "Couscous (glutenfrei: Hirse)", FoodTraits.Gluten)]
    [InlineData("garnele", "Garnelen (vegan: Tofu)", FoodTraits.Crustaceans)]
    [InlineData("mandel", "Mandeln (nussfrei: Sonnenblumenkerne)", FoodTraits.Almond)]
    [InlineData("reis und mehl", "Reis und Mehl (glutenfrei: Reismehl)", FoodTraits.Gluten)]
    public void FoodWithAStandIn_KeepsWhatItHolds(string name, string line, FoodTraits held) =>
        Assert.True(Knowledge.LookupProfile(name, line)!.Contains.HasFlag(held), line);

    [Theory]
    [InlineData("butter [vegan: margarine]", "Butter [vegan: Margarine]")]
    [InlineData("butter vegan: margarine", "Butter vegan: Margarine")]
    [InlineData("butter * vegan: margarine", "Butter * vegan: Margarine")]
    public void StandInInTheName_IsNoPartOfTheFood(string name, string line) =>
        Assert.True(Knowledge.LookupProfile(name, line)!.Contains.HasFlag(FoodTraits.Milk), line);

    [Fact]
    public void WhatTheStandInBrings_StaysOnTheLine() =>
        Assert.True(Knowledge.LookupProfile("garnele", "Garnelen (vegan: Tofu)")!.Contains.HasFlag(FoodTraits.Soy));

    [Fact]
    public void FoodBehindTheStandIn_StaysOnTheLine() =>
        Assert.True(Knowledge.LookupProfile("butter", "Butter, vegan: vegane Margarine, 2 Eier")!.Contains.HasFlag(FoodTraits.Egg));

    [Theory]
    [InlineData("Butter (vegan)")]
    [InlineData("Butter, vegan")]
    [InlineData("vegane Butter (z. B. Margarine)")]
    [InlineData("Butter (vegan, weich)")]
    [InlineData("Butter (vegan; zimmerwarm)")]
    [InlineData("Butter (vegan - weich)")]
    [InlineData("Butter (vegan) - weich")]
    [InlineData("Butter, vegan - Raumtemperatur")]
    [InlineData("Butter (vegan - 80 % Fett)")]
    [InlineData("Butter (vegane Variante aus Cashews)")]
    [InlineData("Butter (für Veganer geeignet)")]
    [InlineData("vegane Butter für Kekse")]
    public void WordAboutTheFoodItself_StillFreesIt(string line)
    {
        var profile = Knowledge.LookupProfile("butter", line)!;

        Assert.False(profile.Contains.HasFlag(FoodTraits.Milk), line);
        Assert.Equal(LactoseLoad.None, profile.Lactose.Load);
    }

    [Fact]
    public void WordWithNoFoodInFront_IsAboutTheOneBehind() =>
        Assert.False(Knowledge.LookupProfile("vegan: butter", "Vegan: Butter")!.Contains.HasFlag(FoodTraits.Milk));

    [Fact]
    public void SwapsOfTheFood_StillSolveIt()
    {
        var swaps = Knowledge.FindAll("butter", "Butter (vegan: Margarine)", CookingContext.Any);

        Assert.Contains(swaps, s => s.Fixes is { Lactose: true } fixes && fixes.Traits.HasFlag(FoodTraits.Milk));
    }

    [Theory]
    [InlineData("vegan: ")]
    [InlineData("vegan ")]
    [InlineData("(vegan: ")]
    [InlineData("für vegane ")]
    public void LongLine_IsReadInNoTime(string part)
    {
        ArgumentNullException.ThrowIfNull(part);
        var line = "Butter " + string.Concat(Enumerable.Repeat(part, 10_000 / part.Length));
        var started = TimeProvider.System.GetTimestamp();
        _ = Knowledge.LookupProfile("butter", line);
        var took = TimeProvider.System.GetElapsedTime(started);

        Assert.True(took < TimeSpan.FromSeconds(5), $"{part}: {took}");
    }
}
