using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Recipe lines someone does not tolerate by own experience, although ingest did not flag them.</summary>
public sealed class OwnExperienceTests
{
    private static readonly RecipeIngredientDto[] Lines =
    [
        new("2 Zehen Knoblauch", "knoblauch", 2, "Zehen", "Supporting"),
        new("300 g Spinat", "spinat", 300, "g", "Defining"),
    ];

    private static readonly FlaggedIngredientDto[] Flags =
        [new("Spinat", "Defining", "Avoid", ["HighHistamineContent"], false, "None", null, CanonicalName: "spinat")];

    [Fact]
    public void WithoutLists_KeepsTheStoredFlags()
    {
        Assert.Same(Flags, RecipeEvaluation.WithOwnExperience(Flags, Lines, [IntoleranceSettings.Default]));
    }

    [Fact]
    public void AddsUnflaggedLine_WithItsRole_AndNoSubstitute()
    {
        var person = IntoleranceSettings.Default with { NotTolerated = ["Knoblauch", "Spinat"] };

        var flags = RecipeEvaluation.WithOwnExperience(Flags, Lines, [person]);

        Assert.Equal(2, flags.Count);
        var garlic = flags[1];
        Assert.Equal("Knoblauch", garlic.DisplayName);
        Assert.Equal("knoblauch", garlic.CanonicalName);
        Assert.Equal("Supporting", garlic.Role);
        Assert.Null(garlic.SuggestedSubstitution);
    }

    [Fact]
    public void Evaluate_OnlyForThePersonWhoReacts()
    {
        var lines = Lines[..1];
        var reacts = new IntoleranceSettings(false, true, true) { NotTolerated = ["Knoblauch"] };
        var fine = new IntoleranceSettings(false, true, true);

        Assert.Equal(Verdict.Green, RecipeEvaluation.Evaluate([], lines, [fine]).Verdict);
        var (verdict, unfixable, relevant) = RecipeEvaluation.Evaluate([], lines, [fine, reacts]);
        Assert.Equal(Verdict.Yellow, verdict);
        Assert.False(unfixable);
        Assert.True(RecipeEvaluation.ConcernsFor(Assert.Single(relevant), [reacts]).Personal);
    }

    [Fact]
    public void ShoppingList_NamesThePersonForTheLine()
    {
        var detail = new RecipeDetail("r1", "Suppe", "https://example.com", Verdict.Green, false, Lines[..1], [], []);
        var people = new[] { new ShoppingPerson("Kim", new IntoleranceSettings(false, true, true) { NotTolerated = ["Knoblauch"] }) };

        var entry = Assert.Single(ShoppingList.FromRecipe(detail, people, () => "id"));

        Assert.Equal(["Kim"], entry.ForPeople);
    }
}
