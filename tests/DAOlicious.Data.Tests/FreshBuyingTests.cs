using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>"Buy it fresh": freshness-dependent flags of a planned recipe.</summary>
public sealed class FreshBuyingTests
{
    private static FlaggedIngredientDto Flag(string name, bool fresh, string histamine = "Uncertain") =>
        new(name, "defining", histamine, [], fresh, "None", null);

    private static RecipeDetail Recipe(params FlaggedIngredientDto[] flags) =>
        new("r", "R", "manual", Verdict.Green, HasUnfixableCore: false, Ingredients: [], Flags: flags, Instructions: []);

    [Fact]
    public void OnlyFreshnessDependentFlags_InOrder()
    {
        var items = FreshBuying.Items(Recipe(Flag("Lachsfilet", true), Flag("Tomate", false), Flag("Hackfleisch", true, "WellTolerated")));

        Assert.Equal(["Lachsfilet", "Hackfleisch"], items);
    }

    [Fact]
    public void Duplicates_AndBlankNames_AreDropped_AtMostThree()
    {
        var items = FreshBuying.Items(Recipe(
            Flag("Lachs", true), Flag("lachs", true), Flag(" ", true),
            Flag("Forelle", true), Flag("Crevetten", true), Flag("Hackfleisch", true)));

        Assert.Equal(["Lachs", "Forelle", "Crevetten"], items);
    }

    [Fact]
    public void NoFreshFlags_Empty() =>
        Assert.Empty(FreshBuying.Items(Recipe(Flag("Tomate", false))));
}
