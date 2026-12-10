using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>Measured histamine values on each flag (ADR 0075): detail only, the verdict stays the same.</summary>
public class MeasuredHistamineOutputTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(
            """[{"name": "Spinat", "canonical_name": "spinat", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false}]""",
            "[]"));

    private static RecipeOutputDto Process(string canonical, bool withMeasured) =>
        new IngestProcessor(Kb, Kb, measured: withMeasured ? MeasuredHistamineRepository.LoadEmbedded() : null).Process(
            new RecipeInputDto("r1", "Test", "https://example.org/r1",
                [new IngredientInputDto($"200 g {canonical}", canonical, 200, "g", "defining")], Servings: 2));

    private static JsonNode Flag(RecipeOutputDto output) =>
        JsonNode.Parse(JsonSerializer.Serialize(output, Options))!["flags"]![0]!;

    [Fact]
    public void KnownFood_StoresTheMeasuredValues()
    {
        var measured = Flag(Process("spinat", true))["histamine_measured"]!;

        Assert.Equal("spinach", measured["group"]!.GetValue<string>());
        Assert.Equal("SP18", measured["source"]!.GetValue<string>());
        Assert.Equal(18, measured["samples"]!.GetValue<int>());
        Assert.Equal(31.77m, measured["mean"]!.GetValue<decimal>());
        Assert.Equal(69.71m, measured["max"]!.GetValue<decimal>());
        Assert.False(measured.AsObject().ContainsKey("median"));
    }

    [Fact]
    public void MeasuredValues_NeverChangeTheVerdict()
    {
        var with = Process("spinat", true);
        var without = Process("spinat", false);

        Assert.Equal(without.Verdict, with.Verdict);
        Assert.False(Flag(without).AsObject().ContainsKey("histamine_measured"));
    }

    [Fact]
    public void UnknownFood_StoresNoMeasuredValues() =>
        Assert.False(Flag(Process("spinatpesto", true)).AsObject().ContainsKey("histamine_measured"));
}
