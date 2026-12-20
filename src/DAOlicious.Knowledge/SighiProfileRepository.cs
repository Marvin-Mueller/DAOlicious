using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Implements <see cref="IIntoleranceProfileLookup"/> based on the SIGHI cache
/// and a curated lactose table.
///
/// Loading strategy (deliberate choice, see factory method comments):
/// - sighi-cache.json: <b>path-based</b> — the file is gitignored, lives in data/,
///   belongs to the ingest strand (Python creates it once) and is only needed
///   during ingest. EmbeddedResource would embed it in the lib binary and
///   undermine the gitignored semantics.
/// - lactose.json: <b>EmbeddedResource</b> — curated knowledge-base file,
///   versioned, conceptually belongs to the Knowledge lib and must always be
///   available at runtime.
/// </summary>
public sealed partial class SighiProfileRepository : IIntoleranceProfileLookup
{
    /// <summary>Synonym map: canonical alias → target key in the lactose table. Keeps the table lean.</summary>
    private static readonly Dictionary<string, string> Synonyms =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["rahm"] = "sahne",
            ["schlagsahne"] = "sahne",
            // crème fraîche → creme fraiche: both are direct entries in lactose.json,
            // so only the umlaut alias is mapped here
            ["creme fraiche"] = "crème fraîche",
            ["frischkaese"] = "frischkäse",
            ["hartkase"] = "hartkäse",
            ["hüttenkaese"] = "hüttenkäse",
            ["gruyere"] = "gruyère",
        };

    private readonly Dictionary<string, SighiEntryDto> _sighiIndex;
    private readonly Dictionary<string, LactoseLoad> _lactoseIndex;

    /// <summary>Umlaut-folded secondary index: ae/oe/ue form → original SIGHI key.</summary>
    private readonly Dictionary<string, string> _sighiFoldedIndex;

    /// <summary>Shared JsonSerializerOptions instance (CA1869: do not create new instances per call).</summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    // ------------------------------------------------------------------
    // Factories — public entry points
    // ------------------------------------------------------------------

    /// <summary>
    /// Loads both data sources from explicitly specified file paths.
    /// Intended for the ingest strand, which reads sighi-cache.json from data/.
    /// </summary>
    public static SighiProfileRepository LoadFromFiles(string sighiCachePath, string lactosePath)
    {
        var sighiJson = File.ReadAllText(sighiCachePath);
        var lactoseJson = File.ReadAllText(lactosePath);
        return LoadFromJsonStrings(sighiJson, lactoseJson);
    }

    /// <summary>
    /// The SIGHI cache of this checkout, <c>{repoRoot}/data/sighi-cache.json</c>, found from the
    /// assembly's build folder; for local ingest runs. Tests use <see cref="LoadFromJsonStrings"/>.
    /// </summary>
    public static SighiProfileRepository LoadFromDefaultPaths()
    {
        var assemblyDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        // The assembly sits in src/DAOlicious.Knowledge/bin/{Config}/net11.0/.
        var repoRoot = Path.GetFullPath(Path.Combine(assemblyDir, "..", "..", "..", "..", ".."));
        return LoadFromSighiFile(Path.Combine(repoRoot, "data", "sighi-cache.json"));
    }

    /// <summary>A SIGHI cache file; lactose always comes from the embedded <c>lactose.json</c>.</summary>
    public static SighiProfileRepository LoadFromSighiFile(string sighiCachePath) =>
        LoadFromJsonStrings(File.ReadAllText(sighiCachePath), LoadEmbeddedLactoseJson());

    /// <summary>
    /// Loads from JSON strings. Primary construction path — also used in tests.
    /// Throws <see cref="InvalidOperationException"/> on unknown enum values
    /// (fail-fast during ingest).
    /// </summary>
    public static SighiProfileRepository LoadFromJsonStrings(string sighiJson, string lactoseJson)
    {
        var sighiIndex = ParseSighiJson(sighiJson);
        var lactoseIndex = ParseLactoseJson(lactoseJson);
        return new SighiProfileRepository(sighiIndex, lactoseIndex);
    }

    // ------------------------------------------------------------------
    // Constructor (private — instantiation only via factories)
    // ------------------------------------------------------------------

    private SighiProfileRepository(
        Dictionary<string, SighiEntryDto> sighiIndex,
        Dictionary<string, LactoseLoad> lactoseIndex)
    {
        _sighiIndex = sighiIndex;
        _lactoseIndex = lactoseIndex;
        // Build umlaut-folded secondary index: only entries where the folded form
        // differs from the original (i.e. contains ä/ö/ü/ß).
        _sighiFoldedIndex = new Dictionary<string, string>(sighiIndex.Count, StringComparer.Ordinal);
        foreach (var key in sighiIndex.Keys)
        {
            var folded = FoldUmlauts(key);
            if (folded != key)
            {
                _ = _sighiFoldedIndex.TryAdd(folded, key);
            }
        }
    }

    // ------------------------------------------------------------------
    // IIntoleranceProfileLookup
    // ------------------------------------------------------------------

    /// <inheritdoc />
    public IntoleranceProfile? LookupProfile(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);

        var key = Normalize(canonicalName);
        var resolved = ResolveSynonym(key);
        var sighiKey = ResolveWithUmlautFallback(resolved);

        var hasSighi = _sighiIndex.TryGetValue(sighiKey, out var sighiEntry);
        // Pass original key first: direct lactose.json entries (e.g. "schlagsahne", "frischkaese")
        // take precedence over synonym-resolved entries. The synonym only acts as fallback.
        var lactoseLoad = ResolveLactose(key, resolved);

        // Neither in SIGHI cache nor in lactose table → null
        // (scorer interprets this as "no load")
        if (!hasSighi && lactoseLoad is null)
        {
            return null;
        }

        var histamine = hasSighi
            ? MapHistamine(sighiEntry!)
            : new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false);

        var lactose = new LactoseProfile(lactoseLoad ?? LactoseLoad.None);

        return new IntoleranceProfile(histamine, lactose);
    }

    /// <summary>Histamine profile from the SIGHI list, or null when the ingredient is not listed.</summary>
    public HistamineProfile? HistamineOf(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var sighiKey = ResolveWithUmlautFallback(ResolveSynonym(Normalize(canonicalName)));
        return _sighiIndex.TryGetValue(sighiKey, out var entry) ? MapHistamine(entry) : null;
    }

    /// <summary>Lactose load from the curated table (exact name or synonym), or null when unknown.</summary>
    public LactoseLoad? ExactLactoseOf(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var key = Normalize(canonicalName);
        return ResolveLactose(key, ResolveSynonym(key));
    }

    /// <summary>The list key the ingredient is rated by (after synonyms and umlaut folding), or null when it is not listed.</summary>
    public string? ListedKey(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var sighiKey = ResolveWithUmlautFallback(ResolveSynonym(Normalize(canonicalName)));
        return _sighiIndex.ContainsKey(sighiKey) ? sighiKey : null;
    }

    /// <summary>True when the SIGHI list knows the ingredient (its display name comes from there).</summary>
    public bool IsListed(string canonicalName) => HistamineOf(canonicalName) is not null;

    /// <inheritdoc />
    public string DisplayName(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);

        var key = Normalize(canonicalName);
        var resolved = ResolveSynonym(key);
        var sighiKey = ResolveWithUmlautFallback(resolved);

        if (_sighiIndex.TryGetValue(sighiKey, out var entry))
        {
            return entry.Name;
        }

        // Fallback: capitalise first character of canonical name
        var trimmed = canonicalName.Trim();
        return char.ToUpperInvariant(trimmed[0]) + trimmed[1..];
    }

    // ------------------------------------------------------------------
    // Internal helper methods
    // ------------------------------------------------------------------

