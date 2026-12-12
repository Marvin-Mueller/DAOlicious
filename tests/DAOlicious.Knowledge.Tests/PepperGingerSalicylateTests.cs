using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Black pepper and ginger are high in salicylates in Swain 1985, the RPAH lists and the 2015
/// review behind the article (sources.md SAL). They get no swap: as a seasoning they can be left
/// out, a dish built on ginger cannot. Pink and Sichuan pepper are other plants, and pink pepper
/// is no tree nut (sources.md, ANA).
/// </summary>
public sealed class PepperGingerSalicylateTests
{
    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    private static readonly IntoleranceSettings AvoidsSalicylates =
        new(false, false, true) { Avoid = FoodTraits.Salicylates };

    private static IReadOnlyList<FlaggedIngredient> Flags(string raw, string canonical, StructuralRole role) =>
        Scorer.CollectFlags([new RecipeIngredient(raw, canonical, null, role, CookingContext.Any)]);

    [Theory]
    [InlineData("1 Prise Pfeffer", "pfeffer")]
    [InlineData("1 TL weisser Pfeffer", "weisser pfeffer")]
    [InlineData("1 TL Pfefferkörner", "pfefferkörner")]
    [InlineData("1 Stück Ingwer", "ingwer")]
    [InlineData("1 TL Ingwerpulver", "ingwerpulver")]
    public void Seasoning_IsLeftOut_ForWhoAvoidsSalicylates(string raw, string canonical)
    {
        var flag = Assert.Single(Flags(raw, canonical, StructuralRole.Supporting));

        Assert.True(flag.Contains.HasFlag(FoodTraits.Salicylates));
        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate([flag], AvoidsSalicylates).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([flag], new IntoleranceSettings(false, false, true)).Verdict);
    }

    [Fact]
    public void GingerThatDefinesTheDish_DoesNotSuit()
    {
        var flag = Assert.Single(Flags("50 g Ingwer", "ingwer", StructuralRole.Defining));

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([flag], AvoidsSalicylates).Verdict);
    }

    [Theory]
    [InlineData("1 TL rosa Pfeffer", "rosa pfeffer")]
    [InlineData("1 TL Sichuan-Pfeffer", "sichuan-pfeffer")]
    [InlineData("1 TL Szechuanpfeffer", "szechuanpfeffer")]
    public void OtherPlantsCalledPepper_StayUnmarked(string raw, string canonical)
    {
        var profile = Kb.LookupProfile(canonical, raw);

        Assert.NotNull(profile);
        Assert.False(profile.Contains.HasFlag(FoodTraits.Salicylates));
        Assert.Equal(FoodTraits.None, profile.MayContain);
        Assert.Equal(FoodTraits.None, profile.Contains & (FoodTraits.TreeNuts | FoodTraits.Cashew | FoodTraits.Pistachio));
    }
}
