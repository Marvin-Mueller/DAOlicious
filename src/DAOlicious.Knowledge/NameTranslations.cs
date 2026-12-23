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

    private static readonly Lazy<NameTranslations> EmbeddedNames = new(() => new NameTranslations());

    /// <summary>The embedded names.json, parsed once.</summary>
    public static NameTranslations Embedded => EmbeddedNames.Value;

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

    /// <summary>True when names.json lists exactly this German text.</summary>
    public bool Knows(string germanText) => _names.TryGetValue(germanText, out var names) && names.Count > 0;

    /// <summary>Number of German texts with translations.</summary>
    public int Count => _names.Count;

    /// <summary>
    /// Translations of a German display text, or null when none are known
    /// (the app then shows the German text).
    /// </summary>
    public IReadOnlyDictionary<string, string>? For(string? germanText) =>
        germanText is not null && _names.TryGetValue(germanText.Trim(), out var names) && names.Count > 0
            ? names
            : EitherOr(germanText);

    /// <summary>Whether the German text itself has an entry, ignoring case.</summary>
    public bool IsKnown(string german) => _names.Keys.Any(k => string.Equals(k, german, StringComparison.OrdinalIgnoreCase));

    /// <summary>The German texts whose translation into <paramref name="language"/> is <paramref name="text"/>, ignoring case, in a fixed order.</summary>
    public IReadOnlyList<string> GermanFor(string text, string language) =>
        [.. _names
            .Where(n => n.Value.TryGetValue(language, out var name) && string.Equals(name, text, StringComparison.OrdinalIgnoreCase))
            .Select(n => n.Key)
            .Order(StringComparer.Ordinal)];

    /// <summary>
    /// "Zitrone oder Limette" (an either-or line, <see cref="KnowledgeBase.EitherOrNote"/>): the
    /// parts' translations joined with the language's "or", for every language that knows all parts.
    /// </summary>
    private FrozenDictionary<string, string>? EitherOr(string? germanText)
    {
        var parts = germanText?.Split(" oder ", StringSplitOptions.TrimEntries) ?? [];
        if (parts.Length < 2 || parts.Any(p => !_names.ContainsKey(p)))
        {
            return null;
        }

        var joined = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (language, or) in Or)
        {
            // A Swiss term is a variant of the German text: a part without one stays German.
            var swiss = language == "de-CH";
            var words = parts.Select(p => _names[p].GetValueOrDefault(language) ?? (swiss ? p : null)).ToList();
            if (words.TrueForAll(w => w is not null) && (!swiss || parts.Any(p => _names[p].ContainsKey(language))))
            {
                joined[language] = string.Join(or, words);
            }
        }

        return joined.Count > 0 ? joined.ToFrozenDictionary(StringComparer.Ordinal) : null;
    }

    private static readonly FrozenDictionary<string, string> Or = new Dictionary<string, string>
    {
        ["en"] = " or ",
        ["es"] = " o ",
        ["de-CH"] = " oder ",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private static string ReadEmbedded()
    {
        const string resourceName = "DAOlicious.Knowledge.data.names.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
