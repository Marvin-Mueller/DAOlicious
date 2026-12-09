using System.Globalization;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Golden set for nutrition grams (ADR 0031): real ingredient lines in
/// Golden/nutrition-golden.txt with the food and grams they count as. The parsed amount, unit
/// and canonical name come from the Python parser (nutrition-golden.parsed.tsv, kept in sync by
/// ingest/tests/test_golden_canonical.py), so a drift in amount parsing, the mapping or the unit
/// conversion fails here. Compared exactly, like the trait golden set.
/// </summary>
public sealed class NutritionGoldenTests
{
    private const string Negligible = "negligible";
    private const string NotCounted = "not counted";

    private static readonly NutritionKnowledge Knowledge = NutritionKnowledge.LoadDemo();
    private static readonly NutritionCalculator Calculator = new(Knowledge);

    public static TheoryData<string, string, string, string, string> GoldenLines()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Golden");
        var parsed = File.ReadLines(Path.Combine(dir, "nutrition-golden.parsed.tsv"))
            .Where(l => !l.StartsWith('#', StringComparison.Ordinal))
            .Select(l => l.Split('\t'))
            .ToDictionary(p => p[0], p => p, StringComparer.Ordinal);

        var data = new TheoryData<string, string, string, string, string>();
        foreach (var line in File.ReadLines(Path.Combine(dir, "nutrition-golden.txt")))
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#', StringComparison.Ordinal))
            {
                continue;
            }

            var parts = line.Split("=>", StringSplitOptions.TrimEntries);
            var row = parsed.TryGetValue(parts[0], out var p)
                ? p
                : throw new InvalidOperationException($"'{parts[0]}' missing in nutrition-golden.parsed.tsv: run DAO_UPDATE_GOLDEN=1 pytest");
            data.Add(parts[0], row[1], row[2], row[3], parts[1]);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(GoldenLines))]
    public void GoldenSet_MatchesExpected(string line, string canonical, string amount, string unit, string expected)
    {
        var input = new NutritionInputLine(
            canonical,
            string.IsNullOrEmpty(amount) ? null : decimal.Parse(amount, CultureInfo.InvariantCulture),
            string.IsNullOrEmpty(unit) ? null : unit);

        Assert.True(expected == Actual(input), $"{line}: expected '{expected}', got '{Actual(input)}'");
    }

    [Fact]
    public void GoldenSet_HasEnoughCases()
    {
        Assert.True(GoldenLines().Count >= 80, "Nutrition golden set should keep at least 80 lines.");
    }

    /// <summary>
    /// Every food the mapping can count has at least one golden line, so a new mapping entry
    /// brings its grams along. "gemuese-gemischt" is only reached through the substitute key
    /// "Gemüse allgemein", never through a recipe line.
    /// </summary>
    [Fact]
    public void GoldenSet_CoversEveryCountedFood()
    {
        var expected = GoldenLines().Select(row => (string)row[4]).ToList();
        var missing = Knowledge.Entries
            .Select(e => e.Food)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Where(food => food != "gemuese-gemischt" && !expected.Any(e => e.StartsWith(food + " ;", StringComparison.Ordinal)))
            .ToList();

        Assert.True(missing.Count == 0, $"Foods without a golden line: {string.Join(", ", missing)}");
    }

    /// <summary>The line's outcome in the golden format.</summary>
    private static string Actual(NutritionInputLine input)
    {
        var result = Calculator.Calculate([input], []);
        if (result.Negligible.Count == 1)
        {
            return Negligible;
        }

        if (result.Lines is [var counted])
        {
            var food = Knowledge.Match(input.CanonicalName)!.Food;
            return $"{food} ; {counted.Grams.ToString("0.#", CultureInfo.InvariantCulture)}";
        }

        return NotCounted;
    }
}
