using System.Reflection;
using System.Text.Json;

namespace DAOlicious.Knowledge;

/// <summary>
/// Checked foods that carry nothing to rate (neutral.json, ADR 0070): known on every axis, so
/// never a knowledge gap. Ingest only.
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

    private readonly HashSet<string> _names;

    private NeutralFoods(IEnumerable<string> names)
    {
        _names = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The embedded list.</summary>
    public static NeutralFoods Embedded => EmbeddedFoods.Value;

    /// <summary>Number of entries.</summary>
    public int Count => _names.Count;

    /// <summary>The checked names, for consistency checks against the other lists.</summary>
    public IReadOnlyCollection<string> Names => _names;

    /// <summary>Whether the canonical name is a checked neutral food (exact name, case ignored).</summary>
    public bool Contains(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return _names.Contains(canonicalName.Trim());
    }

    /// <summary>Parses neutral.json; fail-fast on an entry without name or reason.</summary>
    public static NeutralFoods LoadFromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<FileRaw>(json, JsonOptions)
            ?? throw new InvalidOperationException("neutral.json could not be deserialised.");
        var foods = raw.Foods ?? [];
        return foods.FirstOrDefault(f => string.IsNullOrWhiteSpace(f.Name) || string.IsNullOrWhiteSpace(f.Reason)) is { } bad
            ? throw new InvalidOperationException($"Neutral food without name or reason: '{bad.Name}'.")
            : new NeutralFoods(foods.Select(f => f.Name!.Trim()));
    }

    private static NeutralFoods LoadEmbedded()
    {
        const string resourceName = "DAOlicious.Knowledge.data.neutral.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    private sealed record FileRaw(IReadOnlyList<FoodRaw>? Foods);

    private sealed record FoodRaw(string? Name, string? Reason);
}
