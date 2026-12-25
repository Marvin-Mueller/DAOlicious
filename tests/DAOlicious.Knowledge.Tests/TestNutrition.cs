using System.Text.Json;
using System.Text.RegularExpressions;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The real mapping with a food table that holds every food it names. The BLS values stay in the
/// private data repo (ADR 0016), so each food gets the same placeholder values: enough for tests
/// of names and grams, not of nutrients.
/// </summary>
internal static partial class TestNutrition
{
    /// <summary>Every mapped food can be counted.</summary>
    public static NutritionKnowledge AllFoods { get; } = Create();

    /// <summary>true for a food named by its BLS 4.0 code instead of an id of the demo table.</summary>
    public static bool IsBlsCode(string food) => BlsCode().IsMatch(food);

    private static NutritionKnowledge Create()
    {
        var foods = NutritionKnowledge.LoadDemo().Entries
            .Select(e => e.Food)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Select(id => new { id, name = id, n = Enumerable.Repeat(1, 8) });
        using var stream = typeof(NutritionKnowledge).Assembly.GetManifestResourceStream("DAOlicious.Knowledge.data.nutrition-foods.json")!;
        using var reader = new StreamReader(stream);
        return NutritionKnowledge.FromJson(JsonSerializer.Serialize(new { source = "test", foods }), reader.ReadToEnd());
    }

    [GeneratedRegex("^[A-Z][0-9A-Z]{6}$")]
    private static partial Regex BlsCode();
}
