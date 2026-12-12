using System.Reflection;
using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>A text in German with its translations (code → text, "de" included).</summary>
public sealed record HardToFindText(IReadOnlyDictionary<string, string> Texts)
{
    /// <summary>The German text.</summary>
    public string German => Texts["de"];

    /// <summary>Everything but German, for the stored <c>*_names</c> maps; null when there is none.</summary>
    public IReadOnlyDictionary<string, string>? Others =>
        Texts.Count > 1 ? Texts.Where(t => t.Key != "de").ToDictionary(t => t.Key, t => t.Value, StringComparer.Ordinal) : null;
}

/// <summary>What to take instead of a hard-to-find ingredient; rated at ingest by its <paramref name="Canonical"/> name.</summary>
public sealed record HardToFindAlternative(HardToFindText Name, string Canonical, SubstitutionQuality Quality, HardToFindText? Note);

/// <summary>A hard-to-find ingredient: what it is, where it is sold, and alternatives, best first.</summary>
public sealed record HardToFindEntry(
    string Key, IReadOnlyList<string> Match, HardToFindText What, HardToFindText? Where, IReadOnlyList<HardToFindAlternative> Alternatives);

/// <summary>
/// Ingredients a usual supermarket rarely has (hard-to-find.json, docs/features/hard-to-find.md).
/// Ingest only: the runtime reads what the ingest stored in <c>finds_json</c>, never this file.
/// </summary>
public sealed class HardToFind
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>Languages every text must have.</summary>
    public static readonly IReadOnlyList<string> Languages = ["de", "en", "es"];

    private HardToFind(IReadOnlyList<HardToFindEntry> entries)
    {
        Entries = entries;
    }

    /// <summary>All entries in file order.</summary>
    public IReadOnlyList<HardToFindEntry> Entries { get; }

    /// <summary>
    /// The entry for a recipe line: the folded canonical name decides, the raw text only when the
    /// name is empty. A stem of four letters or fewer must be a whole word ("soba", never "sobald");
    /// a longer one may start a compound ("galgantwurzel"); a stem with a space must start a word run.
    /// </summary>
    public HardToFindEntry? Match(string canonicalName, string rawText)
    {
        var name = string.IsNullOrWhiteSpace(canonicalName) ? rawText ?? string.Empty : canonicalName;
        var folded = TraitMatcher.Fold(name);
        if (folded.Length == 0)
        {
            return null;
        }

        var padded = $" {folded} ";
        var words = folded.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return Entries.FirstOrDefault(e => e.Match.Any(stem => Matches(stem, words, padded)));
    }

    private static bool Matches(string stem, string[] words, string padded) => stem switch
    {
        _ when stem.Contains(' ', StringComparison.Ordinal) => padded.Contains($" {stem}", StringComparison.Ordinal),
        { Length: <= 4 } => words.Contains(stem, StringComparer.Ordinal),
        _ => words.Any(w => w.StartsWith(stem, StringComparison.Ordinal)),
    };

    /// <summary>The embedded hard-to-find.json.</summary>
    public static HardToFind LoadEmbedded()
    {
        const string resourceName = "DAOlicious.Knowledge.data.hard-to-find.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses hard-to-find.json; fail-fast on missing languages, empty alternatives and duplicate keys or stems.</summary>
    public static HardToFind LoadFromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<FileRaw>(json, JsonOptions)
            ?? throw new InvalidOperationException("hard-to-find.json could not be deserialised.");
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var stems = new HashSet<string>(StringComparer.Ordinal);
        var entries = new List<HardToFindEntry>();
        foreach (var e in raw.Entries ?? [])
        {
            var key = e.Key is { Length: > 0 } k && keys.Add(k) ? k : throw new InvalidOperationException($"hard-to-find.json: missing or duplicate key '{e.Key}'.");
            if (e.Match is not { Count: > 0 } match || match.Any(s => s != TraitMatcher.Fold(s) || !stems.Add(s)))
            {
                throw new InvalidOperationException($"hard-to-find.json '{key}': stems must be folded, unique and not empty.");
            }

            if (e.Alternatives is not { Count: > 0 } alternatives)
            {
                throw new InvalidOperationException($"hard-to-find.json '{key}': no alternatives.");
            }

            entries.Add(new HardToFindEntry(
                key, match, Text(e.What, key) ?? throw new InvalidOperationException($"hard-to-find.json '{key}': no 'what'."), Text(e.Where, key),
                [.. alternatives.Select(a => new HardToFindAlternative(
                    Text(a.Name, key) ?? throw new InvalidOperationException($"hard-to-find.json '{key}': alternative without a name."),
                    a.Canonical is { Length: > 0 } c ? c : throw new InvalidOperationException($"hard-to-find.json '{key}': alternative without 'canonical'."),
                    Enum.Parse<SubstitutionQuality>(a.Quality ?? "Noticeable"),
                    Text(a.Note, key)))]));
        }

        return new HardToFind(entries);
    }

    private static HardToFindText? Text(Dictionary<string, string>? texts, string key) => texts switch
    {
        null => null,
        _ when Languages.All(l => texts.TryGetValue(l, out var t) && !string.IsNullOrWhiteSpace(t)) => new HardToFindText(texts),
        _ => throw new InvalidOperationException($"hard-to-find.json '{key}': every text needs {string.Join(", ", Languages)}."),
    };

    private sealed record FileRaw(List<EntryRaw>? Entries);

    private sealed record EntryRaw(
        string? Key, List<string>? Match, Dictionary<string, string>? What, Dictionary<string, string>? Where, List<AlternativeRaw>? Alternatives);

    private sealed record AlternativeRaw(Dictionary<string, string>? Name, string? Canonical, string? Quality, Dictionary<string, string>? Note);
}
