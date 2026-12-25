using System.Text.Json;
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

/// <summary>Parsing of traits.json (fail-fast on unknown names), word variants resolved.</summary>
public sealed partial class TraitMatcher
{
    /// <summary>Parses traits.json. Fail-fast on unknown trait or mode names.</summary>
    public static TraitMatcher LoadFromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<TraitFileRaw>(json, JsonOptions)
            ?? throw new InvalidOperationException("traits.json could not be deserialised.");

        var entries = (raw.Entries ?? []).ConvertAll(e =>
        {
            // Single tree nuts sit under "nuts": "Mandel" is nuts too, "Nüsse" may be any nut.
            // Likewise the single pulses under "legumes" (LegumeKinds), pork and mammal meat under "meat" (MeatKinds).
            var (nutContains, nutMay) = LegumeKinds.Normalize(TreeNutKinds.Normalize(ParseTraits(e.Contains, e.Key), ParseTraits(e.May, e.Key)));
            var (contains, may) = MeatKinds.Normalize(nutContains, nutMay, e.Species);
            return new TraitEntry(
                Fold(e.Key ?? throw new InvalidOperationException("Trait entry without key.")),
                ParseMode(e.Match, e.Key),
                contains,
                may,
                e.Lactose is null ? null : ParseEnum<LactoseLoad>(e.Lactose, e.Key),
                [.. (e.Alternatives ?? []).Select(a => ParseAlternative(a, e.Key))],
                e.Species, e.Cut, e.Protein, HeatLabile(e, PollenKinds.Normalize(contains, may)),
                e.AlternativesOf is null ? null : Fold(e.AlternativesOf),
                e.ByTitle, e.Sausage, e.Bridges, e.Fruit, e.Bake, e.Coating,
                e.NotBefore?.ConvertAll(Fold), e.HyphenBefore?.ConvertAll(Fold), e.Mixture, e.Together, e.Component,
                e.Grain is null ? GrainRole.None : ParseEnum<GrainRole>(e.Grain, e.Key),
                After(e, raw.Entries ?? []), e.SpansBefore?.ConvertAll(Fold), e.AllergensOpen, e.MeatForm, e.MeatFree, e.Substitute, e.EndsName, e.Foreign, e.EndsLine, e.OneFruit,
                LegumeKinds.Normalize((FoodTraits.None, ParseTraits(e.MayGlutenFree, e.Key))).MayContain);
        });

        var qualifiers = (raw.Qualifiers ?? []).ConvertAll(q => new TraitQualifier(
            Fold(q.Key ?? throw new InvalidOperationException("Qualifier without key.")),
            ParseMode(q.Match, q.Key),
            TraitFamilies.WithKinds(ParseTraits(q.Removes, q.Key)),
            q.RemovesLactose,
            ParseTraits(q.RemovesAlong, q.Key)));

        var plantSubstitutes = (raw.PlantSubstitutes ?? []).ConvertAll(p => new PlantSubstitute(
            ParseTraits(p.Replaces, "plantSubstitutes"),
            LegumeKinds.Normalize((FoodTraits.None, TreeNutKinds.WithKinds(ParseTraits(p.May, "plantSubstitutes")))).MayContain,
            p.Keys?.ConvertAll(Fold),
            p.NotKeys?.ConvertAll(Fold) ?? [],
            ParseTraits(p.Binders, "plantSubstitutes"),
            p.Flavoured,
            p.Bakes,
            p.Words?.ConvertAll(Fold),
            p.WholeWords?.ConvertAll(Fold)));

