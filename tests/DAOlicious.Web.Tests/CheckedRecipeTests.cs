using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

/// <summary>What the page of a recipe taking shape lights up at the end.</summary>
public sealed class CheckedRecipeTests
{
    private static FlaggedIngredientDto Flag(string name, string role, SubstitutionDto? swap = null) =>
        new(name, role, "Avoid", [], FreshnessDependent: false, Lactose: "None", swap, CanonicalName: name);

    private static CheckedRecipe Of(params FlaggedIngredientDto[] flags) => CheckedRecipe.Of(
        new RecipeDetail("s", "Suppe", "manual", Verdict.Yellow, false,
            [new("200 ml Sahne", "sahne", 200, "ml", "Supporting"), new("3 Tomaten", "tomate", 3, null, "Defining"), new("1 Karotte", "karotte", 1, null, "Supporting")],
            flags, ["Kochen."]),
        Texts.For(UiLanguage.German));

    [Fact]
    public void AFlaggedLine_HasItsColourAndItsSubstitute()
    {
        var result = Of(
            Flag("sahne", "supporting", new SubstitutionDto("Hafersahne (ungesüsst)", "", "Good", "") { Icon = "bottle" }),
            Flag("tomate", "defining"));

        Assert.Equal(("warn", "Mit Anpassung"), (result.Tone, result.Label));
        Assert.Equal([new("200 ml Sahne", "warn", "Hafersahne", "bottle"), new("3 Tomaten", "stop", null, null)], result.Foods);
    }

    [Fact]
    public void TheSameFoodWithAnotherLabel_TakesNoPlace() =>
        Assert.Null(Assert.Single(Of(Flag("sahne", "supporting", new SubstitutionDto("Sahne", "", "Good", "", LabelCheck: true))).Foods!).Swap);

    [Fact]
    public void AFlagWithoutALine_MarksNone() => Assert.Null(Of(Flag("sahne", "supporting"), Flag("ei", "supporting")).Foods);

    /// <summary>A problem of a homemade ingredient stands in its own recipe, no line here shows it.</summary>
    [Fact]
    public void AFlagOfAHomemadeIngredient_MarksNone() =>
        Assert.Null(Of(Flag("sahne", "supporting"), Flag("ei", "supporting") with { Via = "eigen-1" }).Foods);

    [Fact]
    public void NothingFlagged_IsKnownAsThat() => Assert.Equal([], Of().Foods);
}
