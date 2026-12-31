using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>JSON column helpers of <see cref="SqliteRecipeQuery"/> (contract: snake_case, written by ingest).</summary>
public sealed partial class SqliteRecipeQuery
{
    // -----------------------------------------------------------------------
    // Helpers — JSON deserialisation (contract: snake_case)
    // -----------------------------------------------------------------------

    /// <summary>Category keys from tags_json; empty when NULL or malformed.</summary>
    private static string[] ReadTags(Microsoft.Data.Sqlite.SqliteDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<string[]>(reader.GetString(ordinal)) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal static RecipeIngredientDto[] DeserializeIngredients(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "[]")
        {
            return [];
        }

        try
        {
            var raw = JsonSerializer.Deserialize<RecipeIngredientJson[]>(json, JsonOptions);
            return raw is null
                ? []
                : [.. raw.Select(r => new RecipeIngredientDto(
                    r.Raw ?? "",
                    r.CanonicalName ?? "",
                    r.Amount,
                    r.Unit,
                    r.Role ?? "Supporting",
                    Department: r.Department,
                    Basic: r.Basic,
                    Tastes: r.Tastes is { Length: > 0 } tastes ? tastes : null,
                    Split: SplitOf(r.Split),
                    Icon: IconOf(r.Icon)))];
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DAOlicious] Error deserialising Ingredients: {ex.Message}");
            return [];
        }
    }

    /// <summary>
    /// The stored split point (ADR 0076); a missing or unknown kind or a step below 1 reads as no
    /// split, so nothing is offered from a value this app does not understand.
    /// </summary>
    private static SplitPoint? SplitOf(SplitJson? split) =>
        split is { Step: > 0 } && split.At?.Trim().ToUpperInvariant() switch
        {
            "POT" => SplitKind.Pot,
            "DISH" => SplitKind.Dish,
            "SERVE" => SplitKind.Serve,
            _ => (SplitKind?)null,
        } is { } kind
            ? new SplitPoint(split.Step, kind)
            : null;

    private static string[] DeserializeInstructions(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "[]")
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<string[]>(json, JsonOptions) ?? [];
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DAOlicious] Error deserialising Instructions: {ex.Message}");
            return [];
        }
    }

    /// <summary>Stored hard-to-find lines (finds_json); null when missing, empty or unreadable (older rows).</summary>
    internal static IReadOnlyList<IngredientFind>? DeserializeFinds(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            IngredientFind[] finds = [.. (JsonSerializer.Deserialize<FindJson[]>(json, JsonOptions) ?? [])
                .Where(f => f is { Line: >= 0, Key.Length: > 0, What.Length: > 0 })
                .Select(f => new IngredientFind(
                    f.Line, f.Key!, f.What!,
                    [.. (f.Alternatives ?? []).Select(ToDto).OfType<SubstitutionDto>().Where(a => a.Remaining is not null)],
                    string.IsNullOrWhiteSpace(f.Where) ? null : f.Where, f.WhatNames, f.WhereNames))
                .Where(f => f.Alternatives.Count > 0)];
            return finds.Length == 0 ? null : finds;
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DAOlicious] Error deserialising Finds: {ex.Message}");
            return null;
        }
    }

    /// <summary>First <c>flags_json</c> format with the rye trait.</summary>
    private const int FlagsVersionWithRye = 11;

    /// <summary>
    /// Flags of a row that can still carry an older format: a saved menu, which nobody re-rates by itself,
    /// or a scanned product until the start job has re-rated it (or when it could not). One from before
    /// the rye trait may be rye wherever its gluten leaves that open.
    /// </summary>
    internal static FlaggedIngredientDto[] DeserializeFlags(string json, int? version)
    {
        var flags = DeserializeFlags(json);
        return version >= FlagsVersionWithRye ? flags : [.. flags.Select(WithOpenRye)];

        static FlaggedIngredientDto WithOpenRye(FlaggedIngredientDto flag)
        {
            var isOpen = GrainKinds.OldFlagMayBeRye(
                RecipeEvaluation.ParseTraits(flag.Contains), RecipeEvaluation.ParseTraits(flag.MayContain),
                $"{flag.CanonicalName} {flag.DisplayName}");
            return isOpen ? flag with { MayContain = [.. flag.MayContain ?? [], nameof(FoodTraits.Rye)] } : flag;
        }
    }

    /// <summary>
    /// "May contain" names of a scanned product: a row from before the rye trait leaves the grain open
    /// where it stored wheat, so the reader gets the note "can be rye".
    /// </summary>
    internal static string[] WithOpenGrain(string[] traces, int? version) =>
        !(version >= FlagsVersionWithRye)
        && !traces.Contains(nameof(GlutenGrains.Open), StringComparer.OrdinalIgnoreCase)
        && GrainKinds.OldTracesMayBeRye(RecipeEvaluation.ParseTraits(traces))
            ? [.. traces, nameof(GlutenGrains.Open)]
            : traces;

    internal static FlaggedIngredientDto[] DeserializeFlags(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "[]")
        {
            return [];
        }

        try
        {
            var raw = JsonSerializer.Deserialize<FlaggedIngredientJson[]>(json, JsonOptions);
            return raw is null
                ? []
                : [.. raw.Select(f => new FlaggedIngredientDto(
                    f.DisplayName ?? "",
                    f.Role ?? "Supporting",
                    f.HistamineClass ?? "WellTolerated",
                    f.Mechanisms ?? [],
                    f.FreshnessDependent,
                    f.Lactose ?? "None",
                    ToDto(f.SuggestedSubstitution),
                    f.Contains ?? [],
                    f.MayContain ?? [],
                    f.Alternatives is null ? null : [.. f.Alternatives.Select(ToDto).OfType<SubstitutionDto>()],
                    string.IsNullOrWhiteSpace(f.CanonicalName) ? null : f.CanonicalName,
                    f.DisplayNames,
                    f.Doses,
                    f.Grams,
                    string.IsNullOrWhiteSpace(f.Gap) ? null : f.Gap,
                    string.IsNullOrWhiteSpace(f.Heat) ? null : f.Heat,
                    f.HeatLabile is { Length: > 0 } labile ? labile : null,
                    ToDomain(f.HistamineMeasured),
                    string.IsNullOrWhiteSpace(f.Via) ? null : f.Via,
                    string.IsNullOrWhiteSpace(f.NamedIn) ? null : f.NamedIn,
                    f.AlsoNamed is { Length: > 0 } ? f.AlsoNamed : null))];
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DAOlicious] Error deserialising Flags: {ex.Message}");
            return [];
        }
    }

    /// <summary>Stored measured values (ADR 0075); dropped when a required field is missing or out of range.</summary>
    private static MeasuredHistamine? ToDomain(MeasuredHistamineJson? m) =>
        m is { Group.Length: > 0, Source.Length: > 0, Samples: > 0, Mean: >= 0, Max: >= 0 } && m.Median is null or >= 0
            ? new MeasuredHistamine(m.Group, m.Source, m.Samples, m.Median, m.Mean.Value, m.Max.Value)
            : null;

    private static SubstitutionDto? ToDto(SubstitutionJson? s) =>
        s is null
            ? null
            : new SubstitutionDto(
                s.ToDisplay ?? "",
                s.Context ?? "Any",
                s.Quality ?? "Acceptable",
                s.Note ?? "",
                s.Remaining is { } r
                    ? new LoadDto(
                        r.HistamineClass ?? "Avoid",
                        r.FreshnessDependent,
                        r.Lactose ?? "High",
                        r.Contains ?? [],
                        r.MayContain ?? [])
                    : null,
                s.LabelCheck,
                s.ToDisplayNames,
                s.NoteNames,
                s.Department,
                string.IsNullOrWhiteSpace(s.Product) ? null : s.Product,
                s.ProductNames,
                s.Ratio is > 0 and var ratio ? ratio : null,
                UnitsOf(s.Units),
                s.Cooks,
                s.CookedAway is { Length: > 0 } cookedAway ? cookedAway : null,
                IconOf(s.Icon));

    /// <summary>A stored icon id (docs/features/ingredient-icons.md); anything but a plain id reads as none.</summary>
    private static string? IconOf(string? icon) =>
        icon is { Length: > 0 and <= 40 } && icon.All(c => c is (>= 'a' and <= 'z') or '-') ? icon : null;

    /// <summary>Stored unit changes; entries without units, a positive amount or a unit are dropped.</summary>
    private static List<UnitSwapDto>? UnitsOf(UnitSwapJson[]? units)
    {
        var valid = units?
            .Where(u => u is { From.Length: > 0, Per: > 0, Amount: > 0 } && !string.IsNullOrWhiteSpace(u.Unit))
            .Select(u => new UnitSwapDto(u.From!, u.Per, u.Amount, u.Unit!.Trim()))
            .ToList();
        return valid is { Count: > 0 } ? valid : null;
    }

    // -----------------------------------------------------------------------
    // Private JSON helper types (snake_case, contract from flags_json column)
    // -----------------------------------------------------------------------

    private sealed class RecipeIngredientJson
    {
        [JsonPropertyName("raw")] public string? Raw { get; set; }
        [JsonPropertyName("canonical_name")] public string? CanonicalName { get; set; }
        [JsonPropertyName("amount")] public double? Amount { get; set; }
        [JsonPropertyName("unit")] public string? Unit { get; set; }
        [JsonPropertyName("role")] public string? Role { get; set; }
        [JsonPropertyName("department")] public string? Department { get; set; }
        [JsonPropertyName("basic")] public bool Basic { get; set; }
        [JsonPropertyName("tastes")] public string[]? Tastes { get; set; }
        [JsonPropertyName("icon")] public string? Icon { get; set; }
        [JsonPropertyName("split")] public SplitJson? Split { get; set; }
    }

    private sealed class SplitJson
    {
        [JsonPropertyName("step")] public int Step { get; set; }
        [JsonPropertyName("at")] public string? At { get; set; }
    }

    private sealed class FlaggedIngredientJson
    {
        [JsonPropertyName("display_name")] public string? DisplayName { get; set; }
        [JsonPropertyName("role")] public string? Role { get; set; }
        [JsonPropertyName("histamine_class")] public string? HistamineClass { get; set; }
        [JsonPropertyName("mechanisms")] public string[]? Mechanisms { get; set; }
        [JsonPropertyName("freshness_dependent")] public bool FreshnessDependent { get; set; }
        [JsonPropertyName("lactose")] public string? Lactose { get; set; }
        [JsonPropertyName("suggested_substitution")] public SubstitutionJson? SuggestedSubstitution { get; set; }
        [JsonPropertyName("contains")] public string[]? Contains { get; set; }
        [JsonPropertyName("may_contain")] public string[]? MayContain { get; set; }
        [JsonPropertyName("alternatives")] public SubstitutionJson[]? Alternatives { get; set; }
        [JsonPropertyName("canonical_name")] public string? CanonicalName { get; set; }
        [JsonPropertyName("display_names")] public Dictionary<string, string>? DisplayNames { get; set; }
        [JsonPropertyName("doses")] public Dictionary<string, string>? Doses { get; set; }
        [JsonPropertyName("grams")] public decimal? Grams { get; set; }

        [JsonPropertyName("gap")] public string? Gap { get; set; }

        [JsonPropertyName("heat")] public string? Heat { get; set; }

        [JsonPropertyName("heat_labile")] public string[]? HeatLabile { get; set; }

        [JsonPropertyName("histamine_measured")] public MeasuredHistamineJson? HistamineMeasured { get; set; }

        [JsonPropertyName("via")] public string? Via { get; set; }

        [JsonPropertyName("named_in")] public string? NamedIn { get; set; }

        [JsonPropertyName("also_named")] public string[]? AlsoNamed { get; set; }
    }

    private sealed class MeasuredHistamineJson
    {
        [JsonPropertyName("group")] public string? Group { get; set; }
        [JsonPropertyName("source")] public string? Source { get; set; }
        [JsonPropertyName("samples")] public int Samples { get; set; }
        [JsonPropertyName("median")] public decimal? Median { get; set; }
        [JsonPropertyName("mean")] public decimal? Mean { get; set; }
        [JsonPropertyName("max")] public decimal? Max { get; set; }
    }

    private sealed class FindJson
    {
        [JsonPropertyName("line")] public int Line { get; set; } = -1;
        [JsonPropertyName("key")] public string? Key { get; set; }
        [JsonPropertyName("what")] public string? What { get; set; }
        [JsonPropertyName("what_names")] public Dictionary<string, string>? WhatNames { get; set; }
        [JsonPropertyName("where")] public string? Where { get; set; }
        [JsonPropertyName("where_names")] public Dictionary<string, string>? WhereNames { get; set; }
        [JsonPropertyName("alternatives")] public SubstitutionJson[]? Alternatives { get; set; }
    }

    private sealed class SubstitutionJson
    {
        [JsonPropertyName("to_display")] public string? ToDisplay { get; set; }
        [JsonPropertyName("context")] public string? Context { get; set; }
        [JsonPropertyName("quality")] public string? Quality { get; set; }
        [JsonPropertyName("note")] public string? Note { get; set; }
        [JsonPropertyName("remaining")] public LoadJson? Remaining { get; set; }
        [JsonPropertyName("label_check")] public bool LabelCheck { get; set; }
        [JsonPropertyName("to_display_names")] public Dictionary<string, string>? ToDisplayNames { get; set; }
        [JsonPropertyName("note_names")] public Dictionary<string, string>? NoteNames { get; set; }
        [JsonPropertyName("department")] public string? Department { get; set; }
        [JsonPropertyName("product")] public string? Product { get; set; }
        [JsonPropertyName("product_names")] public Dictionary<string, string>? ProductNames { get; set; }
        [JsonPropertyName("ratio")] public double? Ratio { get; set; }
        [JsonPropertyName("units")] public UnitSwapJson[]? Units { get; set; }
        [JsonPropertyName("cooks")] public bool Cooks { get; set; }
        [JsonPropertyName("cooked_away")] public string[]? CookedAway { get; set; }
        [JsonPropertyName("icon")] public string? Icon { get; set; }
    }

    private sealed class UnitSwapJson
    {
        [JsonPropertyName("from")] public string[]? From { get; set; }
        [JsonPropertyName("per")] public double Per { get; set; }
        [JsonPropertyName("amount")] public double Amount { get; set; }
        [JsonPropertyName("unit")] public string? Unit { get; set; }
    }

    private sealed class LoadJson
    {
        [JsonPropertyName("histamine_class")] public string? HistamineClass { get; set; }
        [JsonPropertyName("freshness_dependent")] public bool FreshnessDependent { get; set; }
        [JsonPropertyName("lactose")] public string? Lactose { get; set; }
        [JsonPropertyName("contains")] public string[]? Contains { get; set; }
        [JsonPropertyName("may_contain")] public string[]? MayContain { get; set; }
    }
}
