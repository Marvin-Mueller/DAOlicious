using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Loaded substitution entry with parsed enum values.
/// Public so that <see cref="SubstitutionRepository.LoadFromJson"/> callers can inspect
/// the parsed entries in tests without coupling to domain types directly.
/// </summary>
public sealed record SubstitutionEntry(
    string FromCanonical,
    string ToDisplay,
    CookingContext ParsedContext,
    SubstitutionQuality ParsedQuality,
    string Note,
    SubstitutionFixes? Fixes = null,
    string? Product = null,
    double? Ratio = null,
    bool NotWhenDefining = false,
    IReadOnlyList<UnitSwap>? Units = null)
{
    /// <summary>Converts this entry to the domain <see cref="Substitution"/> record.</summary>
    public Substitution ToDomain() =>
        new(FromCanonical, ToDisplay, ParsedContext, ParsedQuality, Note)
        {
            Fixes = Fixes,
            Product = Product,
            Ratio = Ratio,
            Units = Units ?? [],
            Cooks = Fixes?.Cooks ?? false,
            NotWhenDefining = NotWhenDefining,
        };
}

/// <summary>
/// Loads the curated substitution starter set from the embedded JSON resource
/// and implements <see cref="ISubstitutionLookup"/>.
///
/// Selection rule (per §5 iteration-1.md):
///   1. Prefer exact context match over <see cref="CookingContext.Any"/>.
///   2. On a tie (or multiple candidates at the same level) prefer highest quality
///      (Equivalent &gt; Acceptable &gt; Noticeable).
///   3. Any entries act as fallback when no exact context match exists.
/// Lookup folds umlauts, accents and punctuation (<see cref="TraitMatcher.Fold"/>), so
/// "Hüttenkäse", "Huettenkaese" and "Crème fraîche"/"creme fraiche" share one entry each.
/// </summary>
public sealed class SubstitutionRepository : ISubstitutionLookup
{
    private readonly ILookup<string, SubstitutionEntry> _index;

    /// <summary>Shared JsonSerializerOptions (CA1869: avoid creating per-call instances).</summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>Loads the embedded substitutions.json.</summary>
    public SubstitutionRepository()
    {
        var assembly = Assembly.GetExecutingAssembly();
        // Embedded resource name: <AssemblyDefaultNamespace>.<Path with . instead of \>
        const string resourceName = "DAOlicious.Knowledge.data.substitutions.json";

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{resourceName}' not found. " +
                "Check that the file is registered as EmbeddedResource in the .csproj.");

        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();

        Entries = LoadFromJson(json);
        _index = Entries.ToLookup(d => TraitMatcher.Fold(d.FromCanonical), StringComparer.Ordinal);
        // Fold also turns digits and punctuation into spaces: two names that fold alike would
        // silently share their swaps, so fail fast.
        if (_index.FirstOrDefault(g => g.Select(d => d.FromCanonical).Distinct(StringComparer.Ordinal).Skip(1).Any()) is { } clash)
        {
            throw new InvalidOperationException($"Substitutions for '{string.Join("', '", clash.Select(d => d.FromCanonical).Distinct(StringComparer.Ordinal))}' fold to the same key '{clash.Key}'.");
        }
    }

    /// <summary>All curated entries (for tests and documentation).</summary>
    public IReadOnlyList<SubstitutionEntry> Entries { get; }

    /// <inheritdoc />
    public Substitution? Find(string canonicalName, CookingContext context)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);

        var key = TraitMatcher.Fold(canonicalName);
        if (!_index.Contains(key))
        {
            return null;
        }

        var candidates = _index[key].ToList();

        // 1. Exact context match
        var exactMatches = candidates
            .Where(d => d.ParsedContext == context)
            .OrderBy(QualityRank)
            .ToList();

        if (exactMatches.Count > 0)
        {
            return exactMatches[0].ToDomain();
        }

        // 2. Fallback to Any entries (when the requested context != Any,
        //    or when the requested context == Any and no exact match was found).
        var anyMatches = candidates
            .Where(d => d.ParsedContext == CookingContext.Any)
            .OrderBy(QualityRank)
            .ToList();

        return anyMatches.Count > 0 ? anyMatches[0].ToDomain() : null;
    }

    /// <summary>
    /// All curated candidates for the ingredient in order of preference: exact context first,
    /// then <see cref="CookingContext.Any"/>, each by quality.
    /// </summary>
    public IReadOnlyList<Substitution> FindAll(string canonicalName, CookingContext context)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var key = TraitMatcher.Fold(canonicalName);
        return !_index.Contains(key)
            ? []
            : [.. _index[key]
                .Where(d => d.ParsedContext == context || d.ParsedContext == CookingContext.Any)
                .OrderBy(d => d.ParsedContext == context ? 0 : 1)
                .ThenBy(QualityRank)
                .Select(d => d.ToDomain())];
    }

    // ------------------------------------------------------------------
    // Internal loading — static so tests can verify invalid JSON
    // ------------------------------------------------------------------

    /// <summary>
    /// Parses a JSON string into a list of entries.
    /// Throws <see cref="InvalidOperationException"/> on unknown enum values
    /// (fail-fast during ingest, never a runtime surprise).
    /// </summary>
    public static IReadOnlyList<SubstitutionEntry> LoadFromJson(string json)
    {
        var rawList = JsonSerializer.Deserialize<List<SubstitutionDtoRaw>>(json, JsonOptions)
            ?? throw new InvalidOperationException("substitutions.json could not be deserialised.");

        var result = new List<SubstitutionEntry>(rawList.Count);
        foreach (var raw in rawList)
        {
            if (!Enum.TryParse<CookingContext>(raw.Context, ignoreCase: true, out var context))
            {
                throw new InvalidOperationException(
                    $"Unknown CookingContext value '{raw.Context}' in substitutions.json. " +
                    $"Valid values: {string.Join(", ", Enum.GetNames<CookingContext>())}");
            }

            if (!Enum.TryParse<SubstitutionQuality>(raw.Quality, ignoreCase: true, out var quality))
            {
                throw new InvalidOperationException(
                    $"Unknown SubstitutionQuality value '{raw.Quality}' in substitutions.json. " +
                    $"Valid values: {string.Join(", ", Enum.GetNames<SubstitutionQuality>())}");
            }

            var from = Normalize(raw.FromCanonical ?? throw new InvalidOperationException("fromCanonical must not be null."));
            var toDisplay = raw.ToDisplay ?? string.Empty;
            result.Add(new SubstitutionEntry(
                from,
                toDisplay,
                context,
                quality,
                raw.Note ?? string.Empty,
                ParseFixes(raw.Fixes, raw.ToCanonical, toDisplay, from),
                string.IsNullOrWhiteSpace(raw.Product) ? null : raw.Product.Trim(),
                SubstitutionRatio.Parse(raw.Ratio, from, toDisplay),
                raw.NotWhenDefining ?? false,
                SubstitutionUnits.Parse(raw.PerUnit, from, toDisplay)));
        }

        return result;
    }

    // ------------------------------------------------------------------
    // Helper methods
    // ------------------------------------------------------------------

