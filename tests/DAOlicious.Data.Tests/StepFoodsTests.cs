using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>A food only the steps or the title name (ADR 0097) has no line: lists, steps and shopping still show it.</summary>
public sealed class StepFoodsTests
{
    private static readonly ShoppingPerson Alex = new("Alex", new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Milk | FoodTraits.Peanut));

    private static readonly SubstitutionDto Margarine = new(
        "Margarine", "Any", "Equivalent", "", Remaining: new LoadDto("WellTolerated", false, "None", [], []));

    private static readonly FlaggedIngredientDto Butter = new("Butter", "Supporting", "WellTolerated", [], false, "Low", Margarine,
        Contains: ["Milk"], Alternatives: [Margarine], CanonicalName: "butter", NamedIn: "step");

    private static readonly FlaggedIngredientDto Peanuts = new("Erdnüsse", "Garnish", "WellTolerated", [], false, "None", null,
        Contains: ["Peanut"], CanonicalName: "erdnüsse", NamedIn: "step");

    private static readonly FlaggedIngredientDto Cream = new("Rahm", "Supporting", "WellTolerated", [], false, "High", null,
        Contains: ["Milk"], CanonicalName: "rahm");

    private static RecipeDetail Rice(params FlaggedIngredientDto[] flags) => new(
        "reis", "Reispfanne", "manual", Verdict.Yellow, HasUnfixableCore: false,
        Ingredients: [new("200 g Reis", "reis", 200, "g", "Defining"), new("1 dl Rahm", "rahm", 1, "dl", "Supporting")],
        Flags: flags,
        Instructions: ["Reis in Butter andünsten.", "Mit Erdnüssen bestreuen."]);

    private static int _next;
    private static string NewId() => $"s{Interlocked.Increment(ref _next)}";

    [Fact]
    public void TheLinesKeepTheirMarks_AndTheStepFoodIsListedOnItsOwn()
    {
        var recipe = Rice(Cream, Peanuts);
        var marks = IngredientMarks.Match(recipe.Ingredients, recipe.Flags);

        Assert.Equal([null, Cream], marks);
        Assert.Equal([Peanuts], IngredientMarks.Unmarked(marks, recipe.Flags));
    }

    [Fact]
    public void ASubstitute_ShowsInTheStep_AlsoWhenNoLineChanges()
    {
        var adapted = AdaptedRecipe.For(Rice(Butter))!;

        Assert.Empty(adapted.Lines);
        Assert.Equal("Margarine", adapted.Steps[0].Single(s => s.Substitute is not null).Substitute);
        Assert.Null(AdaptedRecipe.For(Rice(Butter with { NamedIn = "title" })));
    }

    /// <summary>A step writes the food as its sentence needs it, the flag as a list would.</summary>
    [Fact]
    public void ASubstitute_IsFoundBehindTheEndingOfTheStep()
    {
        var almonds = Margarine with { ToDisplay = "Sonnenblumenkerne" };
        var adapted = AdaptedRecipe.For(Rice(Peanuts with { SuggestedSubstitution = almonds, Alternatives = [almonds] }))!;

        var swapped = adapted.Steps[1].Single(s => s.Substitute is not null);
        Assert.Equal(("Erdnüssen", "Sonnenblumenkerne"), (swapped.Text, swapped.Substitute));
    }

    [Fact]
    public void WithoutASubstitute_TheStepsLoseIt_AndItIsNamed()
    {
        var recipe = Rice(Peanuts);

        Assert.Equal(1, LeftOutLines.CountOf(recipe));
        Assert.Equal("Erdnüsse", Assert.Single(LeftOutLines.ReasonsOf(recipe)).Name);
        Assert.Contains("erdnüsse", LeftOutLines.NamesOf(recipe));
        Assert.Empty(LeftOutLines.IndexesOf(recipe));
        Assert.Equal(0, LeftOutLines.CountOf(Rice(Peanuts with { NamedIn = "title" })));
    }

    [Fact]
    public void TheSubstituteIsBought_TheFoodToLeaveOutAndTheTitleAreNot()
    {
        var bought = ShoppingList.Bought(ShoppingList.FromRecipe(
            Rice(Butter, Peanuts, Butter with { DisplayName = "Käse", CanonicalName = "käse", NamedIn = "title" }), [Alex], NewId));

        Assert.Equal(["Reis", "Rahm", "Margarine"], bought.Select(e => e.Name));
    }

    /// <summary>From the steps of the household's own bouillon: bought like its other foods.</summary>
    [Fact]
    public void AStepFoodOfAHomemadeRecipe_IsBoughtAsItsSubstitute()
    {
        var bought = ShoppingList.Bought(ShoppingList.FromRecipe(Rice(Butter with { Via = "eigen-1" }), [Alex], NewId));

        Assert.Contains("Margarine", bought.Select(e => e.Name));
    }

    /// <summary>A title says nothing about buying, also not that of a linked recipe.</summary>
    [Fact]
    public void ATitleFoodOfAHomemadeRecipe_IsNotBought()
    {
        var bought = ShoppingList.Bought(ShoppingList.FromRecipe(Rice(Butter with { Via = "eigen-1", NamedIn = "title" }), [Alex], NewId));

        Assert.Equal(["Reis", "Rahm"], bought.Select(e => e.Name));
    }

    [Fact]
    public void ASecondWordForALeftOutFood_IsLeftOutToo()
    {
        var recipe = Rice(Peanuts with { AlsoNamed = ["erdnusskerne"] }) with { Instructions = ["Erdnüsse hacken.", "Reis mit Erdnusskernen bestreuen."] };

        var step = AdaptedRecipe.MarkStep(recipe.Instructions[1], null, LeftOutLines.NamesOf(recipe));

        Assert.Equal("Erdnusskernen", Assert.Single(step, s => s.LeftOut).Text);
    }

    [Fact]
    public void AVerbNamedAfterTheFood_IsNotReplaced()
    {
        var adapted = AdaptedRecipe.For(Rice(Butter) with { Instructions = ["Die Form buttern.", "Reis in der Butter andünsten."] })!;

        Assert.Null(Assert.Single(adapted.Steps[0]).Substitute);
        Assert.Contains(adapted.Steps[1], s => s.Substitute == "Margarine");
    }

    [Fact]
    public void NobodyMindsTheStepFood_NothingIsAdded()
    {
        var guest = new ShoppingPerson("Gast", new IntoleranceSettings(false, false, true));

        Assert.Equal(2, ShoppingList.FromRecipe(Rice(Butter, Peanuts), [guest], NewId).Count);
    }
}
