using System.Text.Json;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>nutrition in the CLI output, the shape of nutrition_json v1 (ADR 0031, wish 12c).</summary>
public sealed class NutritionOutputTests
{
    private static readonly SighiProfileRepository Sighi = SighiProfileRepository.LoadFromFiles(
        Path.Combine(RepoRoot(), "data", "sighi-demo.json"),
        Path.Combine(RepoRoot(), "src", "DAOlicious.Knowledge", "data", "lactose.json"));

    private static RecipeInputDto Gratin() => new(
        Id: "gratin", Title: "Gratin", SourceUrl: "manual",
        Ingredients:
        [
            new IngredientInputDto("800 g Kartoffeln", "kartoffel", 800, "g", "defining"),
            new IngredientInputDto("200 ml Sahne", "sahne", 200, "ml", "supporting"),
            new IngredientInputDto("Salz", "salz", null, null, "garnish"),
            new IngredientInputDto("1 Becher Drachenfrucht", "drachenfrucht", 1, "Becher", "garnish"),
        ]);

    private static IngestProcessor Processor(NutritionCalculator? nutrition)
    {
        var knowledge = KnowledgeBase.Create(Sighi);
        return new IngestProcessor(knowledge, knowledge, nutrition: nutrition);
    }

    [Fact]
    public void WithoutAFoodTable_NoNutritionIsWritten()
    {
        var output = Processor(null).Process(Gratin());
        Assert.Null(output.Nutrition);
        Assert.DoesNotContain("\"nutrition\"", JsonSerializer.Serialize(output), StringComparison.Ordinal);
    }

    [Fact]
    public void Nutrition_HasTheStoredShape()
    {
        var output = Processor(new NutritionCalculator(NutritionKnowledge.LoadDemo())).Process(Gratin());
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(output));
        var nutrition = json.RootElement.GetProperty("nutrition");

        Assert.Equal(2, nutrition.GetProperty("v").GetInt32());
        Assert.Equal(0.67m, nutrition.GetProperty("coverage").GetDecimal());
        Assert.Equal([3], nutrition.GetProperty("skipped").EnumerateArray().Select(e => e.GetInt32()));
        Assert.Equal([2], nutrition.GetProperty("negligible").EnumerateArray().Select(e => e.GetInt32()));

        var lines = nutrition.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal(2, lines.Count);
        Assert.Equal(0, lines[0].GetProperty("i").GetInt32());
        // The demo table knows calcium for every food: eight declared values plus calcium (v2).
        Assert.Equal(9, lines[0].GetProperty("n").GetArrayLength());

        // A flagged line's swaps line up with its flag's alternatives: the cream carries the
        // lactose flag, the potatoes the nightshade flag.
        var flags = json.RootElement.GetProperty("flags");
        foreach (var line in lines)
        {
            int flag = line.GetProperty("flag").GetInt32();
            int alternatives = flags[flag].GetProperty("alternatives").GetArrayLength();
            Assert.Equal(alternatives, line.TryGetProperty("swaps", out JsonElement swaps) ? swaps.GetArrayLength() : 0);
        }
    }

    [Fact]
    public void Nutrition_NeverChangesTheVerdictOrFlags()
    {
        var without = Processor(null).Process(Gratin());
        var with = Processor(new NutritionCalculator(NutritionKnowledge.LoadDemo())).Process(Gratin());
        Assert.Equal(without.Verdict, with.Verdict);
        Assert.Equal(JsonSerializer.Serialize(without.Flags), JsonSerializer.Serialize(with.Flags));
    }

    [Fact]
    public void Scores_HaveTheStoredShape_AndAreMissingWithASkippedLine()
    {
        var processor = Processor(new NutritionCalculator(NutritionKnowledge.LoadDemo()));
        var full = Gratin() with { Ingredients = [.. Gratin().Ingredients.Take(3)] };
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(processor.Process(full)));
        var scores = json.RootElement.GetProperty("nutrition").GetProperty("scores");

        Assert.Matches("^[A-E]$", scores.GetProperty("original").GetProperty("nutri").GetString());
        Assert.Matches("^[A-E]$", scores.GetProperty("default").GetProperty("nutri").GetString());
        Assert.Equal(["starch"], scores.GetProperty("original").GetProperty("plate").EnumerateArray().Select(e => e.GetString()));
        var flags = json.RootElement.GetProperty("flags").GetArrayLength();
        Assert.Equal(flags, scores.GetProperty("picks").GetArrayLength());

        using var partial = JsonDocument.Parse(JsonSerializer.Serialize(processor.Process(Gratin())));
        Assert.False(partial.RootElement.GetProperty("nutrition").TryGetProperty("scores", out _));
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "data", "sighi-demo.json")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
