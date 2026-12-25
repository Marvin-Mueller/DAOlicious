using System.Reflection;
using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Seasonal calendar per region (seasons.json, ADR 0039). Ingest only: the runtime reads the
/// stored masks, never this calendar. Keys are matched against the whole folded canonical name.
/// </summary>
public sealed class SeasonCalendar
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private readonly Dictionary<string, Dictionary<string, SeasonEntry>> _regions;

    private SeasonCalendar(Dictionary<string, Dictionary<string, SeasonEntry>> regions, IReadOnlyDictionary<string, IReadOnlyList<SeasonSource>> sources)
    {
        _regions = regions;
        Sources = sources;
    }

    /// <summary>Region codes, ordinal order (stable JSON).</summary>
    public IReadOnlyList<string> Regions => [.. _regions.Keys.Order(StringComparer.Ordinal)];

    /// <summary>Sources per region.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<SeasonSource>> Sources { get; }

    /// <summary>Number of keys in a region (tests).</summary>
    public int Count(string region) => _regions.TryGetValue(region, out var items) ? items.Count : 0;

    /// <summary>All folded keys of a region (tests).</summary>
    public IEnumerable<string> Keys(string region) => _regions.TryGetValue(region, out var items) ? items.Keys : [];

    /// <summary>The entry for a canonical name in a region, or null when it is not seasonal there.</summary>
    public SeasonEntry? Lookup(string region, string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return _regions.TryGetValue(region, out var items) ? items.GetValueOrDefault(TraitMatcher.Fold(canonicalName)) : null;
    }

    /// <summary>
    /// Units of preserved goods and of spices (canned, jarred, a spoon of ground paprika): such a
    /// line is never fresh produce, whatever its name.
    /// </summary>
    private static readonly HashSet<string> PreservedUnits =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "dose", "glas", "tube", "packung", "tuete", "tüte", "beutel", "flasche", "becher", "wuerfel", "würfel",
        "tl", "el", "prise", "msp", "tropfen", "schuss",
    ];

    /// <summary>Folded words in a line's raw text that name processing (frozen, dried, ground, canned, pickled).</summary>
    private static readonly string[] ProcessingWords =
    [
        "tk", "tiefgekuehlt", "tiefgefroren", "gefroren", "gefrorene", "gefrorenen", "gefrorener",
        "getrocknet", "getrocknete", "getrockneten", "getrockneter", "gemahlen", "gemahlene", "gemahlener",
        "pulver", "dose", "dosen", "buechse", "buechsen", "glas", "eingelegt", "eingelegte", "eingelegten", "konserve", "konserven",
        "passiert", "passierte", "passierten", "pueree", "mark", "saft", "konfituere", "marmelade", "sirup",
        "gedoerrt", "gedoerrte", "kompott",
    ];

    /// <summary>
    /// Whether a recipe line can be fresh produce at all (ADR 0039): not measured in a preserve or
    /// spice unit and not named as frozen, dried, ground, canned or pickled in its raw text. The
    /// parser drops these words from the canonical name ("1 Dose Tomaten" → "tomate"), so the
    /// name alone cannot tell.
    /// </summary>
    public static bool CanBeFresh(string? unit, string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        if (unit is { Length: > 0 } u && PreservedUnits.Contains(u.Trim()))
        {
            return false;
        }

        var words = TraitMatcher.Fold(raw).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return !words.Any(w => ProcessingWords.Contains(w, StringComparer.Ordinal));
    }

    /// <summary>The embedded calendar.</summary>
    public static SeasonCalendar LoadEmbedded()
    {
        const string resourceName = "DAOlicious.Knowledge.data.seasons.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses seasons.json; fail-fast on bad months, overlaps, duplicates and regions without sources.</summary>
    public static SeasonCalendar LoadFromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<FileRaw>(json, JsonOptions)
            ?? throw new InvalidOperationException("seasons.json could not be deserialised.");
        var regions = new Dictionary<string, Dictionary<string, SeasonEntry>>(StringComparer.Ordinal);
        var sources = new Dictionary<string, IReadOnlyList<SeasonSource>>(StringComparer.Ordinal);
        foreach (var (code, region) in raw.Regions ?? [])
        {
            if (region.Sources is not { Count: > 0 } regionSources)
            {
                throw new InvalidOperationException($"Region '{code}' has no sources.");
            }

            var items = new Dictionary<string, SeasonEntry>(StringComparer.Ordinal);
            foreach (var item in region.Items ?? [])
            {
                var keys = item.Keys is { Count: > 0 } k ? k : throw new InvalidOperationException($"{code}: entry without keys.");
                var entry = Entry(item, $"{code}/{keys[0]}");
                foreach (var key in keys)
                {
                    if (!items.TryAdd(TraitMatcher.Fold(key), entry))
                    {
                        throw new InvalidOperationException($"{code}: season key '{key}' is listed twice.");
                    }
                }
            }

            regions[code] = items;
            sources[code] = regionSources;
        }

        return new SeasonCalendar(regions, sources);
    }

    private static SeasonEntry Entry(ItemRaw item, string name)
    {
        try
        {
            var fresh = SeasonMask.Of(item.Fresh ?? []);
            var stored = SeasonMask.Of(item.Stored ?? []);
            var problem = (fresh, fresh & stored) switch
            {
                (0, _) => "no fresh months",
                (_, not 0) => "a month is both fresh and stored",
                _ => null,
            };
            return problem is null ? new SeasonEntry(fresh, stored) : throw new InvalidOperationException($"{name}: {problem}.");
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new InvalidOperationException($"{name}: {ex.Message}", ex);
        }
    }

    private sealed record FileRaw(Dictionary<string, RegionRaw>? Regions);

    private sealed record RegionRaw(List<SeasonSource>? Sources, List<ItemRaw>? Items);

    private sealed record ItemRaw(List<string>? Keys, List<int>? Fresh, List<int>? Stored);
}

/// <summary>Months of fresh harvest and of storage goods only, as masks (ADR 0039).</summary>
public sealed record SeasonEntry(int Fresh, int Stored);

/// <summary>Where a region's calendar comes from; <paramref name="Checked"/> = month an entry-by-entry check was done, null = not yet.</summary>
public sealed record SeasonSource(string Title, string Publisher, string Url, string? Checked = null);
