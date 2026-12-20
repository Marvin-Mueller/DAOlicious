using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;
using Xunit.Abstractions;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>
/// Gold set for accuracy (docs/knowledge-base/accuracy-audits.md, "Gold set"): hand-checked
/// recipes, each line with its canonical name, structural role and the flags a careful person
/// expects. The real ingest (<see cref="IngestProcessor"/> with the shipped knowledge base)
/// flags every line; the test counts per judged flag how many expected flags it found (recall)
/// and how many of its flags were expected (precision), and how many recipes it rates Green for
/// a person who avoids a flag the recipe really has (a false green).
/// It fails on any false green and when a flag's precision or recall drops below the stored
/// baseline (<c>accuracy-baseline.json</c>). Histamine is judged only on the lines the demo
/// excerpt knows, so the set is identical in public CI and with the full SIGHI list, and no
/// rating from the private list ever lands in this repository (ADR 0016).
/// </summary>
public sealed class AccuracyGoldTests(ITestOutputHelper output)
{
    private const string UpdateVariable = "DAO_UPDATE_GOLDEN";

    /// <summary>Flag label for any lactose load (low or high) and for a histamine class other than well tolerated.</summary>
    private const string Lactose = "Lactose";

    private const string Histamine = "Histamine";

    /// <summary>
    /// The traits the set judges: the EU allergens, diets, legumes, nightshades and pine nuts,
    /// where sources agree on which food has them. FODMAP groups, salicylates, nickel, pollen
    /// kinds and the single tree nuts depend on amounts or on lists that disagree, so a hand
    /// check would only repeat the knowledge base.
    /// </summary>
    internal static readonly FoodTraits[] JudgedTraits =
    [
        FoodTraits.Gluten, FoodTraits.Crustaceans, FoodTraits.Egg, FoodTraits.Fish, FoodTraits.Peanut,
        FoodTraits.Soy, FoodTraits.Milk, FoodTraits.TreeNuts, FoodTraits.Celery, FoodTraits.Mustard,
        FoodTraits.Sesame, FoodTraits.Sulphites, FoodTraits.Lupin, FoodTraits.Molluscs, FoodTraits.Meat,
        FoodTraits.Pork, FoodTraits.MammalMeat, FoodTraits.Honey, FoodTraits.Alcohol, FoodTraits.Legumes,
        FoodTraits.Nightshades, FoodTraits.PineNuts,
    ];

    private static readonly string[] Labels = [.. JudgedTraits.Select(t => t.ToString()), Lactose, Histamine];

    private static readonly JsonSerializerOptions CliOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private static readonly KnowledgeBase Knowledge = VerdictGoldenTests.DemoKnowledge();

    private static readonly IngestProcessor Processor = new(Knowledge, Knowledge, doses: TraitDoseRepository.LoadEmbedded());

    /// <summary>Canonical names the demo excerpt rates for histamine: the only lines histamine is judged on.</summary>
    private static readonly HashSet<string> DemoHistamineNames = DemoNames();

    [Fact]
    public void GoldSet_HasNoFalseGreen_AndNoFlagBelowItsBaseline()
    {
        var recipes = GoldRecipes();
        var score = Measure(recipes);
        output.WriteLine(score.Report());

        var baselinePath = BaselinePath(AppContext.BaseDirectory);
        var baseline = JsonNode.Parse(File.ReadAllText(baselinePath))!.AsObject();
        var drops = score.DropsBelow(baseline);

        if (drops.Count > 0 && Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            File.WriteAllText(BaselinePath(SourceDirectory()), score.Baseline().ToJsonString(Indented) + "\n");
            drops = [];
        }

        Assert.True(score.FalseGreens.Count == 0,
            $"{score.FalseGreens.Count} false green(s): the knowledge base misses a flag the recipe really has.\n"
            + string.Join('\n', score.FalseGreens) + "\n\n" + score.Report());
        Assert.True(drops.Count == 0,
            $"Accuracy dropped below the baseline. If the new value is right (a fixed expectation), run with {UpdateVariable}=1.\n"
            + string.Join('\n', drops) + "\n\n" + score.Report());
    }

