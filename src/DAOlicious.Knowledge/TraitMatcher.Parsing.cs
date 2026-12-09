using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// A qualifier such as "glutenfrei" or "vegan" that removes traits. <paramref name="RemovesAlong"/>
/// goes only from the entries that carry a trait of <paramref name="Removes"/>: gluten-free pasta
/// has no fructans either, the garlic in "Knoblauch-Baguette, glutenfrei" still does.
/// </summary>
public sealed record TraitQualifier(string Key, TraitMatchMode Mode, FoodTraits Removes, bool RemovesLactose,
    FoodTraits RemovesAlong = FoodTraits.None);

/// <summary>Parsing of traits.json (fail-fast on unknown names).</summary>
public sealed partial class TraitMatcher
{
    // ------------------------------------------------------------------
    // Parsing helpers
    // ------------------------------------------------------------------

    private static TraitAlternative ParseAlternative(AlternativeRaw raw, string? key)
    {
        var fixes = raw.Fixes ?? throw new InvalidOperationException($"Alternative for '{key}' without fixes.");
        var traits = MeatKinds.WithKinds(TreeNutKinds.WithKinds(ParseTraits([.. fixes.Where(f => f is not "Histamine" and not "Lactose")], key)));
        return new TraitAlternative(
            raw.ToDisplay ?? throw new InvalidOperationException($"Alternative for '{key}' without toDisplay."),
            raw.ToCanonical,
            raw.Context is null ? CookingContext.Any : ParseEnum<CookingContext>(raw.Context, key),
            raw.Quality is null ? SubstitutionQuality.Acceptable : ParseEnum<SubstitutionQuality>(raw.Quality, key),
            raw.Note ?? string.Empty,
            traits,
            fixes.Contains("Histamine"),
            fixes.Contains("Lactose"),
            SubstitutionRatio.Parse(raw.Ratio, key, raw.ToDisplay),
            raw.NotWhenDefining ?? false,
            SubstitutionUnits.Parse(raw.PerUnit, key, raw.ToDisplay));
    }

    /// <summary>Parses a list of trait names; fail-fast on unknown names.</summary>
    internal static FoodTraits ParseTraits(IEnumerable<string>? names, string? key)
    {
        var result = FoodTraits.None;
        foreach (var name in names ?? [])
        {
            result |= ParseEnum<FoodTraits>(name, key);
        }

        return result;
    }

    /// <summary>
    /// Pollen kinds the entry marks as heat labile (ADR 0071). Only pollen kinds the entry
    /// carries: a typo would otherwise lift a food in stage 2 that the data never meant.
    /// </summary>
    private static FoodTraits HeatLabile(EntryRaw entry, (FoodTraits Contains, FoodTraits MayContain) carried)
    {
        var labile = ParseTraits(entry.HeatLabile, entry.Key);
        return (labile & ~((carried.Contains | carried.MayContain) & PollenKinds.Kinds)) == FoodTraits.None
            ? labile
            : throw new InvalidOperationException($"heatLabile of '{entry.Key}' names a trait that is no pollen kind of the entry.");
    }

    private static TraitMatchMode ParseMode(string? mode, string? key) =>
        ParseEnum<TraitMatchMode>(mode ?? "part", key);

    private static T ParseEnum<T>(string value, string? key)
        where T : struct, Enum =>
        Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw new InvalidOperationException(
                $"Unknown {typeof(T).Name} value '{value}' for '{key}'. Valid: {string.Join(", ", Enum.GetNames<T>())}");

    // ------------------------------------------------------------------
    // Raw DTOs
    // ------------------------------------------------------------------

    private sealed record TraitFileRaw(
        [property: JsonPropertyName("qualifiers")] List<QualifierRaw>? Qualifiers,
        [property: JsonPropertyName("entries")] List<EntryRaw>? Entries);

    private sealed record QualifierRaw(
        [property: JsonPropertyName("key")] string? Key,
        [property: JsonPropertyName("match")] string? Match,
        [property: JsonPropertyName("removes")] List<string>? Removes,
        [property: JsonPropertyName("removesLactose")] bool RemovesLactose,
        [property: JsonPropertyName("removesAlong")] List<string>? RemovesAlong);

    private sealed record EntryRaw(
        [property: JsonPropertyName("key")] string? Key,
        [property: JsonPropertyName("match")] string? Match,
        [property: JsonPropertyName("contains")] List<string>? Contains,
        [property: JsonPropertyName("may")] List<string>? May,
        [property: JsonPropertyName("lactose")] string? Lactose,
        [property: JsonPropertyName("note")] string? Note,
        [property: JsonPropertyName("alternatives")] List<AlternativeRaw>? Alternatives,
        [property: JsonPropertyName("species")] bool Species = false,
        [property: JsonPropertyName("cut")] bool Cut = false,
        [property: JsonPropertyName("protein")] bool Protein = false,
        [property: JsonPropertyName("heatLabile")] List<string>? HeatLabile = null);

    private sealed record AlternativeRaw(
        [property: JsonPropertyName("toDisplay")] string? ToDisplay,
        [property: JsonPropertyName("toCanonical")] string? ToCanonical,
        [property: JsonPropertyName("context")] string? Context,
        [property: JsonPropertyName("quality")] string? Quality,
        [property: JsonPropertyName("note")] string? Note,
        [property: JsonPropertyName("fixes")] List<string>? Fixes,
        [property: JsonPropertyName("ratio")] double? Ratio = null,
        [property: JsonPropertyName("notWhenDefining")] bool? NotWhenDefining = null,
        [property: JsonPropertyName("perUnit")] List<SubstitutionUnits.Raw>? PerUnit = null);
}
