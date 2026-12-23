using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>A marinade the recipe makes itself is no bought one: its foods are lines of their own.</summary>
public sealed class OwnMarinadeIngestTests
{
    /// <summary>Knows the rice, because a food nobody knows may be the meat of a step.</summary>
    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(
        """[{"name":"Reis","canonical_name":"reis","category":"Grains","class":"WellTolerated","mechanisms":[],"freshness_dependent":false}]""",
        "[]"));

    [Fact]
    public void RecipeWithoutAMarinatingStep_NamesWhatTheProductMayHold() =>
        Assert.Contains("Mustard", MayOfFirstLine(["Pouletbrust anbraten."], "Reis"));

    [Fact]
    public void RecipeThatMarinatesTheLine_DoesNot() =>
        Assert.DoesNotContain("Mustard", MayOfFirstLine(["Pouletbrust mit Öl marinieren."], "Reis"));

    [Theory]
    [InlineData("Reis", false)]
    [InlineData("Rindfleisch", true)]
    [InlineData("Filet", true)]
    [InlineData("Medaillons", true)]
    public void TheMeatOfAStep_IsTheLineOnlyWhenItIsTheOnlyMeat(string secondLine, bool isBought) =>
        Assert.Equal(isBought, MayOfFirstLine(["Das Fleisch über Nacht marinieren."], secondLine).Contains("Mustard"));

    [Theory]
    [InlineData("500 g Pouletbrust, mariniert", "pouletbrust mariniert", "4 Pouletschenkel", "pouletschenkel", "Poulet mit Öl und Paprika marinieren.")]
    [InlineData("300 g Pouletbrust, mariniert", "pouletbrust mariniert", "200 g Pouletbrust", "pouletbrust", "Pouletbrust mit Öl marinieren.")]
    [InlineData("400 g Schweinssteak, mariniert", "schweinssteak mariniert", "400 g Schweinsfilet", "schweinsfilet", "Das Schwein marinieren.")]
    [InlineData("300 g mariniertes Fleisch", "mariniertes fleisch", "500 g Rindfleisch", "rindfleisch", "Das Fleisch marinieren.")]
    [InlineData("300 g Pouletbrust, mariniert", "pouletbrust mariniert", "300 g Pouletbrust, mariniert", "pouletbrust mariniert", "Pouletbrust mit Öl marinieren.")]
    public void StepThatFitsTwoLines_ClearsNone(string raw, string name, string otherRaw, string otherName, string step)
    {
        var recipe = Recipe([step], "Reis") with
        {
            Ingredients = [new(raw, name, null, null, "supporting"), new(otherRaw, otherName, null, null, "supporting")],
        };

        Assert.Contains("Mustard", MayOf(recipe, name));
    }

    [Theory]
    [InlineData("500 g Rindfleisch, mariniert", "Rindfleisch mit Öl marinieren.")]
    [InlineData("500 g mariniertes Rindfleisch", "Rindfleisch mit Öl marinieren.")]
    public void KeptMeatTheListRatesByItsState_IsReadTheSame(string raw, string step)
    {
        const string Name = "mariniertes rindfleisch";
        var knowledge = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(
            """
            [{"name":"Rindfleisch","canonical_name":"rindfleisch","category":"MeatEggs","class":"WellTolerated","mechanisms":[],"freshness_dependent":false},
             {"name":"Mariniertes Fleisch","canonical_name":"mariniertes fleisch","category":"MeatEggs","class":"Avoid","mechanisms":[],"freshness_dependent":false}]
            """,
            "[]"));
        var recipe = Recipe([step], "Reis") with { Ingredients = [new(raw, Name, null, null, "supporting")] };

        var flag = new IngestProcessor(knowledge, knowledge).Process(recipe).Flags.Single(f => f.CanonicalName == Name);

        Assert.DoesNotContain("Mustard", flag.MayContain ?? []);
    }

    [Fact]
    public void LabelOfAProduct_NamesItsWholeMarinade()
    {
        var label = Recipe([], "Rapsöl");

        Assert.Contains("Mustard", MayOf(label, "pouletbrust mariniert"));
        Assert.DoesNotContain("Mustard", MayOf(label with { FullLabel = true }, "pouletbrust mariniert"));
    }

    [Fact]
    public void TheRecipeLineItself_StaysAsWritten()
    {
        var recipe = Recipe(["Pouletbrust mit Öl marinieren."], "Reis");

        Assert.Equal(recipe.Ingredients, Processor().Process(recipe).Ingredients);
    }

    private static IReadOnlyList<string> MayOfFirstLine(IReadOnlyList<string> steps, string secondLine) =>
        MayOf(Recipe(steps, secondLine), "pouletbrust mariniert");

    private static IReadOnlyList<string> MayOf(RecipeInputDto recipe, string name) =>
        Processor().Process(recipe).Flags.First(f => f.CanonicalName == name).MayContain ?? [];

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
