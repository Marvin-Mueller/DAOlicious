using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>"What can I eat?": the ingredient index sorted for one person.</summary>
public sealed class FoodOverviewTests
{
    private static readonly IntoleranceSettings Histamine = new(true, false, true);
    private static readonly IntoleranceSettings Nothing = new(false, false, true);

    private static FlaggedIngredientDto Flag(string name, string histamine = "WellTolerated", bool fresh = false, string lactose = "None",
        string[]? contains = null, string[]? may = null) =>
        new(name + " (list entry)", "Supporting", histamine, [], fresh, lactose, null, contains, may, CanonicalName: name);

    private static RecipeIngredientDto Line(string canonical, string? raw = null, string? department = null) =>
        new(raw ?? canonical, canonical, null, null, "Supporting", Department: department);

    private static IReadOnlyList<FoodEntry> For(IntoleranceSettings settings, params FlaggedIngredientDto[] flags) =>
        FoodOverview.For(IngredientCatalog.Build([(flags, [.. flags.Select(f => Line(f.CanonicalName!))], false)]), settings);

    [Theory]
    [InlineData("WellTolerated", false, FoodFit.Fine)]
    [InlineData("Uncertain", false, FoodFit.Depends)]
    [InlineData("Avoid", false, FoodFit.Avoid)]
    [InlineData("Avoid", true, FoodFit.Avoid)]
    public void HistamineClass_DecidesTheGroup(string histamine, bool fresh, FoodFit expected) =>
        Assert.Equal(expected, Assert.Single(For(Histamine, Flag("food", histamine, fresh))).Fit);

    [Fact]
    public void FreshFish_NamesFreshness_NotTheVaguerReason() =>
        Assert.Equal([FoodCondition.Fresh], Assert.Single(For(Histamine, Flag("lachs", "Uncertain", fresh: true))).Conditions);

    [Fact]
    public void FreshFish_OfSomeoneWhoDoesNotCountOnFreshness_IsUncertain() =>
        Assert.Equal([FoodCondition.Uncertain], Assert.Single(For(Histamine with { AssumeFresh = false }, Flag("lachs", "Uncertain", fresh: true))).Conditions);

    [Fact]
    public void UncertainFood_OfSomeoneWhoEatsIt_IsFine() =>
        Assert.Equal(FoodFit.Fine, Assert.Single(For(Histamine with { AvoidUncertainHistamine = false }, Flag("birne", "Uncertain"))).Fit);

    [Fact]
    public void OwnExperience_ComesFirst()
    {
        var settings = Histamine with { Tolerated = ["tomate", "champignon"], ToleratedUpTo = new Dictionary<string, int> { ["champignon"] = 50 }, NotTolerated = ["reis"] };
        var foods = For(settings, Flag("tomate", "Avoid"), Flag("champignon", "Avoid"), Flag("reis")).ToDictionary(f => f.CanonicalName);

        Assert.Equal(FoodFit.Fine, foods["tomate"].Fit);
        Assert.True(foods["tomate"].OwnExperience);
        Assert.Equal([FoodCondition.UpTo], foods["champignon"].Conditions);
        Assert.Equal(50, foods["champignon"].UpToGrams);
        Assert.Equal(FoodFit.Avoid, foods["reis"].Fit);
        Assert.True(foods["reis"].Concerns!.Personal);
    }

    [Fact]
    public void OwnExperience_NeverLiftsAnAllergy()
    {
        var settings = Nothing with { Avoid = FoodTraits.Gluten, Tolerated = ["brot"] };

        Assert.Equal(FoodFit.Avoid, Assert.Single(For(settings, Flag("brot", contains: ["Gluten"]))).Fit);
    }

    [Fact]
    public void SmallAmounts_OnlyForWhoMarkedThemFine()
    {
        var strict = Nothing with { Avoid = FoodTraits.Fructose };
        var honey = Flag("honig", contains: ["Fructose"]);

        Assert.Equal(FoodFit.Avoid, Assert.Single(For(strict, honey)).Fit);
        Assert.Equal([FoodCondition.SmallAmount], Assert.Single(For(strict with { SmallAmountsFine = FoodTraits.Fructose }, honey)).Conditions);
    }

    [Fact]
    public void AmountAndCookingOfOneRecipeLine_SayNothingAboutTheFood()
    {
        var settings = Nothing with { Avoid = FoodTraits.Fructose, SmallAmountsFine = FoodTraits.Fructose };
        var little = Flag("honig", contains: ["Fructose"]) with { Doses = new Dictionary<string, string> { ["Fructose"] = "small" }, Grams = 1m };

        Assert.Equal(FoodFit.Depends, Assert.Single(For(settings, little)).Fit);
    }

    [Fact]
    public void MayContain_AsksForTheLabel() =>
        Assert.Equal([FoodCondition.Label], Assert.Single(For(Nothing with { Avoid = FoodTraits.Gluten }, Flag("curry", may: ["Gluten"]))).Conditions);

    [Theory]
    [InlineData("unknown")]
    [InlineData("histamine")]
    public void Gap_IsNeverFine(string gap) =>
        Assert.Equal(FoodFit.Unchecked, Assert.Single(For(Histamine, Flag("kapern") with { Gap = gap })).Fit);

    [Fact]
    public void Gap_OfAListThePersonDoesNotNeed_DoesNotCount() =>
        Assert.Equal(FoodFit.Fine, Assert.Single(For(Nothing with { Avoid = FoodTraits.Gluten }, Flag("kapern") with { Gap = "histamine" })).Fit);

    [Fact]
    public void OldRating_WithoutTraits_IsUncheckedForAnAllergy()
    {
        var index = IngredientCatalog.Build([([], [Line("weizenmehl")], true)]);

        Assert.Equal(FoodFit.Unchecked, Assert.Single(FoodOverview.For(index, Nothing with { Avoid = FoodTraits.Gluten })).Fit);
        Assert.Equal(FoodFit.Fine, Assert.Single(FoodOverview.For(index, Nothing)).Fit);
    }

    [Fact]
    public void MilderLineOfTheSameFood_DoesNotSpeakForIt()
    {
        var milk = Flag("milch", lactose: "High", contains: ["Milk"]);
        var free = Flag("milch", contains: ["Milk"]);
        var settings = new IntoleranceSettings(false, true, true);

        foreach (var order in new[] { new[] { milk, free }, [free, milk] })
        {
            var index = IngredientCatalog.Build(order.Select(f => ((IReadOnlyList<FlaggedIngredientDto>)[f], (IReadOnlyList<RecipeIngredientDto>)[Line("milch")], false)));
            Assert.Equal(FoodFit.Avoid, Assert.Single(FoodOverview.For(index, settings)).Fit);
        }
    }

    [Fact]
    public void Names_AreTheRecipesOwn_InTheirSpellingAndDepartment()
    {
        var index = IngredientCatalog.Build([([Flag("junger gouda")], [Line("junger gouda", "150 g Junger Gouda, gerieben", "dairy")], false)]);

        var cheese = Assert.Single(FoodOverview.For(index, Histamine));
        Assert.Equal("Junger Gouda", cheese.Name);
        Assert.Equal("dairy", cheese.Department);
    }

    [Theory]
    [InlineData("gemüse allgemein")]
    [InlineData("butter oder margarine")]
    [InlineData("salz und pfeffer")]
    public void CollectiveNamesAndSeveralFoods_StayOut(string name) => Assert.Empty(For(Histamine, Flag(name)));
}
