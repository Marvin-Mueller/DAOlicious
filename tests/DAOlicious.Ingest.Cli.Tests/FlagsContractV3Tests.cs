using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Domain;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>
/// flags_json contract version 4 (ADR 0007): traits and all substitution candidates with
/// their remaining load, written with the same serializer options as Program.cs.
/// </summary>
public class FlagsContractV3Tests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static JsonNode Process(params IngredientInputDto[] ingredients)
    {
        var output = new IngestProcessor(Kb, Kb).Process(
            new RecipeInputDto("r1", "Test", "https://example.org/r1", ingredients));
        return JsonNode.Parse(JsonSerializer.Serialize(output, Options))!;
    }

    [Fact]
    public void Version_Is3()
    {
        var json = Process(new IngredientInputDto("500 ml Milch", "milch", 500, "ml", "defining"));
        Assert.Equal(RecipeOutputDto.CurrentFlagsVersion, json["flags_version"]!.GetValue<int>());
    }

    [Fact]
    public void Flag_CarriesTraitsAndCandidatesWithRemainingLoad()
    {
        var flag = Process(new IngredientInputDto("500 ml Milch", "milch", 500, "ml", "defining"))["flags"]![0]!;

        Assert.Equal("Milk", flag["contains"]![0]!.GetValue<string>());
        var alternatives = flag["alternatives"]!.AsArray();
        Assert.True(alternatives.Count >= 3);

        var oat = alternatives.Single(a => a!["to_display"]!.GetValue<string>() == "Haferdrink")!;
        Assert.Contains("Gluten", oat["remaining"]!["contains"]!.AsArray().Select(n => n!.GetValue<string>()));
        Assert.Equal("None", oat["remaining"]!["lactose"]!.GetValue<string>());
    }

    [Fact]
    public void TraitOnlyIngredient_IsFlagged_ButDefaultVerdictStaysGreen()
    {
        // Default settings (histamine + lactose) do not avoid meat: still green, flag stored for others.
        // The histamine list must know the line, or it would be uncertain for histamine (ADR 0074).
        var kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(
            """[{"name":"Hähnchenschenkel","canonical_name":"hähnchenschenkel","category":"MeatEggs","class":"WellTolerated","mechanisms":[],"freshness_dependent":false}]""",
            "[]"));
        var output = new IngestProcessor(kb, kb).Process(new RecipeInputDto("r1", "Test", "https://example.org/r1",
            [new IngredientInputDto("400 g Hähnchenschenkel", "hähnchenschenkel", 400, "g", "defining")]));
        var json = JsonNode.Parse(JsonSerializer.Serialize(output, Options))!;

        Assert.Equal((int)Verdict.Green, json["verdict"]!.GetValue<int>());
        Assert.Equal("Meat", json["flags"]![0]!["contains"]![0]!.GetValue<string>());
    }

    [Fact]
    public void LabelCheck_IsMarked()
    {
        var flag = Process(new IngredientInputDto("1 TL Gemüsebrühe", "gemüsebrühe", 1, "tl", "supporting"))["flags"]![0]!;
        Assert.Contains(flag["alternatives"]!.AsArray(), a => a!["label_check"]!.GetValue<bool>());
    }
}
