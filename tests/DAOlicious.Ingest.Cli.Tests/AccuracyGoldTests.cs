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
/// Every measure runs twice: on the canonical names (the knowledge base alone) and on the lines
/// as a recipe writes them, through the parser's names (so a parsing error counts as a loss too).
/// </summary>
public sealed class AccuracyGoldTests(ITestOutputHelper output)
{
    private const string UpdateVariable = "DAO_UPDATE_GOLDEN";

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
    private static readonly HashSet<string> DemoHistamineNames = GoldSet.DemoHistamineNames();

    /// <summary>What the ingest is given per gold line.</summary>
    public enum LineSource
    {
        /// <summary>The canonical name of the food.</summary>
        Name = 0,

        /// <summary>The written line with the name, amount and unit the parser read from it.</summary>
        Written = 1,
    }

    [Theory]
    [InlineData(LineSource.Name)]
    [InlineData(LineSource.Written)]
    public void GoldSet_HasNoFalseGreen_AndNoFlagBelowItsBaseline(LineSource source)
    {
        var score = Measure(GoldSet.Recipes(), source);
        output.WriteLine(score.Report());

        var baselinePath = BaselinePath(AppContext.BaseDirectory, source);
        var baseline = JsonNode.Parse(File.ReadAllText(baselinePath))!.AsObject();
        var drops = score.DropsBelow(baseline);

        if (drops.Count > 0 && Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            File.WriteAllText(BaselinePath(GoldSet.SourceDirectory(), source), score.Baseline().ToJsonString(Indented) + "\n");
            drops = [];
        }

        Assert.True(score.FalseGreens.Count == 0,
            $"{score.FalseGreens.Count} false green(s): the knowledge base misses a flag the recipe really has.\n"
            + string.Join('\n', score.FalseGreens) + "\n\n" + score.Report());
        Assert.True(drops.Count == 0,
            $"Accuracy dropped below the baseline. If the new value is right (a fixed expectation), run with {UpdateVariable}=1.\n"
            + string.Join('\n', drops) + "\n\n" + score.Report());
    }

    [Theory]
    [InlineData(LineSource.Name)]
    [InlineData(LineSource.Written)]
    public void Baseline_IsUpToDate_SoAnImprovementIsKept(LineSource source)
    {
        // A better knowledge base raises the bar: the stored baseline must not lag behind,
        // or a later change could quietly lose the gain.
        var score = Measure(GoldSet.Recipes(), source);
        var baseline = JsonNode.Parse(File.ReadAllText(BaselinePath(AppContext.BaseDirectory, source)))!.AsObject();
        var stored = baseline.ToJsonString();
        var current = score.Baseline().ToJsonString();
        if (stored != current && Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            File.WriteAllText(BaselinePath(GoldSet.SourceDirectory(), source), score.Baseline().ToJsonString(Indented) + "\n");
            return;
        }

        Assert.True(stored == current,
            $"{BaselineFile(source)} is out of date. Run with {UpdateVariable}=1 and commit it.\nstored:  {stored}\ncurrent: {current}");
    }

    [Fact]
    public void GoldSet_IsLargeAndJudgesEveryFlag()
    {
        var recipes = GoldSet.Recipes();
        Assert.True(recipes.Count >= 200, $"The gold set has {recipes.Count} recipes; it should keep at least 200.");
        Assert.Equal(recipes.Count, recipes.Select(r => r.Id).Distinct(StringComparer.Ordinal).Count());

        var expected = recipes.SelectMany(r => r.Lines).SelectMany(l => l.Expected).ToHashSet(StringComparer.Ordinal);
        var missing = AccuracyLabels.All.Where(l => !expected.Contains(l)).ToList();
        Assert.True(missing.Count == 0, $"No gold line expects: {string.Join(", ", missing)}");

        foreach (var recipe in recipes)
        {
            Assert.True(recipe.Lines.Select(l => l.Name).Distinct(StringComparer.Ordinal).Count() == recipe.Lines.Count,
                $"{recipe.Id}: every canonical name once per recipe (flags are matched by name)");
        }
    }

    // ------------------------------------------------------------------ scoring

    private static AccuracyScore Measure(IReadOnlyList<GoldRecipe> recipes, LineSource source)
    {
        var score = new AccuracyScore();
        foreach (var recipe in recipes)
        {
            var flags = RuntimeFlags(Processor.Process(Input(recipe, source)));
            var byName = flags.Where(f => f.CanonicalName is not null)
                .GroupBy(f => f.CanonicalName!, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

            foreach (var line in recipe.Lines)
            {
                var actual = byName.TryGetValue(NameOf(line, source), out var flag) ? Actual(flag) : [];
                foreach (var label in AccuracyLabels.All)
                {
                    if (label == AccuracyLabels.Histamine && !DemoHistamineNames.Contains(line.Name))
                    {
                        continue;
                    }

                    score.Count(recipe.Id, source == LineSource.Written ? line.Written : line.Name, label, line.Expected.Contains(label), actual.Contains(label));
                }
            }

            foreach (var label in AccuracyLabels.All)
            {
                var has = recipe.Lines.Any(l => l.Expected.Contains(label)
                    && (label != AccuracyLabels.Histamine || DemoHistamineNames.Contains(l.Name)));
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

        var labels = AccuracyLabels.JudgedTraits.Where(t => (AccuracyLabels.Families(traits) & t) != FoodTraits.None)
            .Select(t => t.ToString())
            .ToHashSet(StringComparer.Ordinal);
        if (!flag.Lactose.Equals(nameof(LactoseLoad.None), StringComparison.Ordinal))
        {
            _ = labels.Add(AccuracyLabels.Lactose);
        }

        if (!flag.HistamineClass.Equals(nameof(ToleranceClass.WellTolerated), StringComparison.Ordinal))
        {
            _ = labels.Add(AccuracyLabels.Histamine);
        }

        return labels;
    }

    /// <summary>One person who avoids just this flag, as strictly as the settings allow.</summary>
    private static IntoleranceSettings Avoiding(string label) => label switch
    {
        AccuracyLabels.Lactose => new(HistamineActive: false, LactoseActive: true, AssumeFresh: true, AvoidLowLactose: true),
        AccuracyLabels.Histamine => new(HistamineActive: true, LactoseActive: false, AssumeFresh: false),
        _ => new(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Avoid: Enum.Parse<FoodTraits>(label)),
    };

    private static RecipeInputDto Input(GoldRecipe recipe, LineSource source) => new(
        recipe.Id,
        recipe.Title,
        "https://example.org/gold",
        [.. recipe.Lines.Select(l => source == LineSource.Written
            ? new IngredientInputDto(l.Written, l.Parsed.Name, l.Parsed.Amount, l.Parsed.Unit, l.Role)
            : new IngredientInputDto(l.Name, l.Name, null, null, l.Role))]);

    private static string NameOf(GoldLine line, LineSource source) =>
        source == LineSource.Written ? line.Parsed.Name : line.Name;

    private static FlaggedIngredientDto[] RuntimeFlags(RecipeOutputDto output) =>
        JsonSerializer.Deserialize<FlaggedIngredientDto[]>(JsonSerializer.Serialize(output.Flags, CliOptions), CliOptions)!;

    private static string BaselinePath(string directory, LineSource source) =>
        Path.Combine(directory, "Golden", BaselineFile(source));

    private static string BaselineFile(LineSource source) =>
        source == LineSource.Written ? "accuracy-baseline-written.json" : "accuracy-baseline.json";
}
