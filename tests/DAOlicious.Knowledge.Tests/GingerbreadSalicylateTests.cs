using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Gingerbread is spiced by definition (Leitsätze für Feine Backwaren), with spices that are high
/// in salicylates, so it "depends on the product". Ginger biscuits always contain ginger.
/// Pfeffernüsse are a biscuit, not a nut.
/// </summary>
public sealed class GingerbreadSalicylateTests
{
    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    private static readonly IntoleranceSettings AvoidsSalicylates =
        new(false, false, true) { Avoid = FoodTraits.Salicylates };

    private static FlaggedIngredient Flag(string raw, string canonical, StructuralRole role) =>
        Assert.Single(Scorer.CollectFlags([new RecipeIngredient(raw, canonical, null, role, CookingContext.Any)]));

    [Theory]
    [InlineData("200 g Lebkuchen", "lebkuchen")]
    [InlineData("100 g Pfeffernüsse", "pfeffernüsse")]
    [InlineData("150 g Printen", "printen")]
    [InlineData("200 g Magenbrot", "magenbrot")]
    [InlineData("150 g Spekulatius", "spekulatius")]
    public void SpicedBiscuits_DependOnTheProduct(string raw, string canonical)
    {
        var profile = Kb.LookupProfile(canonical, raw);

        Assert.NotNull(profile);
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Salicylates));
        Assert.False(profile.Contains.HasFlag(FoodTraits.Salicylates));
        Assert.True(profile.Contains.HasFlag(FoodTraits.Gluten));
    }

    [Theory]
    [InlineData("200 g Ingwerkekse", "ingwerkekse")]
    [InlineData("100 g Ingwerplätzchen", "ingwerplätzchen")]
    [InlineData("200 g Ingwerguetzli", "ingwerguetzli")]
    public void GingerBiscuits_ContainSalicylates(string raw, string canonical)
    {
        var flag = Flag(raw, canonical, StructuralRole.Supporting);

        Assert.True(flag.Contains.HasFlag(FoodTraits.Salicylates));
        Assert.NotEqual(Verdict.Green, VerdictRule.Evaluate([flag], AvoidsSalicylates).Verdict);
    }

    [Fact]
    public void Pfeffernuesse_AreNoNut()
    {
        var profile = Kb.LookupProfile("pfeffernüsse", "100 g Pfeffernüsse");

        Assert.NotNull(profile);
        Assert.False(profile.Contains.HasFlag(FoodTraits.TreeNuts));
        Assert.False(profile.Contains.HasFlag(FoodTraits.Nickel));
    }

    [Fact]
    public void Honigkuchen_IsABake()
    {
        var profile = Kb.LookupProfile("honigkuchen", "200 g Honigkuchen");

        Assert.NotNull(profile);
        Assert.True(profile.Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Honey));
    }
}
