using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>
/// Golden set "recipe → expected traffic light" over the whole path a real recipe takes:
/// ingest (<see cref="IngestProcessor"/> with the shipped knowledge base) → flags_json with
/// the CLI's serializer → the runtime's read models → <see cref="RecipeEvaluation"/> per
/// audience. A change anywhere on that path that moves a verdict shows up here as a diff.
/// Histamine comes from the demo excerpt, so the set is identical in public CI and in
/// sessions that have the full SIGHI list. Recipes with their source (title, lines,
/// instructions) are also checked against the Python ingest (ingest/tests/test_golden_verdicts.py),
/// so for them the set covers recipe text → parsed lines → flags → traffic light.
/// Besides the named audiences, every recipe is rated for every single avoided trait
/// (<c>avoid</c>: only the traits that do not leave the recipe green).
/// </summary>
public sealed class VerdictGoldenTests
{
    private const string UpdateVariable = "DAO_UPDATE_GOLDEN";

    /// <summary>The CLI's options (Program.cs): what ingest really writes into flags_json.</summary>
    private static readonly JsonSerializerOptions CliOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonSerializerOptions GoldenOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The audiences every recipe is rated for. Names are the keys in the golden file.</summary>
    internal static readonly (string Name, IntoleranceSettings[] Audience)[] Audiences =
    [
        ("default", [IntoleranceSettings.Default]),
        ("histamine", [new(HistamineActive: true, LactoseActive: false, AssumeFresh: true)]),
        ("histamine-not-fresh", [new(HistamineActive: true, LactoseActive: false, AssumeFresh: false)]),
        ("histamine-avoid-only", [new(HistamineActive: true, LactoseActive: false, AssumeFresh: true, AvoidUncertainHistamine: false)]),
        ("lactose", [new(HistamineActive: false, LactoseActive: true, AssumeFresh: true)]),
        ("lactose-strict", [new(HistamineActive: false, LactoseActive: true, AssumeFresh: true, AvoidLowLactose: true)]),
        ("vegetarian", [new(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Diet: Diet.Vegetarian)]),
        ("vegan", [new(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Diet: Diet.Vegan)]),
        ("gluten", [new(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Avoid: FoodTraits.Gluten)]),
        ("default+vegan", [IntoleranceSettings.Default, new(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Diet: Diet.Vegan)]),
        ("fructans-small-fine", [new(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Avoid: FoodTraits.Fructans) { SmallAmountsFine = FoodTraits.Fructans }]),
        ("own-experience", [new(HistamineActive: true, LactoseActive: true, AssumeFresh: true) { Tolerated = ["tomate", "crème fraîche"], NotTolerated = ["zwiebel"] }]),
        ("household", [
            IntoleranceSettings.Default,
            new(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Avoid: FoodTraits.Gluten),
            new(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Diet: Diet.Vegetarian, Avoid: FoodTraits.Peanut | FoodTraits.TreeNuts),
        ]),
    ];

    /// <summary>Every single trait a person can avoid; the key in the golden file's <c>avoid</c> object.</summary>
    internal static readonly FoodTraits[] Traits = [.. Enum.GetValues<FoodTraits>().Where(t => t != FoodTraits.None)];

    private static readonly KnowledgeBase Knowledge = DemoKnowledge();

    /// <summary>As in the CLI (Program.cs): with the dose data, so "small amounts are fine" is real.</summary>
    private static readonly IngestProcessor Processor = new(Knowledge, Knowledge, doses: TraitDoseRepository.LoadEmbedded());

    private static string GoldenPath(string directory) => Path.Combine(directory, "Golden", "verdicts-golden.json");

    [Fact]
    public void EveryRecipe_GetsItsExpectedVerdict_ForEveryAudience()
    {
        var golden = JsonNode.Parse(File.ReadAllText(GoldenPath(AppContext.BaseDirectory)))!;
        var recipes = golden["recipes"]!.AsArray();
        Assert.NotEmpty(recipes);

        var differences = new List<string>();
        foreach (var recipe in recipes)
        {
            var id = recipe!["id"]!.GetValue<string>();
            var (actual, avoid) = Rate(Input(recipe));

            differences.AddRange(Compare(id, "", recipe["expected"]?.AsObject(), actual, missing: "(missing)"));
            differences.AddRange(Compare(id, "avoid ", recipe["avoid"]?.AsObject(), avoid, missing: "Green"));

            recipe["expected"] = ToJson(actual);
            recipe["avoid"] = ToJson(avoid);
        }

        if (differences.Count > 0 && Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            File.WriteAllText(GoldenPath(SourceDirectory()), golden.ToJsonString(GoldenOptions) + "\n");
            return;
        }

        Assert.True(differences.Count == 0,
            $"{differences.Count} verdict(s) differ from the golden set. Check each by hand; if the new value is right, run with {UpdateVariable}=1.\n"
            + string.Join('\n', differences));
    }

    [Fact]
    public void StoredDefaultVerdict_MatchesTheRuntimeVerdictForDefaultSettings()
    {
        // The verdict column (index, legacy readers) and the runtime path must never disagree.
        var golden = JsonNode.Parse(File.ReadAllText(GoldenPath(AppContext.BaseDirectory)))!;
        foreach (var recipe in golden["recipes"]!.AsArray())
        {
            var output = Processor.Process(Input(recipe!));
            var runtime = RecipeEvaluation.Evaluate(RuntimeFlags(output), [IntoleranceSettings.Default]);

            Assert.Equal((Verdict)output.Verdict, runtime.Verdict);
            Assert.Equal(output.HasUnfixableCore, runtime.HasUnfixableCore);
        }
    }