        return new TraitMatcher(InheritAlternatives(entries), qualifiers, plantSubstitutes);
    }

    /// <summary>
    /// Word variants ("vollei", "jogurt") take the alternatives of their main entry after their
    /// own, so a swap is written once. A second match mode of the same key ("Apfelkuchen" next to
    /// "Kuchen") points to its own key. Fail-fast on an unknown or chained main entry.
    /// </summary>
    private static List<TraitEntry> InheritAlternatives(List<TraitEntry> entries)
    {
        var byKey = entries.ToLookup(e => e.Key, StringComparer.Ordinal);
        return entries.ConvertAll(e =>
        {
            if (e.AlternativesOf is not { } of)
            {
                return e.Bridges ? throw new InvalidOperationException($"'{e.Key}': bridges needs alternativesOf.") : e;
            }

            var main = byKey[of].Where(m => m.AlternativesOf != of).ToList() switch
            {
                [var only] => only,
                [] => throw new InvalidOperationException($"'{e.Key}': alternativesOf '{of}' is no entry."),
                _ => throw new InvalidOperationException($"'{e.Key}': alternativesOf '{of}' names more than one entry."),
            };
            return (main.AlternativesOf, e.Bridges && !e.Key.EndsWith(of, StringComparison.Ordinal)) switch
            {
                (null, false) => e with
                {
                    Alternatives = [.. e.Alternatives, .. main.Alternatives],
                    MayGlutenFree = e.MayGlutenFree | main.MayGlutenFree,
                },
                (null, true) => throw new InvalidOperationException($"'{e.Key}': bridges needs a key ending in its alternativesOf '{of}'."),
                _ => throw new InvalidOperationException($"'{e.Key}': alternativesOf '{of}' must point to a main entry, not another variant."),
            };
        });
    }

    // ------------------------------------------------------------------
    // Parsing helpers
    // ------------------------------------------------------------------

    private static TraitAlternative ParseAlternative(AlternativeRaw raw, string? key)
    {
        var fixes = raw.Fixes ?? throw new InvalidOperationException($"Alternative for '{key}' without fixes.");
        var traits = TraitFamilies.WithKinds(ParseTraits([.. fixes.Where(f => f is not "Histamine" and not "Lactose")], key));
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

    /// <summary>The foods an entry holds behind; other forms of the word take the list of their main entry.</summary>
    private static List<string>? After(EntryRaw entry, List<EntryRaw> all) =>
        entry.AfterOf is null
            ? entry.After?.ConvertAll(Fold)
            : all.Find(e => e.Key == entry.AfterOf && e.After is not null)?.After!.ConvertAll(Fold)
                ?? throw new InvalidOperationException($"'{entry.Key}': afterOf '{entry.AfterOf}' has no after list.");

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
        [property: JsonPropertyName("entries")] List<EntryRaw>? Entries,
        [property: JsonPropertyName("plantSubstitutes")] List<PlantSubstituteRaw>? PlantSubstitutes = null);

    private sealed record PlantSubstituteRaw(
        [property: JsonPropertyName("replaces")] List<string>? Replaces,
        [property: JsonPropertyName("may")] List<string>? May,
        [property: JsonPropertyName("keys")] List<string>? Keys = null,
        [property: JsonPropertyName("notKeys")] List<string>? NotKeys = null,
        [property: JsonPropertyName("binders")] List<string>? Binders = null,
        [property: JsonPropertyName("flavoured")] bool Flavoured = false,
        [property: JsonPropertyName("bakes")] bool Bakes = false,
        [property: JsonPropertyName("words")] List<string>? Words = null,
        [property: JsonPropertyName("wholeWords")] List<string>? WholeWords = null);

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
        [property: JsonPropertyName("heatLabile")] List<string>? HeatLabile = null,
        [property: JsonPropertyName("alternativesOf")] string? AlternativesOf = null,
        [property: JsonPropertyName("byTitle")] bool ByTitle = false,
        [property: JsonPropertyName("sausage")] bool Sausage = false,
        [property: JsonPropertyName("bridges")] bool Bridges = false,
        [property: JsonPropertyName("fruit")] bool Fruit = false,
        [property: JsonPropertyName("bake")] bool Bake = false,
        [property: JsonPropertyName("coating")] bool Coating = false,
        [property: JsonPropertyName("notBefore")] List<string>? NotBefore = null,
        [property: JsonPropertyName("hyphenBefore")] List<string>? HyphenBefore = null,
        [property: JsonPropertyName("after")] List<string>? After = null,
        [property: JsonPropertyName("afterOf")] string? AfterOf = null,
        [property: JsonPropertyName("mixture")] bool Mixture = false,
        [property: JsonPropertyName("together")] bool Together = false,
        [property: JsonPropertyName("component")] bool Component = false,
        [property: JsonPropertyName("grain")] string? Grain = null,
        [property: JsonPropertyName("spansBefore")] List<string>? SpansBefore = null,
        [property: JsonPropertyName("allergensOpen")] bool AllergensOpen = false,
        [property: JsonPropertyName("meatForm")] bool MeatForm = false,
        [property: JsonPropertyName("meatFree")] bool MeatFree = false,
        [property: JsonPropertyName("substitute")] bool Substitute = false,
        [property: JsonPropertyName("endsName")] bool EndsName = false,
        [property: JsonPropertyName("foreign")] bool Foreign = false,
        [property: JsonPropertyName("endsLine")] bool EndsLine = false,
        [property: JsonPropertyName("oneFruit")] bool OneFruit = false,
        [property: JsonPropertyName("mayGlutenFree")] List<string>? MayGlutenFree = null);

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
