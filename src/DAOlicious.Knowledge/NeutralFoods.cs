using System.Reflection;
using System.Text.Json;

namespace DAOlicious.Knowledge;

/// <summary>
/// Checked foods that carry nothing to rate (neutral.json, ADR 0070): known on every axis, so
/// never a knowledge gap. The same file lists recipe lines that are not eaten at all
/// (skewers, baking paper, kitchen twine), which carry nothing to rate either. Ingest only.
/// </summary>
public sealed class NeutralFoods
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private static readonly Lazy<NeutralFoods> EmbeddedFoods = new(LoadEmbedded);

    /// <summary>Endings a non-food stem may take in a recipe line: plural, diminutive, Swiss "-li".</summary>
    private static readonly string[] NonFoodEndings = ["", "e", "en", "n", "s", "chen", "li"];

    private readonly HashSet<string> _names;
    private readonly HashSet<string> _nonFood;

    private NeutralFoods(IEnumerable<string> names, IEnumerable<string> nonFood)
    {
        _names = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        _nonFood = new HashSet<string>(nonFood.Select(Fold), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The embedded list.</summary>
    public static NeutralFoods Embedded => EmbeddedFoods.Value;

    /// <summary>Number of entries.</summary>
    public int Count => _names.Count;

    /// <summary>The checked names, for consistency checks against the other lists.</summary>
    public IReadOnlyCollection<string> Names => _names;

    /// <summary>The stems of the non-food lines, for consistency checks against the other lists.</summary>
    public IReadOnlyCollection<string> NonFoodStems => _nonFood;

    /// <summary>
    /// Whether the canonical name carries nothing to rate: a checked neutral food (exact name,
    /// case ignored) or a line that is not eaten (<see cref="IsNonFood"/>).
    /// </summary>
    public bool Contains(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return _names.Contains(canonicalName.Trim()) || IsNonFood(canonicalName);
    }

    /// <summary>
    /// Whether the line is a kitchen aid that is not eaten ("8 Holzspiesschen", "1 Bogen
    /// Backpapier"): the last word of the name is a listed stem with a plural or diminutive
    /// ending, "ß" read as "ss". Compounds count only when listed, so "Schaschlikspiesse",
    /// which may be bought ready with meat, stays a food.
    /// </summary>
    public bool IsNonFood(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var words = Fold(canonicalName).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return false;
        }

        var last = words[^1];
        return NonFoodEndings.Any(e => last.Length > e.Length
            && last.EndsWith(e, StringComparison.Ordinal)
            && _nonFood.Contains(last[..^e.Length]));
    }

    private static string Fold(string name) => name.Trim().Replace("ß", "ss", StringComparison.Ordinal);

    /// <summary>Parses neutral.json; fail-fast on an entry without name or reason.</summary>
    public static NeutralFoods LoadFromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<FileRaw>(json, JsonOptions)
            ?? throw new InvalidOperationException("neutral.json could not be deserialised.");
        var foods = raw.Foods ?? [];
        var nonFood = raw.NonFood ?? [];
        return foods.Concat(nonFood).FirstOrDefault(f => string.IsNullOrWhiteSpace(f.Name) || string.IsNullOrWhiteSpace(f.Reason)) is { } bad
            ? throw new InvalidOperationException($"Neutral entry without name or reason: '{bad.Name}'.")
            : new NeutralFoods(foods.Select(f => f.Name!.Trim()), nonFood.Select(f => f.Name!));
    }

    private static NeutralFoods LoadEmbedded()
    {
        const string resourceName = "DAOlicious.Knowledge.data.neutral.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    private sealed record FileRaw(IReadOnlyList<FoodRaw>? Foods, IReadOnlyList<FoodRaw>? NonFood);

    private sealed record FoodRaw(string? Name, string? Reason);
}
