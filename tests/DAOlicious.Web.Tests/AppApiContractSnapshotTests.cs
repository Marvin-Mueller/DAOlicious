using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using DAOlicious.Data;
using DAOlicious.Web.Api;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Pins the JSON shape of every request and answer of <c>/api/app/v1</c> (
/// ADR 0072): property names, types, nullability and enum names, walked through the
/// contract's own JSON settings down to every nested record. An installed app breaks when
/// this shape changes, so a change here is either a deliberate new contract version or a bug.
/// To accept a deliberate change, copy the <c>.received.txt</c> file the failing test writes
/// over the snapshot.
/// </summary>
public sealed class AppApiContractSnapshotTests
{
    private const string SnapshotFile = "app-api-v1.txt";

    /// <summary>The server's HTTP JSON options as Program.cs sets them up.</summary>
    private static readonly JsonSerializerOptions ServerOptions =
        new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    private static readonly Dictionary<Type, string> Primitives = new()
    {
        [typeof(string)] = "string",
        [typeof(bool)] = "bool",
        [typeof(DateOnly)] = "date",
        [typeof(DateTimeOffset)] = "date-time",
        [typeof(DateTime)] = "date-time",
        [typeof(int)] = "int",
        [typeof(long)] = "int",
        [typeof(short)] = "int",
        [typeof(byte)] = "int",
        [typeof(double)] = "number",
        [typeof(float)] = "number",
        [typeof(decimal)] = "number",
    };

    /// <summary>Everything the app sends or reads, one entry per route body.</summary>
    private static readonly (string Route, Type Type)[] Messages =
    [
        ("POST sign-in (request)", typeof(AppSignInRequest)),
        ("POST sign-in", typeof(AppSignInResponse)),
        ("GET me", typeof(AppMeResponse)),
        ("GET household", typeof(AppHouseholdResponse)),
        ("GET recipes", typeof(AppRecipeListResponse)),
        ("GET recipes/{id}", typeof(RecipeDetail)),
        ("GET stored-recipes", typeof(AppStoredRecipesResponse)),
        ("POST recipes/sync (request)", typeof(AppRecipeSyncRequest)),
        ("POST recipes/sync", typeof(AppRecipeSyncResponse)),
        ("POST products/{barcode}, GET products/{barcode}?job=", typeof(AppProductResponse)),
        ("GET shopping-list", typeof(AppShoppingListResponse)),
        ("POST shopping-list/sync (request)", typeof(AppShoppingSyncRequest)),
        ("GET week-plan", typeof(AppWeekPlanResponse)),
        ("POST week-plan/sync (request)", typeof(AppPlanSyncRequest)),
        ("POST week-plan/sync", typeof(AppPlanSyncResponse)),
        ("GET diary", typeof(AppDiaryResponse)),
        ("POST diary/sync (request)", typeof(AppDiarySyncRequest)),
        ("any error", typeof(ErrorResponse)),
    ];

    [Fact]
    public void TheContractKeepsItsShape()
    {
        var actual = Describe();
        var dir = Path.Combine(RepoRoot(), "tests", "DAOlicious.Web.Tests", "Snapshots");
        var expected = File.ReadAllText(Path.Combine(dir, SnapshotFile)).ReplaceLineEndings("\n");
        if (actual != expected)
        {
            File.WriteAllText(Path.Combine(dir, Path.ChangeExtension(SnapshotFile, ".received.txt")), actual);
        }

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void TheServerAnswersWithTheContractSettings()
    {
        // The server's HTTP JSON options (Program.cs) and the contract's must name things alike.
        var meal = new AppPlanChange(AppPlanChangeKind.Leftovers, "p1", new DateOnly(2026, 12, 11), MealSlot.Dinner, "r1", "alle", Leftovers: true);
        Assert.Equal(JsonSerializer.Serialize(meal, ServerOptions), JsonSerializer.Serialize(meal, AppApiContract.JsonOptions));
        Assert.Equal(AppApiContract.Prefix, AppApi.Prefix);
    }

    private static string Describe()
    {
        var options = AppApiContract.JsonOptions;
        var text = new StringBuilder();
        var described = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var pending = new Queue<Type>();
        foreach (var (route, type) in Messages)
        {
            _ = text.Append(route).Append(" -> ").Append(Name(type, options, pending)).Append('\n');
        }

        while (pending.TryDequeue(out var type))
        {
            var name = Name(type, options, pending: null);
            if (described.ContainsKey(name))
            {
                continue;
            }

            described[name] = Body(type, options, pending);
        }

        foreach (var (name, body) in described)
        {
            _ = text.Append('\n').Append(name).Append(body.Contains('\n', StringComparison.Ordinal) || body.StartsWith("  ", StringComparison.Ordinal) ? "\n" : " = ").Append(body).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>Enum names, or one line per property; an object without properties is <c>{}</c>.</summary>
    private static string Body(Type type, JsonSerializerOptions options, Queue<Type> pending)
    {
        if (type.IsEnum)
        {
            return string.Join(" | ", Enum.GetNames(type).Select(n => JsonSerializer.Serialize(Enum.Parse(type, n), options)));
        }

        // A [JsonIgnore] property stays in the metadata without a getter and a setter.
        var properties = options.GetTypeInfo(type).Properties.Where(p => p.Get is not null || p.Set is not null).ToList();
        return properties.Count == 0
            ? "{}"
            : string.Join("\n", properties
                .OrderBy(p => p.Name, StringComparer.Ordinal)
                .Select(p => $"  {p.Name}: {Name(p.PropertyType, options, pending)}{(p.IsGetNullable && !p.PropertyType.IsValueType ? "?" : string.Empty)}"));
    }

    /// <summary>The JSON name of a type; queues records and enums for their own description.</summary>
    private static string Name(Type type, JsonSerializerOptions options, Queue<Type>? pending)
    {
        if (Nullable.GetUnderlyingType(type) is { } inner)
        {
            return Name(inner, options, pending) + "?";
        }

        if (type.IsEnum)
        {
            pending?.Enqueue(type);
            return type.Name;
        }

        var info = options.GetTypeInfo(type);
        if (info.Kind == JsonTypeInfoKind.Enumerable)
        {
            return Name(info.ElementType!, options, pending) + "[]";
        }

        if (info.Kind == JsonTypeInfoKind.Dictionary)
        {
            return "{" + Name(info.KeyType!, options, pending) + ": " + Name(info.ElementType!, options, pending) + "}";
        }

        if (info.Kind == JsonTypeInfoKind.Object)
        {
            pending?.Enqueue(type);
            return type.Name;
        }

        return Primitives.GetValueOrDefault(type, type.Name);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DAOlicious.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }
}
