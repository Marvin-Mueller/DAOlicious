using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>A line that says "mariniert" is a bought product, unless the lines are the full ingredient list of one.</summary>
public sealed class BoughtMarinadeIngestTests
{
    private const string Name = "pouletbrust mariniert";

    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    /// <summary>A step is no proof: it may be optional, mean another food or use a marinade from a packet.</summary>
    [Theory]
    [InlineData("Pouletbrust anbraten.")]
    [InlineData("Pouletbrust mit Öl marinieren.")]
    [InlineData("Pouletbrust mit Öl marinieren. Das ist optional.")]
    [InlineData("Sojasauce und Senf verrühren und das Poulet darin marinieren.")]
    public void Recipe_NamesWhatTheProductMayHold_WhateverTheStepsSay(string step) =>
        Assert.Contains("Mustard", MayContain(Recipe("500 g Pouletbrust, mariniert", step)));

    [Fact]
    public void LineThatSaysTheMarinadeIsHomeMade_DoesNot() =>
        Assert.DoesNotContain("Mustard", MayContain(Recipe("500 g Pouletbrust, selbst mariniert", "Pouletbrust anbraten.")));

    [Fact]
    public void LabelOfAProduct_NamesItsWholeMarinade() =>
        Assert.DoesNotContain("Mustard", MayContain(Recipe("500 g Pouletbrust, mariniert") with { FullLabel = true }));

    [Theory]
    [InlineData("500 g Rindfleisch, mariniert")]
    [InlineData("500 g mariniertes Rindfleisch")]
    public void LabelWithKeptMeatTheListRatesByItsState_IsReadTheSame(string raw)
    {
        const string Beef = "mariniertes rindfleisch";
        var knowledge = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(
            """
            [{"name":"Rindfleisch","canonical_name":"rindfleisch","category":"MeatEggs","class":"WellTolerated","mechanisms":[],"freshness_dependent":false},
             {"name":"Mariniertes Fleisch","canonical_name":"mariniertes fleisch","category":"MeatEggs","class":"Avoid","mechanisms":[],"freshness_dependent":false}]
            """,
            "[]"));
        var label = Recipe(raw) with { FullLabel = true, Ingredients = [new(raw, Beef, null, null, "supporting")] };

        var flag = new IngestProcessor(knowledge, knowledge).Process(label).Flags.Single(f => f.CanonicalName == Beef);

        Assert.DoesNotContain("Mustard", flag.MayContain ?? []);
    }

    [Fact]
    public void LabelLineItself_StaysAsWritten()
    {
        var label = Recipe("500 g Pouletbrust, mariniert") with { FullLabel = true };

        Assert.Equal(label.Ingredients, Processor().Process(label).Ingredients);
    }

    private static IReadOnlyList<string> MayContain(RecipeInputDto recipe) =>
        Processor().Process(recipe).Flags.First(f => f.CanonicalName == Name).MayContain ?? [];

    private static IngestProcessor Processor() => new(Knowledge, Knowledge, forRecipe: Knowledge.ForRecipe);

    private static RecipeInputDto Recipe(string raw, params string[] steps) => new(
        Id: "test-1",
        Title: "Pfanne",
        SourceUrl: "https://example.org/pfanne",
        Ingredients: [new IngredientInputDto(raw, Name, 500, "g", "supporting")],
        Instructions: steps);
}
