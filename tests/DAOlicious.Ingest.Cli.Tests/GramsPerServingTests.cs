using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>Grams of the food per serving on each flag (flags_version 6, docs/features/personal-thresholds.md rule 5).</summary>
public class GramsPerServingTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static JsonNode Flag(int? servings, double? amount, string unit)
    {
        var output = new IngestProcessor(Kb, Kb).Process(
            new RecipeInputDto("r1", "Test", "https://example.org/r1", [new IngredientInputDto($"{amount} {unit} Milch", "milch", amount, unit, "defining")], Servings: servings));
        return JsonNode.Parse(JsonSerializer.Serialize(output, Options))!["flags"]![0]!;
    }

    [Fact]
    public void MassUnits_GiveGramsPerServing_RoundedToOneDecimal()
    {
        Assert.Equal(125m, Flag(4, 500, "g")["grams"]!.GetValue<decimal>());
        Assert.Equal(333.3m, Flag(3, 1, "kg")["grams"]!.GetValue<decimal>());
    }

    [Theory]
    [InlineData(null, 500.0, "g")]
    [InlineData(4, null, "g")]
    [InlineData(4, 2.0, "Prise")]
    public void UnknownServingsAmountOrUnit_LeaveGramsOut(int? servings, double? amount, string unit) =>
        Assert.False(Flag(servings, amount, unit).AsObject().ContainsKey("grams"));
}