    [Fact]
    public void Baseline_IsUpToDate_SoAnImprovementIsKept()
    {
        // A better knowledge base raises the bar: the stored baseline must not lag behind,
        // or a later change could quietly lose the gain.
        var score = Measure(GoldRecipes());
        var baseline = JsonNode.Parse(File.ReadAllText(BaselinePath(AppContext.BaseDirectory)))!.AsObject();
        var stored = baseline.ToJsonString();
        var current = score.Baseline().ToJsonString();
        if (stored != current && Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            File.WriteAllText(BaselinePath(SourceDirectory()), score.Baseline().ToJsonString(Indented) + "\n");
            return;
        }

        Assert.True(stored == current,
            $"accuracy-baseline.json is out of date. Run with {UpdateVariable}=1 and commit it.\nstored:  {stored}\ncurrent: {current}");
    }

    [Fact]
    public void GoldSet_IsLargeAndJudgesEveryFlag()
    {
        var recipes = GoldRecipes();
        Assert.True(recipes.Count >= 200, $"The gold set has {recipes.Count} recipes; it should keep at least 200.");
        Assert.Equal(recipes.Count, recipes.Select(r => r.Id).Distinct(StringComparer.Ordinal).Count());

        var expected = recipes.SelectMany(r => r.Lines).SelectMany(l => l.Expected).ToHashSet(StringComparer.Ordinal);
        var missing = Labels.Where(l => !expected.Contains(l)).ToList();
        Assert.True(missing.Count == 0, $"No gold line expects: {string.Join(", ", missing)}");

        foreach (var recipe in recipes)
        {
            Assert.True(recipe.Lines.Select(l => l.Name).Distinct(StringComparer.Ordinal).Count() == recipe.Lines.Count,
                $"{recipe.Id}: every canonical name once per recipe (flags are matched by name)");
        }
    }

    // ------------------------------------------------------------------ scoring

