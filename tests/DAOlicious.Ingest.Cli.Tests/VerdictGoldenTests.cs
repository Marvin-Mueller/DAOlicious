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
/// sessions that have the full SIGHI list.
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
    ];

    private static readonly KnowledgeBase Knowledge = DemoKnowledge();

    private static readonly IngestProcessor Processor = new(Knowledge, Knowledge);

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
            var actual = Rate(id, recipe["ingredients"]!.Deserialize<List<IngredientInputDto>>(CliOptions)!);
            var expected = recipe["expected"]!.AsObject();

            foreach (var (audience, value) in actual)
            {
                var want = expected[audience]?.GetValue<string>();
                if (want != value)
                {
                    differences.Add($"{id} / {audience}: expected '{want ?? "(missing)"}', got '{value}'");
                }
            }

            differences.AddRange(expected
                .Where(e => !actual.ContainsKey(e.Key))
                .Select(e => $"{id} / {e.Key}: unknown audience in the golden file"));

            recipe["expected"] = new JsonObject(actual.Select(a => KeyValuePair.Create(a.Key, (JsonNode?)a.Value)));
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
            var input = new RecipeInputDto(recipe!["id"]!.GetValue<string>(), "Golden", "https://example.org/golden",
                recipe["ingredients"]!.Deserialize<List<IngredientInputDto>>(CliOptions)!);
            var output = Processor.Process(input);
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

    /// <summary>
    /// Verdict per audience with its reasons, e.g. "Yellow: Sahne → Laktosefreie Sahne, Butter (omit)";
    /// "check label" is a substitute that is the same product without the trait.
    /// </summary>
    private static Dictionary<string, string> Rate(string id, List<IngredientInputDto> ingredients)
    {
        var output = Processor.Process(new RecipeInputDto(id, "Golden", "https://example.org/golden", ingredients));
        var flags = RuntimeFlags(output);

        return Audiences.ToDictionary(a => a.Name, a =>
        {
            var (verdict, _, relevant) = RecipeEvaluation.Evaluate(flags, a.Audience);
            var reasons = relevant.Select(Reason);
            return relevant.Count == 0 ? verdict.ToString() : $"{verdict}: {string.Join(", ", reasons)}";
        });
    }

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

    private static KnowledgeBase DemoKnowledge()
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
