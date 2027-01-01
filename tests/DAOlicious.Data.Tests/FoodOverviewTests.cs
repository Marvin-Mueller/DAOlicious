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

    /// <summary>The index of two recipes with one line each of the same food, in either order.</summary>
    private static IEnumerable<IReadOnlyList<IngredientInfo>> BothOrders(FlaggedIngredientDto one, FlaggedIngredientDto other) =>
        new[] { new[] { one, other }, [other, one] }.Select(order => IngredientCatalog.Build(
            order.Select(f => ((IReadOnlyList<FlaggedIngredientDto>)[f], (IReadOnlyList<RecipeIngredientDto>)[Line(f.CanonicalName!)], false))));

    private static IntoleranceSettings Tolerating(string food, int? upTo, IntoleranceSettings settings) =>
        settings with { Tolerated = [food], ToleratedUpTo = upTo is { } grams ? new Dictionary<string, int> { [food] = grams } : null };

    [Theory]
    [InlineData("WellTolerated", false, FoodFit.Fine)]
    [InlineData("Uncertain", false, FoodFit.Depends)]
    [InlineData("Avoid", false, FoodFit.Avoid)]
    [InlineData("Avoid", true, FoodFit.Avoid)]
    public void HistamineClass_DecidesTheGroup(string histamine, bool fresh, FoodFit expected) =>
        Assert.Equal(expected, Assert.Single(For(Histamine, Flag("food", histamine, fresh))).Fit);

    [Theory]
    [InlineData("rice")]
    [InlineData(null)]
    public void Food_KeepsItsDrawing(string? icon) =>
        Assert.Equal(icon, Assert.Single(FoodOverview.For(
            IngredientCatalog.Build([([Flag("reis")], [Line("reis") with { Icon = icon }], false)]), Nothing)).Icon);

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
    public void Gap_ToleratedUpToAnAmount_NamesTheAmount()
    {
        var settings = Histamine with { Tolerated = ["kapern"], ToleratedUpTo = new Dictionary<string, int> { ["kapern"] = 50 } };
        var capers = Assert.Single(For(settings, Flag("kapern") with { Gap = "histamine" }));

        Assert.Equal(FoodFit.Depends, capers.Fit);
        Assert.Equal([FoodCondition.UpTo], capers.Conditions);
        Assert.Equal(50, capers.UpToGrams);
    }

    [Fact]
    public void Gap_ToleratedInAnyAmount_IsFine() =>
        Assert.Equal(FoodFit.Fine, Assert.Single(For(Histamine with { Tolerated = ["kapern"] }, Flag("kapern") with { Gap = "histamine" })).Fit);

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

    [Theory]
    [InlineData(null)]
    [InlineData(30)]
    public void OldRating_OwnExperienceNeverSettlesAnAllergy(int? upTo)
    {
        var index = IngredientCatalog.Build([([], [Line("weizenmehl")], true)]);
        var settings = Tolerating("weizenmehl", upTo, Nothing with { Avoid = FoodTraits.Gluten });

        Assert.Equal(FoodFit.Unchecked, Assert.Single(FoodOverview.For(index, settings)).Fit);
        Assert.True(IngredientCatalog.AdviceFor(index[0], settings).OldRating);
    }

    [Fact]
    public void OldRating_OwnExperienceSettlesWhatItCanLift()
    {
        var index = IngredientCatalog.Build([([], [Line("honig")], true)]);
        var avoidsFructose = Nothing with { Avoid = FoodTraits.Fructose };

        Assert.Equal(FoodFit.Fine, Assert.Single(FoodOverview.For(index, Tolerating("honig", null, avoidsFructose))).Fit);
        Assert.Equal([FoodCondition.UpTo], Assert.Single(FoodOverview.For(index, Tolerating("honig", 30, avoidsFructose))).Conditions);
    }

    [Fact]
    public void UncheckedLine_IsNotHiddenByACheckedOne_InAnyOrder()
    {
        var plain = Flag("filet", contains: ["Meat"]);
        var marinated = plain with { Gap = "allergens" };
        var settings = Nothing with { Avoid = FoodTraits.Gluten };

        foreach (var index in BothOrders(plain, marinated))
        {
            Assert.Equal(FoodFit.Unchecked, Assert.Single(FoodOverview.For(index, settings)).Fit);
            Assert.True(IngredientCatalog.AdviceFor(index[0], settings).Unchecked);
        }
    }

    [Fact]
    public void LinesWithDifferentReasons_NameAllOfThem()
    {
        foreach (var index in BothOrders(Flag("käse", "Avoid"), Flag("käse", lactose: "High")))
        {
            var concerns = Assert.Single(FoodOverview.For(index, new IntoleranceSettings(true, true, true))).Concerns!;

            Assert.True(concerns.Histamine);
            Assert.True(concerns.Lactose);
        }
    }

    [Fact]
    public void CheckingTheLabel_IsNoSwapWhenAnotherLineContainsTheTraitForSure()
    {
        var label = new SubstitutionDto("Curry", "Any", "Good", "", new LoadDto("WellTolerated", false, "None", [], []), LabelCheck: true);
        var may = Flag("curry", may: ["Gluten"]) with { SuggestedSubstitution = label, Alternatives = [label] };
        var settings = Nothing with { Avoid = FoodTraits.Gluten };

        Assert.True(IngredientCatalog.AdviceFor(IngredientCatalog.Build([([may], [], false)])[0], settings).Substitution!.LabelCheck);
        foreach (var index in BothOrders(may, Flag("curry", contains: ["Gluten"])))
        {
            Assert.Equal(Verdict.Red, IngredientCatalog.AdviceFor(index[0], settings).Verdict);
        }
    }

    [Theory]
    [InlineData("allergens", false)]
    [InlineData(null, true)]
    public void Check_OfALiftableProblemWithAnOpenGap_IsUncheckedLikeTheList(string? gap, bool legacy)
    {
        var index = IngredientCatalog.Build([([Flag("curry", may: ["Gluten"]) with { Gap = gap }], [], legacy)]);
        var settings = Nothing with { Avoid = FoodTraits.Gluten };

        Assert.Equal(FoodFit.Unchecked, Assert.Single(FoodOverview.For(index, settings)).Fit);
        var advice = IngredientCatalog.AdviceFor(index[0], settings);
        Assert.Equal((Verdict.Yellow, legacy, !legacy), (advice.Verdict, advice.OldRating, advice.Unchecked));
        Assert.Equal(FoodTraits.Gluten, advice.Concerns!.UncertainTraits);
    }

    [Fact]
    public void Check_NamesTheSameConditionAsTheList()
    {
        var little = Flag("honig", contains: ["Fructose"]) with { Doses = new Dictionary<string, string> { ["Fructose"] = "small" }, Grams = 1m };
        var settings = Nothing with { Avoid = FoodTraits.Fructose, SmallAmountsFine = FoodTraits.Fructose };

        var advice = IngredientCatalog.AdviceFor(IngredientCatalog.Build([([little], [], false)])[0], settings);
        Assert.Equal(Verdict.Yellow, advice.Verdict);
        Assert.Equal([FoodCondition.SmallAmount], advice.Conditions);
    }

    private static FlaggedIngredientDto Named(string name, string entry, string english) =>
        Flag(name) with { DisplayName = entry, DisplayNames = new Dictionary<string, string> { ["en"] = english } };

    [Fact]
    public void OtherLanguage_TranslatesTheFood_NotTheListEntry()
    {
        var index = IngredientCatalog.Build(
        [
            ([Named("walnuss", "Walnüsse", "Walnuts"), Named("knoblauch", "Knoblauch frisch", "Fresh garlic"), Named("gouda", "Käse, gereift", "Cheese, matured"), Named("emmentaler", "Käse, gereift", "Cheese, matured")], [], false),
        ]);

        Assert.Equal(["Emmentaler", "Fresh garlic", "Gouda", "Walnuts"], FoodOverview.For(index, Histamine, new ContentLanguage(["en"])).Select(f => f.Name));
    }

    [Fact]
    public void LineWorseOnHistamine_DoesNotHideTheLactoseOfAnother()
    {
        var matured = Flag("käse", "Avoid", contains: ["Milk"]);
        var soft = Flag("käse", lactose: "High", contains: ["Milk"]);

        foreach (var index in BothOrders(matured, soft))
        {
            Assert.Equal(FoodFit.Avoid, Assert.Single(FoodOverview.For(index, new IntoleranceSettings(false, true, true))).Fit);
            Assert.Equal(FoodFit.Avoid, Assert.Single(FoodOverview.For(index, Histamine)).Fit);
            Assert.Equal(Verdict.Red, IngredientCatalog.AdviceFor(index[0], new IntoleranceSettings(false, true, true)).Verdict);
            Assert.Equal(Verdict.Red, IngredientCatalog.AdviceFor(index[0], Histamine).Verdict);
        }
    }

    [Fact]
    public void LinesWithDifferentConditions_NameAllOfThem()
    {
        var index = IngredientCatalog.Build(
        [
            ([Flag("wurst", "Uncertain")], [Line("wurst")], false),
            ([Flag("wurst", may: ["Gluten"])], [Line("wurst")], false),
        ]);

        Assert.Equal(
            [FoodCondition.Label, FoodCondition.Uncertain],
            Assert.Single(FoodOverview.For(index, Histamine with { Avoid = FoodTraits.Gluten })).Conditions);
    }

    [Fact]
    public void MilderLineOfTheSameFood_DoesNotSpeakForIt()
    {
        var milk = Flag("milch", lactose: "High", contains: ["Milk"]);
        var free = Flag("milch", contains: ["Milk"]);
        var settings = new IntoleranceSettings(false, true, true);

        foreach (var index in BothOrders(milk, free))
        {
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

    [Theory]
    [InlineData("gemüse allgemein", true)]
    [InlineData("lauch", false)]
    public void Groups_AreReportedAsLeftOut(string name, bool expected) =>
        Assert.Equal(expected, FoodOverview.LeavesOutGroups(IngredientCatalog.Build([([], [Line(name)], false)])));
}