    private static Score Measure(IReadOnlyList<GoldRecipe> recipes)
    {
        var score = new Score();
        foreach (var recipe in recipes)
        {
            var flags = RuntimeFlags(Processor.Process(Input(recipe)));
            var byName = flags.Where(f => f.CanonicalName is not null)
                .GroupBy(f => f.CanonicalName!, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

            foreach (var line in recipe.Lines)
            {
                var actual = byName.TryGetValue(line.Name, out var flag) ? Actual(flag) : [];
                foreach (var label in Labels)
                {
                    if (label == Histamine && !DemoHistamineNames.Contains(line.Name))
                    {
                        continue;
                    }

                    score.Count(recipe.Id, line.Name, label, line.Expected.Contains(label), actual.Contains(label));
                }
            }

            foreach (var label in Labels)
            {
                var has = recipe.Lines.Any(l => l.Expected.Contains(label)
                    && (label != Histamine || DemoHistamineNames.Contains(l.Name)));
                if (has && RecipeEvaluation.Evaluate(flags, [Avoiding(label)]).Verdict == Verdict.Green)
                {
                    score.FalseGreens.Add($"{recipe.Id}: Green for a person who avoids {label}");
                }
            }
        }

        return score;
    }

    /// <summary>The judged labels a flag carries; a member trait also counts for its family.</summary>
    private static HashSet<string> Actual(FlaggedIngredientDto flag)
    {
        var traits = FoodTraits.None;
        foreach (var name in (flag.Contains ?? []).Concat(flag.MayContain ?? []))
        {
            if (Enum.TryParse<FoodTraits>(name, out var trait))
            {
                traits |= trait;
            }
        }

        var labels = JudgedTraits.Where(t => (Families(traits) & t) != FoodTraits.None)
            .Select(t => t.ToString())
            .ToHashSet(StringComparer.Ordinal);
        if (!flag.Lactose.Equals(nameof(LactoseLoad.None), StringComparison.Ordinal))
        {
            _ = labels.Add(Lactose);
        }

        if (!flag.HistamineClass.Equals(nameof(ToleranceClass.WellTolerated), StringComparison.Ordinal))
        {
            _ = labels.Add(Histamine);
        }

        return labels;
    }

    /// <summary>Single nuts count as nuts, soy, peanut and lupin as legumes, pork as mammal meat and meat.</summary>
    internal static FoodTraits Families(FoodTraits traits)
    {
        if ((traits & TreeNutKinds.All) != FoodTraits.None)
        {
            traits |= FoodTraits.TreeNuts;
        }

        if ((traits & (FoodTraits.Soy | FoodTraits.Peanut | FoodTraits.Lupin)) != FoodTraits.None)
        {
            traits |= FoodTraits.Legumes;
        }

        if (traits.HasFlag(FoodTraits.Pork))
        {
            traits |= FoodTraits.MammalMeat;
        }

        if (traits.HasFlag(FoodTraits.MammalMeat))
        {
            traits |= FoodTraits.Meat;
        }

        return traits;
    }

    /// <summary>One person who avoids just this flag, as strictly as the settings allow.</summary>
    private static IntoleranceSettings Avoiding(string label) => label switch
    {
        Lactose => new(HistamineActive: false, LactoseActive: true, AssumeFresh: true, AvoidLowLactose: true),
        Histamine => new(HistamineActive: true, LactoseActive: false, AssumeFresh: false),
        _ => new(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Avoid: Enum.Parse<FoodTraits>(label)),
    };

    private sealed class Score
    {
        private readonly Dictionary<string, (int Tp, int Fp, int Fn)> _counts = Labels.ToDictionary(l => l, _ => (0, 0, 0), StringComparer.Ordinal);

        private readonly List<string> _misses = [];

        public List<string> FalseGreens { get; } = [];

        public void Count(string recipe, string line, string label, bool expected, bool actual)
        {
            var (tp, fp, fn) = _counts[label];
            _counts[label] = (expected, actual) switch
            {
                (true, true) => (tp + 1, fp, fn),
                (false, true) => (tp, fp + 1, fn),
                (true, false) => (tp, fp, fn + 1),
                _ => (tp, fp, fn),
            };
            if (expected != actual)
            {
                _misses.Add($"{(expected ? "missed" : "extra ")} {label,-12} {recipe} / {line}");
            }
        }

        private static decimal Ratio(int part, int whole) => whole == 0 ? 1m : Math.Round((decimal)part / whole, 3);

        private decimal Precision(string label) => Ratio(_counts[label].Tp, _counts[label].Tp + _counts[label].Fp);

        private decimal Recall(string label) => Ratio(_counts[label].Tp, _counts[label].Tp + _counts[label].Fn);

        public JsonObject Baseline() => new(Labels.Select(l => KeyValuePair.Create(l, (JsonNode?)new JsonObject
        {
            ["precision"] = Precision(l),
            ["recall"] = Recall(l),
        })));

        public List<string> DropsBelow(JsonObject baseline)
        {
            var drops = new List<string>();
            foreach (var label in Labels)
            {
                var stored = baseline[label];
                var precision = stored?["precision"]?.GetValue<decimal>() ?? 0m;
                var recall = stored?["recall"]?.GetValue<decimal>() ?? 0m;
                if (Precision(label) < precision)
                {
                    drops.Add($"{label}: precision {Precision(label)} < baseline {precision}");
                }

                if (Recall(label) < recall)
                {
                    drops.Add($"{label}: recall {Recall(label)} < baseline {recall}");
                }
            }

            return drops;
        }

        public string Report()
        {
            var text = new StringBuilder()
                .AppendLine(CultureInfo.InvariantCulture, $"{"Flag",-12} {"TP",5} {"FP",4} {"FN",4} {"Precision",10} {"Recall",7}");
            foreach (var label in Labels)
            {
                var (tp, fp, fn) = _counts[label];
                _ = text.AppendLine(CultureInfo.InvariantCulture, $"{label,-12} {tp,5} {fp,4} {fn,4} {Precision(label),10:0.000} {Recall(label),7:0.000}");
            }

            _ = text.AppendLine(CultureInfo.InvariantCulture, $"False greens: {FalseGreens.Count}")
                .AppendLine(CultureInfo.InvariantCulture, $"Differences ({_misses.Count}):");
            foreach (var miss in _misses)
            {
                _ = text.AppendLine(miss);
            }

            return text.ToString();
        }
    }

    // ------------------------------------------------------------------ gold file

    private sealed record GoldLine(string Name, string Role, HashSet<string> Expected);

    private sealed record GoldRecipe(string Id, string Title, IReadOnlyList<GoldLine> Lines);

    /// <summary>
    /// Reads <c>accuracy-gold.json</c>. A line is "canonical name|role|Flag,Flag" with the role
    /// d (defining), s (supporting) or g (garnish) and the flags left out when there are none.
    /// </summary>
    private static List<GoldRecipe> GoldRecipes()
    {
        var gold = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Golden", "accuracy-gold.json")))!;
        return [.. gold["recipes"]!.AsArray().Select(r => new GoldRecipe(
            r!["id"]!.GetValue<string>(),
            r["title"]!.GetValue<string>(),
            [.. r["lines"]!.AsArray().Select(l => Line(r["id"]!.GetValue<string>(), l!.GetValue<string>()))]))];
    }

    private static GoldLine Line(string recipe, string text)
    {
        var parts = text.Split('|');
        Assert.True(parts.Length is 2 or 3, $"{recipe}: '{text}' is not 'name|role|flags'");
        var role = parts[1] switch
        {
            "d" => "defining",
            "s" => "supporting",
            "g" => "garnish",
            _ => throw new InvalidOperationException($"{recipe}: unknown role in '{text}'"),
        };
        var named = parts.Length == 3
            ? parts[2].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];
        var traits = FoodTraits.None;
        var expected = new HashSet<string>(StringComparer.Ordinal);
        foreach (var label in named)
        {
            if (label is Lactose or Histamine)
            {
                _ = expected.Add(label);
            }
            else
            {
                Assert.True(Enum.TryParse<FoodTraits>(label, out var trait) && JudgedTraits.Contains(trait),
                    $"{recipe}: '{label}' in '{text}' is no judged flag");
                traits |= trait;
            }
        }

        // The gold file names the most specific trait ("Pork", "Soy"); its families count too.
        expected.UnionWith(JudgedTraits.Where(t => (Families(traits) & t) != FoodTraits.None).Select(t => t.ToString()));
        return new GoldLine(parts[0], role, expected);
    }

    private static RecipeInputDto Input(GoldRecipe recipe) => new(
        recipe.Id,
        recipe.Title,
        "https://example.org/gold",
        [.. recipe.Lines.Select(l => new IngredientInputDto(l.Name, l.Name, null, null, l.Role))]);

    private static FlaggedIngredientDto[] RuntimeFlags(RecipeOutputDto output) =>
        JsonSerializer.Deserialize<FlaggedIngredientDto[]>(JsonSerializer.Serialize(output.Flags, CliOptions), CliOptions)!;

    private static HashSet<string> DemoNames()
    {
        var demo = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "data", "sighi-demo.json")))!.AsArray();
        return demo.Select(e => e!["canonical_name"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
    }

    private static string BaselinePath(string directory) => Path.Combine(directory, "Golden", "accuracy-baseline.json");

    private static string SourceDirectory() => Path.Combine(RepoRoot(), "tests", "DAOlicious.Ingest.Cli.Tests");

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DAOlicious.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Repository root (DAOlicious.slnx) not found.");
    }
}
