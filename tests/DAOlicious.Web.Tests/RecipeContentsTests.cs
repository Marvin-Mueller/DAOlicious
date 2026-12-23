using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>The allergen and diet rows of "Warum?": never a "none" or "vegan" while something is open.</summary>
public sealed class RecipeContentsTests
{
    [Fact]
    public void NothingFlagged_HasNoAllergen_AndIsVegan()
    {
        var contents = RecipeContents.Of(Recipe(), []);

        Assert.Equal((FoodTraits.None, FoodTraits.None, Diet.Vegan, false),
            (contents.Allergens, contents.MaybeAllergens, contents.Diet!.Value, contents.Unchecked));
    }

    [Fact]
    public void Allergens_AreOnlyThoseOfTheEuList_InThePickersOrder()
    {
        var contents = RecipeContents.Of(Recipe(Flag(["Egg", "Milk", "Fructose", "Rye", "Gluten"], ["Celery", "Milk"])), []);

        Assert.Equal([FoodTraits.Gluten, FoodTraits.Milk, FoodTraits.Egg], RecipeContents.AllergensIn(contents.Allergens));
        Assert.Equal([FoodTraits.Celery], RecipeContents.AllergensIn(contents.MaybeAllergens));
        Assert.Equal(Diet.Vegetarian, contents.Diet);
    }

    [Theory]
    [InlineData("Milk")]
    [InlineData("Honey")]
    public void SomethingAnimalThatDependsOnTheProduct_IsVegetarian_NeverVegan(string trait) =>
        Assert.Equal(Diet.Vegetarian, RecipeContents.Of(Recipe(Flag([], [trait])), []).Diet);

    [Fact]
    public void RennetThatDependsOnTheProduct_StaysOpen()
    {
        var contents = RecipeContents.Of(Recipe(Flag(["Milk"], ["AnimalRennet"])), []);

        Assert.Equal(Diet.Vegetarian, contents.Diet);
        Assert.Equal(FoodTraits.AnimalRennet, contents.MaybeNotVegetarian);
    }

    [Theory]
    [InlineData("Pork", FoodTraits.Meat)]
    [InlineData("Fish", FoodTraits.Fish)]
    [InlineData("AnimalRennet", FoodTraits.AnimalRennet)]
    [InlineData("Insects", FoodTraits.Insects)]
    public void WhatRulesOutVegetarian_IsNamed(string trait, FoodTraits named)
    {
        var contents = RecipeContents.Of(Recipe(Flag([trait])), []);

        Assert.Null(contents.Diet);
        Assert.Equal([named], RecipeContents.NoVegetarianFoodIn(contents.NotVegetarian));
    }

    [Theory]
    [InlineData("Unknown", true)]
    [InlineData("Allergens", true)]
    [InlineData("Histamine", false)]
    public void ALineNobodyChecked_LeavesAllergensAndDietOpen(string gap, bool open)
    {
        var contents = RecipeContents.Of(Recipe(Flag([]) with { Gap = gap }), []);

        Assert.Equal(open, contents.Unchecked);
        Assert.Equal(open ? null : Diet.Vegan, contents.Diet);
    }

    [Fact]
    public void OldFlagsWithoutTraits_LeaveBothOpen()
    {
        var contents = RecipeContents.Of(Recipe(Flag([])) with { HasLegacyFlags = true }, []);

        Assert.True(contents.Unchecked);
        Assert.Null(contents.Diet);
    }

    [Fact]
    public void AnAllergenOnlyTheSubstituteBrings_IsNamedAsPossible()
    {
        var flag = Flag(["Milk"]);
        var almondDrink = new SubstitutionDto("Mandeldrink", "Any", "Good", "", new LoadDto("WellTolerated", false, "None", ["TreeNuts", "Almond"], []));

        var contents = RecipeContents.Of(Recipe(flag), [flag with { SuggestedSubstitution = almondDrink }]);

        Assert.Equal(FoodTraits.Milk, contents.Allergens);
        Assert.Equal(FoodTraits.TreeNuts, contents.MaybeAllergens);
    }

    private static FlaggedIngredientDto Flag(string[] contains, string[]? mayContain = null) =>
        new("Zutat", "Supporting", "WellTolerated", [], false, "None", null, contains, mayContain);

    private static RecipeDetail Recipe(params FlaggedIngredientDto[] flags) =>
        AppRecipeContentTests.Demo("demo-3") with { Flags = flags, HasLegacyFlags = false };
}
