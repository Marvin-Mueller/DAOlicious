using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Domain;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>The recipe title, or else the portal's categories, settle a generic cut's species in the stored flags.</summary>
public class TitleSpeciesIngestTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static readonly IngredientInputDto Cut = new("400 g Brustfilet", "brustfilet", 400, "g", "defining");

    private static JsonNode Flag(
        string title, Func<string, IReadOnlyList<string>?, RecipeTitleKnowledge?>? forRecipe, IReadOnlyList<string>? categories = null)
    {
        var output = new IngestProcessor(Kb, Kb, forRecipe: forRecipe).Process(
            new RecipeInputDto("r1", title, "https://example.org/r1", [Cut]) { SourceCategories = categories });
        return JsonNode.Parse(JsonSerializer.Serialize(output, Options))!["flags"]![0]!;
    }

    private static List<string> Names(JsonNode flag, string field) =>
        [.. flag[field]!.AsArray().Select(n => n!.GetValue<string>())];

    [Fact]
    public void PoultryTitle_CutMayNoLongerBeMammalMeat()
    {
        Assert.Contains(nameof(FoodTraits.MammalMeat), Names(Flag("Hähnchen-Curry", null), "may_contain"));

        var flag = Flag("Hähnchen-Curry", Kb.ForRecipe);
        Assert.DoesNotContain(nameof(FoodTraits.MammalMeat), Names(flag, "may_contain"));
        Assert.Contains(nameof(FoodTraits.Meat), Names(flag, "contains"));
    }

    [Fact]
    public void TitleWithoutSpecies_LeavesTheCutOpen() =>
        Assert.Contains(nameof(FoodTraits.MammalMeat), Names(Flag("Curry mit Reis", Kb.ForRecipe), "may_contain"));

    [Fact]
    public void PoultryCategory_SettlesTheCutWhenTheTitleNamesNoSpecies()
    {
        var flag = Flag("Curry mit Reis", Kb.ForRecipe, ["Hauptspeise", "Geflügel"]);
        Assert.DoesNotContain(nameof(FoodTraits.MammalMeat), Names(flag, "may_contain"));
        Assert.Contains(nameof(FoodTraits.Meat), Names(flag, "contains"));
    }

    [Fact]
    public void SourceCategories_AreReadFromTheScorerInput()
    {
        var input = JsonSerializer.Deserialize<RecipeInputDto>(
            """{"id":"r1","title":"Curry","source_url":"u","ingredients":[],"source_categories":["Geflügel"]}""")!;
        Assert.Equal(["Geflügel"], input.SourceCategories!);
    }
}
