using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>The allergen and diet rows of "Warum?": never a "none" or "vegan" while something is open.</summary>
public sealed class RecipeContentsTests
{
    private static readonly IntoleranceSettings EatsEverything = new(HistamineActive: false, LactoseActive: false, AssumeFresh: true);

    [Fact]
    public void NothingFlagged_HasNoAllergen_AndIsVegan()
    {
        var contents = Of(Recipe(), []);

        Assert.Equal((FoodTraits.None, FoodTraits.None, Diet.Vegan, false),
            (contents.Allergens, contents.MaybeAllergens, contents.Diet!.Value, contents.Unchecked));
    }

    [Fact]
    public void Allergens_AreOnlyThoseOfTheEuList_InThePickersOrder()
    {
        var contents = Of(Recipe(Flag(["Egg", "Milk", "Fructose", "Rye", "Gluten"], ["Celery", "Milk"])), []);

        Assert.Equal([FoodTraits.Gluten, FoodTraits.Milk, FoodTraits.Egg], RecipeContents.AllergensIn(contents.Allergens));
        Assert.Equal([FoodTraits.Celery], RecipeContents.AllergensIn(contents.MaybeAllergens));
        Assert.Equal(Diet.Vegetarian, contents.Diet);
    }

    [Theory]
    [InlineData("Milk")]
    [InlineData("Honey")]
    public void SomethingAnimalThatDependsOnTheProduct_IsVegetarian_NeverVegan(string trait) =>
        Assert.Equal(Diet.Vegetarian, Of(Recipe(Flag([], [trait])), []).Diet);

    [Fact]
    public void RennetThatDependsOnTheProduct_StaysOpen()
    {
        var contents = Of(Recipe(Flag(["Milk"], ["AnimalRennet"])), []);

        Assert.Null(contents.Diet);
        Assert.Equal(FoodTraits.AnimalRennet, contents.MaybeNotVegetarian);
    }

    [Theory]
    [InlineData("Meat", FoodTraits.Meat)]
    [InlineData("Pork", FoodTraits.Meat)]
    [InlineData("Fish", FoodTraits.Fish)]
    public void MeatOrFishThatDependsOnTheProduct_IsNotCalledVegetarian(string trait, FoodTraits named)
    {
        var contents = Of(Recipe(Flag([], [trait])), []);

        Assert.Null(contents.Diet);
        Assert.Equal(named, contents.MaybeNotVegetarian);
        Assert.Equal(FoodTraits.None, contents.NotVegetarian);
    }

    [Fact]
    public void ARecipeWithoutLines_LeavesBothOpen()
    {
        var contents = Of(Recipe() with { Ingredients = [] }, []);

        Assert.True(contents.Unchecked);
        Assert.Null(contents.Diet);
    }

    [Theory]
    [InlineData("Pork", FoodTraits.Meat)]
    [InlineData("Fish", FoodTraits.Fish)]
    [InlineData("AnimalRennet", FoodTraits.AnimalRennet)]
    [InlineData("Insects", FoodTraits.Insects)]
    public void WhatRulesOutVegetarian_IsNamed(string trait, FoodTraits named)
    {
        var contents = Of(Recipe(Flag([trait])), []);

        Assert.Null(contents.Diet);
        Assert.Equal([named], RecipeContents.NoVegetarianFoodIn(contents.NotVegetarian));
    }

    [Theory]
    [InlineData("Unknown", true)]
    [InlineData("Allergens", true)]
    [InlineData("Histamine", false)]
    public void ALineNobodyChecked_LeavesAllergensAndDietOpen(string gap, bool open)
    {
        var contents = Of(Recipe(Flag([]) with { Gap = gap }), []);

        Assert.Equal(open, contents.Unchecked);
        Assert.Equal(open ? null : Diet.Vegan, contents.Diet);
    }

    [Fact]
    public void OldFlagsWithoutTraits_LeaveBothOpen()
    {
        var contents = Of(Recipe(Flag([])) with { HasLegacyFlags = true }, []);

        Assert.True(contents.Unchecked);
        Assert.Null(contents.Diet);
    }

    [Fact]
    public void AnAllergenOnlyTheSubstituteBrings_IsNamedAsPossible()
    {
        var flag = Flag(["Milk"]);
        var almondDrink = new SubstitutionDto("Mandeldrink", "Any", "Good", "", new LoadDto("WellTolerated", false, "None", ["TreeNuts", "Almond"], []));

        var contents = Of(Recipe(flag), [flag with { SuggestedSubstitution = almondDrink }]);

        Assert.Equal(FoodTraits.Milk, contents.Allergens);
        Assert.Equal(FoodTraits.TreeNuts, contents.MaybeAllergens);
    }

    [Fact]
    public void AnAllergenTheSubstituteBringsForPartOfTheTable_IsNamedAsPossible()
    {
        var noMilk = EatsEverything with { Avoid = FoodTraits.Milk };
        var noMilkNoNuts = EatsEverything with { Avoid = FoodTraits.Milk | FoodTraits.TreeNuts };
        var flag = Flag(["Milk"]) with { Alternatives = [Substitute("Mandeldrink", "TreeNuts")] };

        var contents = RecipeContents.Of(Recipe(flag), [flag], [noMilk, noMilkNoNuts], []);

        Assert.Equal(FoodTraits.TreeNuts, contents.MaybeAllergens);
    }

    [Fact]
    public void AnAllergenOfThePortionTakenOut_IsNamedAsPossible()
    {
        var noFructose = EatsEverything with { Avoid = FoodTraits.Fructose };
        var flag = Flag(["Fructose"]) with { CanonicalName = "honig", Alternatives = [Substitute("Nussmus", "TreeNuts")] };
        var line = new RecipeIngredientDto("1 EL Honig", "honig", 1, "EL", "Supporting") { Split = new SplitPoint(1, SplitKind.Serve) };

        var contents = RecipeContents.Of(Recipe(flag), [flag], [noFructose, EatsEverything], [line]);

        Assert.Equal(FoodTraits.TreeNuts, contents.MaybeAllergens);
    }

    [Fact]
    public void AWrittenVersion_AddsWhatItsNewLinesContain_AndLeaveOpen()
    {
        var written = Recipe(Flag(["Gluten"], ["Celery"]));

        var contents = RecipeContents.Of(Recipe(), [], [], [], written);

        Assert.Equal(FoodTraits.Gluten, contents.Allergens);
        Assert.Equal(FoodTraits.Celery, contents.MaybeAllergens);
        Assert.True(RecipeContents.Of(Recipe(), [], [], [], Recipe(Flag([]) with { Gap = "Unknown" })).Unchecked);
        Assert.True(RecipeContents.Of(Recipe(), [], [], [], Recipe() with { HasLegacyFlags = true }).Unchecked);
    }

    private static RecipeContents Of(RecipeDetail stored, IReadOnlyList<FlaggedIngredientDto> swaps) =>
        RecipeContents.Of(stored, swaps, [], []);

    private static SubstitutionDto Substitute(string name, params string[] contains) =>
        new(name, "Any", "Good", "", new LoadDto("WellTolerated", false, "None", contains, []));

    private static FlaggedIngredientDto Flag(string[] contains, string[]? mayContain = null) =>
        new("Zutat", "Supporting", "WellTolerated", [], false, "None", null, contains, mayContain);

    private static RecipeDetail Recipe(params FlaggedIngredientDto[] flags) =>
        AppRecipeContentTests.Demo("demo-3") with { Flags = flags, HasLegacyFlags = false };
}
