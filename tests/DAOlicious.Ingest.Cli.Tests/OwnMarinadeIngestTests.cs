using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>A marinade the recipe makes itself is no bought one: its foods are lines of their own.</summary>
public sealed class OwnMarinadeIngestTests
{
    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    [Fact]
    public void RecipeWithoutAMarinatingStep_NamesWhatTheProductMayHold() =>
        Assert.Contains("Mustard", MayOfFirstLine(["Pouletbrust anbraten."], "Reis"));

    [Fact]
    public void RecipeThatMarinatesTheLine_DoesNot() =>
        Assert.DoesNotContain("Mustard", MayOfFirstLine(["Pouletbrust mit Öl marinieren."], "Reis"));

    [Theory]
    [InlineData("Reis", false)]
    [InlineData("Rindfleisch", true)]
    public void TheMeatOfAStep_IsTheLineOnlyWhenItIsTheOnlyMeat(string secondLine, bool isBought) =>
        Assert.Equal(isBought, MayOfFirstLine(["Das Fleisch über Nacht marinieren."], secondLine).Contains("Mustard"));

    [Fact]
    public void TheRecipeLineItself_StaysAsWritten()
    {
        var recipe = Recipe(["Pouletbrust mit Öl marinieren."], "Reis");

        Assert.Equal(recipe.Ingredients, Processor().Process(recipe).Ingredients);
    }

    private static IReadOnlyList<string> MayOfFirstLine(IReadOnlyList<string> steps, string secondLine) =>
        Processor().Process(Recipe(steps, secondLine)).Flags
            .Single(f => f.CanonicalName == "pouletbrust mariniert").MayContain ?? [];

    private static IngestProcessor Processor() => new(Knowledge, Knowledge, forRecipe: Knowledge.ForRecipe);

    private static RecipeInputDto Recipe(IReadOnlyList<string> steps, string secondLine) => new(
        Id: "test-1",
        Title: "Pfanne",
        SourceUrl: "https://example.org/pfanne",
        Ingredients:
        [
            new IngredientInputDto("500 g Pouletbrust, mariniert", "pouletbrust mariniert", 500, "g", "supporting"),
#pragma warning disable CA1308 // canonical names are lower case
            new IngredientInputDto(secondLine, secondLine.ToLowerInvariant(), null, null, "supporting"),
#pragma warning restore CA1308
        ],
        Instructions: steps);
}
