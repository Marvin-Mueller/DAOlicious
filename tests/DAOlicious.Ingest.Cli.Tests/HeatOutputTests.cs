using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>Heat state on flags with a pollen kind (flags_version 8, ADR 0071).</summary>
public class HeatOutputTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static JsonNode Flag(string raw, string name, string? heat, string context = "any", string role = "defining")
    {
        var output = new IngestProcessor(Kb, Kb).Process(
            new RecipeInputDto("r1", "Test", "https://example.org/r1", [new IngredientInputDto(raw, name, null, null, role, context, heat)]));
        return JsonNode.Parse(JsonSerializer.Serialize(output))!["flags"]![0]!;
    }

    [Fact]
    public void PollenLine_CarriesHeatAndLabileKinds()
    {
        var flag = Flag("2 Äpfel", "apfel", "heated");

        Assert.Equal("heated", flag["heat"]!.GetValue<string>());
        Assert.Equal("BirchPollenFoods", Assert.Single(flag["heat_labile"]!.AsArray())!.GetValue<string>());
    }

    [Fact]
    public void MissingHeat_IsUnknown() =>
        Assert.Equal("unknown", Flag("2 Äpfel", "apfel", null)["heat"]!.GetValue<string>());

    [Fact]
    public void LineWithoutPollen_LeavesBothFieldsOut()
    {
        var flag = Flag("200 ml Milch", "milch", "heated").AsObject();

        Assert.False(flag.ContainsKey("heat"));
        Assert.False(flag.ContainsKey("heat_labile"));
    }

    [Fact]
    public void UnknownHeatValue_FailsFast() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Flag("2 Äpfel", "apfel", "baked"));

    [Fact]
    public void FlagsVersion_IsAtLeast8() => Assert.True(RecipeOutputDto.CurrentFlagsVersion >= 8);

    [Fact]
    public void RawFruit_StoresItsCookedForm_WithCooks()
    {
        var alternatives = Flag("2 Äpfel", "apfel", "raw")["alternatives"]!.AsArray();

        var cooked = Assert.Single(alternatives, a => a!.AsObject().ContainsKey("cooks"))!;
        Assert.True(cooked["cooks"]!.GetValue<bool>());
        Assert.Contains("BirchPollenFoods", cooked["remaining"]!["contains"]!.AsArray().Select(t => t!.GetValue<string>()));
    }

    [Theory]
    [InlineData("heated", true)]
    [InlineData("unknown", false)]
    public void SwapOnAHeatedLine_StoresItsKindsCookedAway(string heat, bool stored)
    {
        var appleSauce = Flag("2 Eier", "ei", heat, "baking", "supporting")["alternatives"]!.AsArray()
            .Single(a => a!["to_display"]!.GetValue<string>().StartsWith("Apfelmus", StringComparison.Ordinal))!.AsObject();

        Assert.Equal(stored, appleSauce.ContainsKey("cooked_away"));
        if (stored)
        {
            Assert.Equal("BirchPollenFoods", Assert.Single(appleSauce["cooked_away"]!.AsArray())!.GetValue<string>());
        }
    }
}
