namespace DAOlicious.Domain.Tests;

/// <summary>"What didn't agree with you?": ingredients that keep coming back in "No" recipes.</summary>
public class CommonCausesTests
{
    private static FlaggedIngredient Flag(string canonical, ToleranceClass histamine = ToleranceClass.Avoid) =>
        new(char.ToUpperInvariant(canonical[0]) + canonical[1..], StructuralRole.Supporting, histamine, HistamineMechanisms.None,
            false, LactoseLoad.None, null, FoodTraits.None, CanonicalName: canonical);

    private static (IReadOnlyList<FlaggedIngredient>, Verdict) Recipe(Verdict verdict, params string[] names) =>
        ([.. names.Select(n => Flag(n))], verdict);

    [Fact]
    public void For_CountsAcrossRecipes_MostFrequentFirst()
    {
        var causes = CommonCauses.For(
        [
            Recipe(Verdict.Yellow, "knoblauch", "spinat"),
            Recipe(Verdict.Green, "knoblauch", "rahm", "spinat"),
            Recipe(Verdict.Yellow, "knoblauch", "rahm"),
            Recipe(Verdict.Green, "zitrone"),
        ], IntoleranceSettings.Default);

        Assert.Equal(["knoblauch", "spinat", "rahm"], causes.Select(c => c.CanonicalName));
        Assert.Equal(new CommonCause("knoblauch", "Knoblauch", 3, 4), causes[0]);
    }

    [Fact]
    public void For_NeedsAtLeastTwoRecipes()
    {
        Assert.Empty(CommonCauses.For([Recipe(Verdict.Yellow, "knoblauch", "spinat")], IntoleranceSettings.Default));
        Assert.Empty(CommonCauses.For(
            [Recipe(Verdict.Yellow, "knoblauch"), Recipe(Verdict.Yellow, "spinat")], IntoleranceSettings.Default));
    }

    [Fact]
    public void For_CountsAnIngredientOncePerRecipe()
    {
        Assert.Empty(CommonCauses.For([Recipe(Verdict.Yellow, "knoblauch", "knoblauch")], IntoleranceSettings.Default));
    }

    [Fact]
    public void For_SkipsRedRecipes_AndWhatIsAlreadyNoted()
    {
        var settings = IntoleranceSettings.Default with { NotTolerated = ["Spinat"] };

        var causes = CommonCauses.For(
        [
            Recipe(Verdict.Yellow, "knoblauch", "spinat"),
            Recipe(Verdict.Red, "knoblauch", "tomate"),
            Recipe(Verdict.Green, "spinat", "tomate"),
        ], settings);

        Assert.Empty(causes);
    }

    [Fact]
    public void For_IgnoresIngredientsWithoutLoad_AndCapsTheList()
    {
        string[] names = ["a1", "b2", "c3", "d4"];
        var causes = CommonCauses.For(
        [
            ([.. names.Select(n => Flag(n)), Flag("salz", ToleranceClass.WellTolerated)], Verdict.Yellow),
            ([.. names.Select(n => Flag(n)), Flag("salz", ToleranceClass.WellTolerated)], Verdict.Yellow),
        ], IntoleranceSettings.Default);

        Assert.Equal(CommonCauses.Max, causes.Count);
        Assert.DoesNotContain(causes, c => c.CanonicalName == "salz");
        Assert.All(causes, c => Assert.Equal(2, c.Of));
    }

    [Fact]
    public void For_WeighsTolerated_ARecipeThatAgreedRanksAnIngredientLower()
    {
        (IReadOnlyList<FlaggedIngredient>, Verdict)[] no =
        [
            Recipe(Verdict.Yellow, "knoblauch", "spinat"),
            Recipe(Verdict.Yellow, "knoblauch", "spinat"),
            Recipe(Verdict.Yellow, "knoblauch"),
        ];
        (IReadOnlyList<FlaggedIngredient>, Verdict)[] yes =
        [
            Recipe(Verdict.Green, "knoblauch"),
            Recipe(Verdict.Green, "knoblauch", "rahm"),
            Recipe(Verdict.Red, "spinat"),
        ];

        var causes = CommonCauses.For(no, IntoleranceSettings.Default, yes);

        // Spinat: 2/3 of "No", 0/2 of "Yes" (the red one is not counted); Knoblauch: 3/3 vs 2/2.
        Assert.Equal(["spinat", "knoblauch"], causes.Select(c => c.CanonicalName));
        Assert.Equal(new CommonCause("spinat", "Spinat", 2, 3, 0, 2), causes[0]);
        Assert.Equal(new CommonCause("knoblauch", "Knoblauch", 3, 3, 2, 2), causes[1]);
        Assert.Equal(0, causes[1].Weight);
    }

    [Fact]
    public void For_WithoutToleratedRecipes_RanksAsBefore()
    {
        var causes = CommonCauses.For(
            [Recipe(Verdict.Yellow, "knoblauch", "spinat"), Recipe(Verdict.Yellow, "knoblauch", "spinat")],
            IntoleranceSettings.Default, []);

        Assert.Equal(["knoblauch", "spinat"], causes.Select(c => c.CanonicalName));
        Assert.All(causes, c => Assert.Equal((0, 0), (c.Tolerated, c.OfTolerated)));
    }
}