#pragma warning disable CA1308 // Normalisation to lowercase is intentional; not a globalisation concern
    private static string Normalize(string name) => name.Trim().ToLowerInvariant();
#pragma warning restore CA1308

    private static string ResolveSynonym(string normalizedKey) =>
        Synonyms.TryGetValue(normalizedKey, out var target)
            ? Normalize(target)
            : normalizedKey;

    /// <summary>
    /// Attempts an umlaut-folded fallback lookup in the SIGHI index.
    /// Strategy: exact key takes precedence; only when not found does it
    /// resolve via the folded secondary index to the actual SIGHI key.
    /// This secondary index maps FoldUmlauts(sighiKey) → sighiKey.
    /// Both "walnüsse" (has umlauts, gets folded) and
    /// "walnuesse" (already ASCII, matches the folded key directly) are resolved correctly.
    /// </summary>
    private string ResolveWithUmlautFallback(string key)
    {
        // 1. Exact hit → return directly
        if (_sighiIndex.ContainsKey(key))
        {
            return key;
        }

        // 2. Umlaut fallback: fold the query and look up in the folded index.
        //    Covers both cases:
        //    a) Query has umlauts (e.g. "hüttenkäse" → folded "huettenkaese" → key)
        //    b) Query is already ASCII (e.g. "huettenkaese" → folded "huettenkaese" → key)
        //    c) Query has umlauts, key is ASCII ("weißer pfeffer" → "weisser pfeffer")
        var folded = FoldUmlauts(key);
        var asciiKey = _sighiIndex.ContainsKey(folded) ? folded : key;
        return _sighiFoldedIndex.TryGetValue(folded, out var originalKey) ? originalKey : asciiKey;
    }

    /// <summary>
    /// Folds umlauts: ä→ae, ö→oe, ü→ue, ß→ss.
    /// Used to build the secondary index and to normalise lookup requests.
    /// </summary>
    private static string FoldUmlauts(string s) =>
        s.Replace("ä", "ae", StringComparison.Ordinal)
         .Replace("ö", "oe", StringComparison.Ordinal)
         .Replace("ü", "ue", StringComparison.Ordinal)
         .Replace("ß", "ss", StringComparison.Ordinal);

    /// <summary>
    /// Attempts to look up the lactose load.
    /// Strategy: direct match (originalKey) before synonym-resolved key.
    /// This way lactose.json entries like "schlagsahne" can be found directly
    /// even when the Synonyms map knows "schlagsahne"→"sahne".
    /// Returns null when unknown (no lactose load assumed).
    /// </summary>
    private LactoseLoad? ResolveLactose(string originalKey, string resolvedKey)
    {
        // 1. Direct hit on the original key (incl. umlaut variants in lactose.json)
        if (_lactoseIndex.TryGetValue(originalKey, out var directLoad))
        {
            return directLoad;
        }

        // 2. Synonym-resolved key (e.g. "rahm" → "sahne")
        return _lactoseIndex.TryGetValue(resolvedKey, out var resolvedLoad)
            ? resolvedLoad
            : null;
    }

    private static HistamineProfile MapHistamine(SighiEntryDto dto) =>
        new(dto.ParsedClass, dto.ParsedMechanisms, dto.FreshnessDepen);

    // ------------------------------------------------------------------
    // Parsing — SIGHI JSON
    // ------------------------------------------------------------------

    private static Dictionary<string, SighiEntryDto> ParseSighiJson(string json)
    {
        var raws = JsonSerializer.Deserialize<List<SighiEntryRaw>>(json, JsonOptions)
            ?? throw new InvalidOperationException("sighi-cache.json could not be deserialised.");

        var index = new Dictionary<string, SighiEntryDto>(raws.Count, StringComparer.Ordinal);

        foreach (var raw in raws)
        {
            var canonicalKey = Normalize(raw.CanonicalName
                ?? throw new InvalidOperationException("SIGHI entry missing canonical_name."));

            if (!Enum.TryParse<ToleranceClass>(raw.Class, ignoreCase: true, out var toleranceClass))
            {
                throw new InvalidOperationException(
                    $"Unknown ToleranceClass value '{raw.Class}' for entry '{raw.CanonicalName}'. " +
                    $"Valid values: {string.Join(", ", Enum.GetNames<ToleranceClass>())}");
            }

            if (!Enum.TryParse<SighiCategory>(raw.Category, ignoreCase: true, out var category))
            {
                throw new InvalidOperationException(
                    $"Unknown SighiCategory '{raw.Category}' for entry '{raw.CanonicalName}'. " +
                    $"Valid values: {string.Join(", ", Enum.GetNames<SighiCategory>())}");
            }

            // Resolve mechanism flags (fail-fast)
            var mechanisms = HistamineMechanisms.None;
            foreach (var mech in raw.Mechanisms ?? [])
            {
                if (!Enum.TryParse<HistamineMechanisms>(mech, ignoreCase: true, out var mechFlag))
                {
                    throw new InvalidOperationException(
                        $"Unknown HistamineMechanisms value '{mech}' for entry '{raw.CanonicalName}'. " +
                        $"Valid values: {string.Join(", ", Enum.GetNames<HistamineMechanisms>())}");
                }

                mechanisms |= mechFlag;
            }

            index[canonicalKey] = new SighiEntryDto(
                raw.Name ?? canonicalKey,
                canonicalKey,
                category,
                toleranceClass,
                mechanisms,
                raw.FreshnessDependentRaw);
        }

        return index;
    }

    // ------------------------------------------------------------------
    // Parsing — Lactose JSON
    // ------------------------------------------------------------------

    private static Dictionary<string, LactoseLoad> ParseLactoseJson(string json)
    {
        var raws = JsonSerializer.Deserialize<List<LactoseEntryRaw>>(json, JsonOptions)
            ?? throw new InvalidOperationException("lactose.json could not be deserialised.");

        var index = new Dictionary<string, LactoseLoad>(raws.Count, StringComparer.Ordinal);

        foreach (var raw in raws)
        {
            var key = Normalize(raw.CanonicalName
                ?? throw new InvalidOperationException("Lactose entry missing canonicalName."));

            if (!Enum.TryParse<LactoseLoad>(raw.Load, ignoreCase: true, out var load))
            {
                throw new InvalidOperationException(
                    $"Unknown LactoseLoad value '{raw.Load}' for entry '{raw.CanonicalName}'. " +
                    $"Valid values: {string.Join(", ", Enum.GetNames<LactoseLoad>())}");
            }

            index[key] = load;
        }

        return index;
    }

    // ------------------------------------------------------------------
    // Load EmbeddedResource for lactose.json
    // ------------------------------------------------------------------

    private static string LoadEmbeddedLactoseJson()
    {
        var assembly = Assembly.GetExecutingAssembly();
        const string resourceName = "DAOlicious.Knowledge.data.lactose.json";

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{resourceName}' not found. " +
                "Check that lactose.json is registered as EmbeddedResource in the .csproj.");

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    // ------------------------------------------------------------------
    // DTOs — SIGHI
    // ------------------------------------------------------------------

    private sealed record SighiEntryRaw(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("canonical_name")] string? CanonicalName,
        [property: JsonPropertyName("category")] string? Category,
        [property: JsonPropertyName("class")] string? Class,
        [property: JsonPropertyName("mechanisms")] List<string>? Mechanisms,
        [property: JsonPropertyName("freshness_dependent")] bool FreshnessDependentRaw);

    private sealed record SighiEntryDto(
        string Name,
        string CanonicalName,
        SighiCategory Category,
        ToleranceClass ParsedClass,
        HistamineMechanisms ParsedMechanisms,
        bool FreshnessDepen);

    // ------------------------------------------------------------------
    // DTOs — Lactose
    // ------------------------------------------------------------------

    private sealed record LactoseEntryRaw(
        [property: JsonPropertyName("canonicalName")] string? CanonicalName,
        [property: JsonPropertyName("load")] string? Load);
}
