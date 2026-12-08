using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Domain;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

// ---------------------------------------------------------------------------
// DAOlicious.Ingest.Cli — Entry point
//
// Reads a JSON object OR JSON array of recipes from stdin,
// scores them via RecipeScorer and writes the enriched JSON to stdout.
//
// Arguments:
//   --sighi-cache <path>   Path to sighi-cache.json
//                          (Default: {repoRoot}/data/sighi-cache.json via LoadFromDefaultPaths)
// ---------------------------------------------------------------------------

// Parse --sighi-cache argument
string? sighiCachePath = null;
for (int i = 0; i < args.Length - 1; i++)
{
    if (args[i] == "--sighi-cache")
    {
        sighiCachePath = args[i + 1];
        break;
    }
}

// Load knowledge base
var sighi = sighiCachePath is not null
    ? LoadProfilesWithCustomSighi(sighiCachePath)
    : SighiProfileRepository.LoadFromDefaultPaths();

// Histamine (SIGHI), lactose, food traits and substitutions in one knowledge base (ADR 0007).
var knowledge = KnowledgeBase.Create(sighi);
var names = new NameTranslations();
// Nutrition (ADR 0031): --nutrition-table, else data/nutrition-cache.json; without a table no
// nutrition is stored (the demo excerpt is only used when its path is passed).
var nutritionTable = NutritionKnowledge.Load(ArgValue(args, "--nutrition-table"), RepoRoot());
var nutrition = nutritionTable is null ? null : new NutritionCalculator(nutritionTable);
var processor = new IngestProcessor(knowledge, knowledge, names.For, nutrition);

// JSON serialiser options
// UnsafeRelaxedJsonEscaping: emit Unicode characters (umlauts) as-is instead of \uXXXX escaping.
// Improves readability and matches the Python JSON contract.
var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    PropertyNameCaseInsensitive = true,
    WriteIndented = false,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
};

// Read stdin
var stdinText = Console.In.ReadToEnd().Trim();

if (string.IsNullOrWhiteSpace(stdinText))
{
    Console.Error.WriteLine("No input on stdin.");
    return 1;
}

try
{
    // Determine whether input is an array or object
    var node = JsonNode.Parse(stdinText)
        ?? throw new InvalidOperationException("Invalid JSON on stdin.");

    if (node is JsonArray)
    {
        // Array mode: array in → array out
        var inputs = JsonSerializer.Deserialize<List<RecipeInputDto>>(stdinText, jsonOptions)
            ?? throw new InvalidOperationException("JSON array could not be deserialised.");

        var outputs = inputs.ConvertAll(processor.Process);
        Console.WriteLine(JsonSerializer.Serialize(outputs, jsonOptions));
    }
    else
    {
        // Single object
        var input = JsonSerializer.Deserialize<RecipeInputDto>(stdinText, jsonOptions)
            ?? throw new InvalidOperationException("JSON object could not be deserialised.");

        var output = processor.Process(input);
        Console.WriteLine(JsonSerializer.Serialize(output, jsonOptions));
    }

    return 0;
}
catch (InvalidOperationException ex)
{
    Console.Error.WriteLine($"Error processing input: {ex.Message}");
    return 1;
}
catch (JsonException ex)
{
    Console.Error.WriteLine($"Error processing input: {ex.Message}");
    return 1;
}

// ---------------------------------------------------------------------------
// Helper: load SighiProfileRepository with a custom sighi-cache path
// and the embedded lactose.json.
// Encapsulates the loading mechanism cleanly — lactose.json is always EmbeddedResource.
// ---------------------------------------------------------------------------
static SighiProfileRepository LoadProfilesWithCustomSighi(string sighiPath)
{
    var sighiJson = File.ReadAllText(sighiPath);
    var lactoseJson = LoadEmbeddedLactoseJson();
    return SighiProfileRepository.LoadFromJsonStrings(sighiJson, lactoseJson);
}

static string LoadEmbeddedLactoseJson()
{
    var assembly = typeof(SighiProfileRepository).Assembly;
    const string resourceName = "DAOlicious.Knowledge.data.lactose.json";

    using var stream = assembly.GetManifestResourceStream(resourceName)
        ?? throw new InvalidOperationException(
            $"Embedded resource '{resourceName}' not found.");

    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
}

// Value after a named argument, or null.
static string? ArgValue(string[] arguments, string name)
{
    for (var i = 0; i < arguments.Length - 1; i++)
    {
        if (arguments[i] == name)
        {
            return arguments[i + 1];
        }
    }

    return null;
}

// Repository root (the folder with data/recipes-db-contract.json) above the CLI, or null
// when the CLI runs elsewhere (the demo excerpt is used then).
static string? RepoRoot()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
        if (File.Exists(Path.Combine(dir.FullName, "data", "recipes-db-contract.json")))
        {
            return dir.FullName;
        }
    }

    return null;
}