#pragma warning disable CA1308 // Normalisation to lowercase is intentional; not a globalisation concern
    private static string Normalize(string name) => name.Trim().ToLowerInvariant();
#pragma warning restore CA1308

    /// <summary>"fixes" value of a cooked form of the same food (docs/features/pollen-food-fit.md point 6).</summary>
    private const string Cooked = "Cooked";

    /// <summary>
    /// Parses "fixes" (ADR 0007): which axes the substitute resolves. Required, so every
    /// substitution states explicitly what it does and does not solve.
    /// The substitute key defaults to the display text without parentheses.
    /// </summary>
    private static SubstitutionFixes ParseFixes(List<string>? fixes, string? toCanonical, string toDisplay, string from)
    {
        if (fixes is null || fixes.Count == 0)
        {
            throw new InvalidOperationException(
                $"Substitution '{from}' → '{toDisplay}' has no \"fixes\" list (e.g. [\"Lactose\"]).");
        }

        if (fixes.Contains(Cooked))
        {
            // The same food, cooked: nothing is removed for everyone, and no other food is looked up.
            return fixes.Count == 1
                ? new SubstitutionFixes(false, false, FoodTraits.None, null) { Cooks = true }
                : throw new InvalidOperationException(
                    $"Substitution '{from}' → '{toDisplay}': \"{Cooked}\" stands alone in \"fixes\" (the same food, cooked).");
        }

        var traits = LegumeKinds.WithKinds(MeatKinds.WithKinds(TreeNutKinds.WithKinds(TraitMatcher.ParseTraits(fixes.Where(f => f is not "Histamine" and not "Lactose"), from))));
        var key = toCanonical ?? DefaultSubstituteKey(toDisplay);
        return new SubstitutionFixes(fixes.Contains("Histamine"), fixes.Contains("Lactose"), traits, key);
    }

#pragma warning disable CA1308 // lookup key is lower case by design
    private static string DefaultSubstituteKey(string toDisplay)
    {
        var paren = toDisplay.IndexOf('(', StringComparison.Ordinal);
        var main = paren >= 0 ? toDisplay[..paren] : toDisplay;
        return main.Trim().ToLowerInvariant();
    }
#pragma warning restore CA1308

    /// <summary>Lower rank = higher quality (for OrderBy).</summary>
    private static int QualityRank(SubstitutionEntry d) => d.ParsedQuality switch
    {
        SubstitutionQuality.Equivalent => 0,
        SubstitutionQuality.Acceptable => 1,
        SubstitutionQuality.Noticeable => 2,
        _ => 99,
    };

    // ------------------------------------------------------------------
    // DTOs
    // ------------------------------------------------------------------

    /// <summary>Internal raw DTO for JSON deserialisation (strings).</summary>
    internal sealed record SubstitutionDtoRaw(
        [property: JsonPropertyName("fromCanonical")] string? FromCanonical,
        [property: JsonPropertyName("toDisplay")] string? ToDisplay,
        [property: JsonPropertyName("context")] string? Context,
        [property: JsonPropertyName("quality")] string? Quality,
        [property: JsonPropertyName("note")] string? Note,
        [property: JsonPropertyName("fixes")] List<string>? Fixes = null,
        [property: JsonPropertyName("toCanonical")] string? ToCanonical = null,
        [property: JsonPropertyName("product")] string? Product = null,
        [property: JsonPropertyName("ratio")] double? Ratio = null,
        [property: JsonPropertyName("notWhenDefining")] bool? NotWhenDefining = null,
        [property: JsonPropertyName("perUnit")] List<SubstitutionUnits.Raw>? PerUnit = null);
}