    [Fact]
    public void GoldenSet_CoversEveryVerdict()
    {
        // A golden set that only ever expects green would protect nothing.
        var text = File.ReadAllText(GoldenPath(AppContext.BaseDirectory));
        foreach (var verdict in Enum.GetNames<Verdict>())
        {
            Assert.Contains($"\"{verdict}", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void GoldenSet_CoversEveryTrait()
    {
        // Every trait a person can avoid must change at least one golden recipe, or a broken
        // trait (lost from the knowledge base, the flags or the rule) would pass unnoticed.
        var golden = JsonNode.Parse(File.ReadAllText(GoldenPath(AppContext.BaseDirectory)))!;
        var covered = golden["recipes"]!.AsArray()
            .SelectMany(r => r!["avoid"]?.AsObject().Select(a => a.Key) ?? [])
            .ToHashSet(StringComparer.Ordinal);

        var uncovered = Traits.Select(t => t.ToString()).Where(t => !covered.Contains(t)).ToList();
        Assert.True(uncovered.Count == 0, $"No golden recipe is changed by: {string.Join(", ", uncovered)}");
    }

    private static RecipeInputDto Input(JsonNode recipe) => new(
        recipe["id"]!.GetValue<string>(),
        recipe["title"]?.GetValue<string>() ?? "Golden",
        "https://example.org/golden",
        recipe["ingredients"]!.Deserialize<List<IngredientInputDto>>(CliOptions)!,
        Servings: recipe["servings"]?.GetValue<int>());

    /// <summary>One line per audience or trait whose value differs from the golden file.</summary>
    private static IEnumerable<string> Compare(
        string id, string prefix, JsonObject? expected, Dictionary<string, string> actual, string missing)
    {
        expected ??= [];
        foreach (var (key, value) in actual)
        {
            var want = expected[key]?.GetValue<string>();
            if (want != value)
            {
                yield return $"{id} / {prefix}{key}: expected '{want ?? missing}', got '{value}'";
            }
        }

        foreach (var key in expected.Select(e => e.Key).Where(k => !actual.ContainsKey(k)))
        {
            yield return $"{id} / {prefix}{key}: expected '{expected[key]}', got '{missing}'";
        }
    }

    private static JsonObject ToJson(Dictionary<string, string> values) =>
        new(values.Select(v => KeyValuePair.Create(v.Key, (JsonNode?)v.Value)));

    /// <summary>
    /// Verdict per audience with its reasons, e.g. "Yellow: Sahne → Laktosefreie Sahne, Butter (omit)";
    /// "check label" is a substitute that is the same product without the trait. Then the same
    /// for a person who avoids just one trait, only where that leaves the recipe not green.
    /// </summary>
    private static (Dictionary<string, string> Audiences, Dictionary<string, string> Avoid) Rate(RecipeInputDto input)
    {
        var flags = RuntimeFlags(Processor.Process(input));

        var avoid = new Dictionary<string, string>();
        foreach (var trait in Traits)
        {
            var value = Describe(flags, [new(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Avoid: trait)]);
            // Lines no list knows count alike for every avoided trait: the named audiences show them.
            if (value != nameof(Verdict.Green) && !value.StartsWith(Uncertain, StringComparison.Ordinal))
            {
                avoid[trait.ToString()] = value;
            }
        }

        return (Audiences.ToDictionary(a => a.Name, a => Describe(flags, a.Audience)), avoid);
    }

    private static string Describe(FlaggedIngredientDto[] flags, IntoleranceSettings[] audience)
    {
        var (verdict, _, relevant, uncertain) = RecipeEvaluation.Evaluate(flags, audience);
        if (uncertain)
        {
            var gaps = flags.Where(f => f.Gap is not null && KnowledgeGapRule.CountsForAny(RecipeEvaluation.ToDomain(f), audience));
            return $"{Uncertain}: {string.Join(", ", gaps.Select(f => f.DisplayName).Distinct(StringComparer.Ordinal))}";
        }

        return relevant.Count == 0 ? verdict.ToString() : $"{verdict}: {string.Join(", ", relevant.Select(Reason))}";
    }

    /// <summary>Yellow only because of lines no list knows (ADR 0074), with their names.</summary>
    private const string Uncertain = "Yellow (uncertain)";

    private static string Reason(FlaggedIngredientDto flag) => flag.SuggestedSubstitution switch
    {
        { LabelCheck: true } => $"{flag.DisplayName} (check label)",
        { } substitute => $"{flag.DisplayName} → {substitute.ToDisplay}",
        null when flag.Role.Equals("defining", StringComparison.OrdinalIgnoreCase) => $"{flag.DisplayName} (no substitute)",
        null => $"{flag.DisplayName} (omit)",
    };

    /// <summary>
    /// The flags as the runtime's read models (<see cref="FlaggedIngredientDto"/>) after the
    /// round trip through flags_json: a renamed or dropped field shows up as a changed verdict.
    /// </summary>
    private static FlaggedIngredientDto[] RuntimeFlags(RecipeOutputDto output) =>
        JsonSerializer.Deserialize<FlaggedIngredientDto[]>(JsonSerializer.Serialize(output.Flags, CliOptions), CliOptions)!;

    internal static KnowledgeBase DemoKnowledge()
    {
        var root = RepoRoot(AppContext.BaseDirectory);
        return KnowledgeBase.Create(SighiProfileRepository.LoadFromFiles(
            Path.Combine(root, "data", "sighi-demo.json"),
            Path.Combine(root, "src", "DAOlicious.Knowledge", "data", "lactose.json")));
    }

    private static string SourceDirectory() =>
        Path.Combine(RepoRoot(AppContext.BaseDirectory), "tests", "DAOlicious.Ingest.Cli.Tests");

    private static string RepoRoot(string start)
    {
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DAOlicious.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Repository root (DAOlicious.slnx) not found.");
    }
}
