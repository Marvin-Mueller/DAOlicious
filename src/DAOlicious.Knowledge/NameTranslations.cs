using System.Collections.Frozen;
using System.Reflection;
using System.Text.Json;

namespace DAOlicious.Knowledge;

/// <summary>
/// Knowledge-base names in other languages (data/names.json): German display text →
/// { language code → text }. Used by ingest only, which copies the translations into
/// flags_json; the runtime never looks anything up here (ADR 0001, ADR 0008).
/// </summary>
public sealed class NameTranslations
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private readonly FrozenDictionary<string, FrozenDictionary<string, string>> _names;

    /// <summary>Loads the embedded names.json.</summary>
    public NameTranslations()
        : this(ReadEmbedded())
    {
    }

    /// <summary>Parses the given names.json content (tests).</summary>
    public NameTranslations(string json)
    {
        var raw = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(json, JsonOptions)
            ?? throw new InvalidOperationException("names.json could not be deserialised.");
        _names = raw.ToFrozenDictionary(
            kv => kv.Key,
            kv => kv.Value
                .Where(v => !string.IsNullOrWhiteSpace(v.Value))
                .ToFrozenDictionary(v => v.Key, v => v.Value.Trim(), StringComparer.Ordinal),
            StringComparer.Ordinal);
    }

    /// <summary>Number of German texts with translations.</summary>
    public int Count => _names.Count;

    /// <summary>
    /// Translations of a German display text, or null when none are known
    /// (the app then shows the German text).
    /// </summary>
    public IReadOnlyDictionary<string, string>? For(string? germanText) =>
        germanText is not null && _names.TryGetValue(germanText.Trim(), out var names) && names.Count > 0
            ? names
            : null;

    private static string ReadEmbedded()
    {
        const string resourceName = "DAOlicious.Knowledge.data.names.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
