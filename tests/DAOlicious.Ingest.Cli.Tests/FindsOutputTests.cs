using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>finds_json (docs/features/hard-to-find.md): hard-to-find lines with alternatives rated by their own load.</summary>
public class FindsOutputTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Empty SIGHI list: only foods the other lists know (neutral foods, traits) are rated.</summary>
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private const string File = """
        { "entries": [ { "key": "mirin", "match": ["mirin"],
            "what": { "de": "Süsser Reiswein.", "en": "Sweet rice wine.", "es": "Vino de arroz dulce." },
            "alternatives": [
              { "name": { "de": "Wasser", "en": "Water", "es": "Agua" }, "canonical": "wasser", "quality": "Acceptable",
                "note": { "de": "Eine Prise.", "en": "A pinch.", "es": "Una pizca." } },
              { "name": { "de": "Unbekanntes", "en": "Unknown", "es": "Desconocido" }, "canonical": "xyzunbekannt" } ] } ] }
        """;

    private static JsonNode Process(HardToFind? finds, params IngredientInputDto[] ingredients)
    {
        var output = new IngestProcessor(Kb, Kb, hardToFind: finds).Process(
            new RecipeInputDto("r1", "Test", "https://example.org/r1", ingredients));
        return JsonNode.Parse(JsonSerializer.Serialize(output, Options))!;
    }

    private static readonly IngredientInputDto Salt = new("Salz", "salz", null, null, "supporting");
    private static readonly IngredientInputDto Mirin = new("2 EL Mirin", "mirin", 2, "EL", "supporting");

    [Fact]
    public void HardToFindLine_StoresWhatAndRatedAlternatives_DropsUnknownOnes()
    {
        var find = Assert.Single(Process(HardToFind.LoadFromJson(File), Salt, Mirin)["finds"]!.AsArray())!;
        Assert.Equal(1, find["line"]!.GetValue<int>());
        Assert.Equal("mirin", find["key"]!.GetValue<string>());
        Assert.Equal("Süsser Reiswein.", find["what"]!.GetValue<string>());
        Assert.Equal("Sweet rice wine.", find["what_names"]!["en"]!.GetValue<string>());
        Assert.Null(find["where"]);
        var alternative = Assert.Single(find["alternatives"]!.AsArray())!;
        Assert.Equal("Wasser", alternative["to_display"]!.GetValue<string>());
        Assert.Equal("Water", alternative["to_display_names"]!["en"]!.GetValue<string>());
        Assert.Equal("Eine Prise.", alternative["note"]!.GetValue<string>());
        Assert.Equal("WellTolerated", alternative["remaining"]!["histamine_class"]!.GetValue<string>());
    }

    [Fact]
    public void NoHardToFindLine_OrNoList_StoresNothing()
    {
        Assert.Null(Process(HardToFind.LoadFromJson(File), Salt)["finds"]);
        Assert.Null(Process(null, Mirin)["finds"]);
    }
}
