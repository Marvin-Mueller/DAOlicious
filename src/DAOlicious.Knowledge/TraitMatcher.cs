using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>How a key must sit in a word of the ingredient text.</summary>
public enum TraitMatchMode
{
    /// <summary>The whole word (or several words for keys with spaces).</summary>
    Word = 0,

    /// <summary>Start of a word ("eier" in "Eiernudeln").</summary>
    Prefix = 1,

    /// <summary>End of a longer compound word ("hack" in "Rinderhack", not "Hack" alone).</summary>
    Suffix = 2,

    /// <summary>Anywhere inside a word ("weizen" in "Weizenmehl").</summary>
    Part = 3,
}

/// <summary>A substitution attached to a trait entry: it resolves exactly <see cref="Fixes"/>.</summary>
public sealed record TraitAlternative(
    string ToDisplay,
    string? ToCanonical,
    CookingContext Context,
    SubstitutionQuality Quality,
    string Note,
    FoodTraits FixesTraits,
    bool FixesHistamine,
    bool FixesLactose,
    /// <summary>Amount of the substitute per amount of the original; null = 1:1.</summary>
    double? Ratio = null,
    /// <summary>true = only for a line that is not the defining part of the dish.</summary>
    bool NotWhenDefining = false,
    /// <summary>The substitute in its own unit for originals in given units; null = none.</summary>
    IReadOnlyList<UnitSwap>? Units = null);

/// <summary>One curated entry of traits.json.</summary>
public sealed record TraitEntry(
    string Key,
    TraitMatchMode Mode,
    FoodTraits Contains,
    FoodTraits MayContain,
    LactoseLoad? Lactose,
    IReadOnlyList<TraitAlternative> Alternatives,
    /// <summary>true = names a non-pork animal species ("Rind", "Huhn"): cancels "may be pork or mammal meat".</summary>
    bool Species = false,
    /// <summary>true = a bare meat cut or dish ("Brust", "Steak"): a fish or plant protein right before it is no meat.</summary>
    bool Cut = false,
    /// <summary>true = a plant protein ("Tofu", "Seitan") that makes a following cut meat-free, like fish does.</summary>
    bool Protein = false,
    /// <summary>
    /// Key of the main entry this word variant inherits its substitutes from ("vollei" → "ei"):
    /// its alternatives here and its curated substitutions.json entries in <see cref="KnowledgeBase"/>.
    /// </summary>
    string? AlternativesOf = null);

/// <summary>
/// A qualifier such as "glutenfrei" or "vegan" that removes traits. <paramref name="RemovesAlong"/>
/// goes only from the entries that carry a trait of <paramref name="Removes"/>: gluten-free pasta
/// has no fructans either, the garlic in "Knoblauch-Baguette, glutenfrei" still does.
/// </summary>
public sealed record TraitQualifier(string Key, TraitMatchMode Mode, FoodTraits Removes, bool RemovesLactose,
    FoodTraits RemovesAlong = FoodTraits.None);

/// <summary>Result of matching one ingredient text.</summary>
public sealed record TraitMatch(
    FoodTraits Contains,
    FoodTraits MayContain,
    /// <summary>Lactose load from the matched entries; null when no entry says anything.</summary>
    LactoseLoad? Lactose,
    /// <summary>true = a qualifier like "laktosefrei" or "vegan" removes the lactose.</summary>
    bool LactoseFree,
    IReadOnlyList<TraitEntry> Entries)
{
    /// <summary>
    /// Entries that name the ingredient itself (the head of the compound, "Hafer<b>drink</b>"
    /// → "drink", not "hafer"). Only their alternatives are offered as substitutions.
    /// </summary>
    public IReadOnlyList<TraitEntry> HeadEntries { get; init; } = [];

    /// <summary>No trait found.</summary>
    public static readonly TraitMatch Empty = new(FoodTraits.None, FoodTraits.None, null, false, []);
}

/// <summary>
/// Finds food traits (allergens, diet) in an ingredient text using the curated word-part
/// knowledge base traits.json (ADR 0007). Pure and deterministic; used during ingest only.
///
/// German ingredient names are compounds ("Schweinehackfleisch", "Buchweizenmehl"), so keys
/// match parts of words. Of overlapping matches the longest wins: "buchweizen" swallows
/// "weizen", "kokosmilch" swallows "milch". Qualifiers ("glutenfrei", "vegan") remove traits,
/// but only outside alternatives ("Hackfleisch (oder vegane Alternative)" stays meat).
/// </summary>
public sealed partial class TraitMatcher
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>Words that introduce an alternative; qualifiers after them do not count.</summary>
    private static readonly string[] AlternativeMarkers = ["oder", "alternativ", "bzw", "ersatzweise", "statt", "z b", "zb"];

    /// <summary>
    /// Word endings after a matched key that still make it the head of the word:
    /// plural and linking forms ("Band<b>nudel</b>n"), product forms ("Hühner<b>brühe</b>pulver") and
    /// forms of a vegetable ("<b>Lauch</b>stangen", "<b>Zwiebel</b>ringe", "<b>Knoblauch</b>knolle").
    /// </summary>
    private static readonly string[] HeadTails =
        ["", "n", "s", "e", "en", "er", "es", "pulver", "paste", "konzentrat", "granulat", "wuerfel",
         "stange", "stangen", "ringe", "knolle", "knollen"];

    private readonly IReadOnlyList<TraitQualifier> _qualifiers;

    private TraitMatcher(IReadOnlyList<TraitEntry> entries, IReadOnlyList<TraitQualifier> qualifiers)
    {
        Entries = entries;
        _qualifiers = qualifiers;
    }

    /// <summary>All curated entries (for tests and documentation).</summary>
    public IReadOnlyList<TraitEntry> Entries { get; }

    /// <summary>Loads the embedded traits.json.</summary>
    public static TraitMatcher LoadEmbedded()
    {
        const string resourceName = "DAOlicious.Knowledge.data.traits.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses traits.json. Fail-fast on unknown trait or mode names.</summary>
    public static TraitMatcher LoadFromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<TraitFileRaw>(json, JsonOptions)
            ?? throw new InvalidOperationException("traits.json could not be deserialised.");

        var entries = (raw.Entries ?? []).ConvertAll(e =>
        {
            // Single tree nuts sit under "nuts": "Mandel" is nuts too, "Nüsse" may be any nut.
            // Likewise pork and mammal meat under "meat" (MeatKinds).
            var (nutContains, nutMay) = TreeNutKinds.Normalize(ParseTraits(e.Contains, e.Key), ParseTraits(e.May, e.Key));
            var (contains, may) = MeatKinds.Normalize(nutContains, nutMay, e.Species);
            return new TraitEntry(
                Fold(e.Key ?? throw new InvalidOperationException("Trait entry without key.")),
                ParseMode(e.Match, e.Key),
                contains,
                may,
                e.Lactose is null ? null : ParseEnum<LactoseLoad>(e.Lactose, e.Key),
                [.. (e.Alternatives ?? []).Select(a => ParseAlternative(a, e.Key))],
                e.Species, e.Cut, e.Protein,
                e.AlternativesOf is null ? null : Fold(e.AlternativesOf));
        });

        var qualifiers = (raw.Qualifiers ?? []).ConvertAll(q => new TraitQualifier(
            Fold(q.Key ?? throw new InvalidOperationException("Qualifier without key.")),
            ParseMode(q.Match, q.Key),
            MeatKinds.WithKinds(TreeNutKinds.WithKinds(ParseTraits(q.Removes, q.Key))),
            q.RemovesLactose,
            ParseTraits(q.RemovesAlong, q.Key)));

        return new TraitMatcher(InheritAlternatives(entries), qualifiers);
    }

    /// <summary>
    /// Word variants ("vollei", "jogurt") take the alternatives of their main entry after their
    /// own, so a swap is written once. Fail-fast on an unknown or chained main entry.
    /// </summary>
    private static List<TraitEntry> InheritAlternatives(List<TraitEntry> entries)
    {
        var byKey = entries.ToLookup(e => e.Key, StringComparer.Ordinal);
        return entries.ConvertAll(e =>
        {
            if (e.AlternativesOf is not { } of)
            {
                return e;
            }

            var main = byKey[of].FirstOrDefault()
                ?? throw new InvalidOperationException($"'{e.Key}': alternativesOf '{of}' is no entry.");
            return main.AlternativesOf is null
                ? e with { Alternatives = [.. e.Alternatives, .. main.Alternatives] }
                : throw new InvalidOperationException($"'{e.Key}': alternativesOf '{of}' must point to a main entry, not another variant.");
        });
    }

    /// <summary>
    /// Matches an ingredient: entries anywhere in the canonical name and the original line,
    /// qualifiers only outside alternatives.
    /// </summary>
    public TraitMatch Match(string canonicalName, string rawText)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        ArgumentNullException.ThrowIfNull(rawText);
        var (canonicalContent, canonicalWithout) = SplitAsides(canonicalName);
        var (rawContent, rawWithout) = SplitAsides(rawText);
        var text = Fold($"{canonicalContent} {rawContent}");
        var found = WithoutMeatOfProteinCuts(FindLongestMatches(text), text);
        if (found.Count == 0)
        {
            return TraitMatch.Empty;
        }

        // Qualifiers only count for the ingredient itself, never inside an alternative:
        // "Hackfleisch oder veganes Hack" stays meat.
        var qualifierText = $"{WithoutAlternatives(canonicalContent)} {WithoutAlternatives(rawContent)}";
        var removes = FoodTraits.None;
        var along = FoodTraits.None;
        var lactoseFree = false;
        foreach (var q in _qualifiers.Where(q => Occurrences(qualifierText, q.Key, q.Mode).Any()))
        {
            removes |= q.Removes;
            along |= q.RemovesAlong;
            lactoseFree |= q.RemovesLactose;
        }

        var qualified = removes;
        FoodTraits Own(TraitEntry e, FoodTraits traits)
        {
            return (e.Contains & qualified) != FoodTraits.None ? traits & ~along : traits;
        }

        var matched = found.ConvertAll(f => f.Entry);
        var contains = matched.Aggregate(FoodTraits.None, (all, e) => all | Own(e, e.Contains));
        // "Rindfleisch", "Hackfleisch vom Rind": the species is named, so the generic "might be
        // pork" or "might be mammal meat" of the head word does not apply. Only within the part
        // of the line the species belongs to: in "Hähnchenbrust und Hackfleisch" the mince may
        // still be pork or beef (alpha-gal must not be hidden by a neighbour).
        var named = NamedBySpecies(found, SegmentStarts(text, canonicalContent, rawContent));
        var may = found.Aggregate(FoodTraits.None, (all, f) =>
        {
            var own = MayOf(f, found, text);
            return all | Own(f.Entry, named.Contains(f.Entry) ? own & ~MeatKinds.All : own);
        });
        var loads = matched.Where(e => e.Lactose.HasValue).Select(e => e.Lactose!.Value).ToList();
        LactoseLoad? lactose = loads.Count == 0 ? null : loads.Max();

        // "Tamari ohne Weizen": what the line explicitly excludes is not in it. "Nüsse ohne
        // Mandeln" excludes almonds only, not nuts as such; "ohne Nüsse" excludes every nut.
        // Excluded nuts leave the line for good. Any other excluded trait settles only what
        // the rest of the line leaves open ("may"); a trait the rest carries itself stays,
        // because several foods share it ("Vollkornbrot ohne Nüsse" keeps the nickel of the
        // whole grain, "Nüsse ohne Mandeln" the nickel of the other nuts).
        var excluded = Excludes(FindLongestMatches(Fold($"{canonicalWithout} {rawWithout}")));
        removes |= excluded & (FoodTraits.TreeNuts | TreeNutKinds.All);

        contains &= ~removes;
        may &= ~(removes | excluded | contains);
        (contains, may) = TreeNutKinds.Normalize(contains, may, removes);
        return new TraitMatch(contains, may, lactoseFree ? LactoseLoad.None : lactose, lactoseFree, matched)
        {
            HeadEntries = [.. found.Where(f => IsHead(text, f.End)).Select(f => f.Entry).Distinct()],
        };
    }

    /// <summary>
    /// What one match may contain. A nut word that names no kind right after a named nut
    /// ("Cashew-Nüsse", "Macadamia Nüsse", "Haselnuss-Krokant") is that nut, not any nut:
    /// it does not add the other kinds as "depends on the product".
    /// </summary>
    private static FoodTraits MayOf((TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> all, string text)
    {
        var may = match.Entry.MayContain;
        var namesNoKind = match.Entry.Contains.HasFlag(FoodTraits.TreeNuts) && (match.Entry.Contains & TreeNutKinds.All) == FoodTraits.None;
        if (!namesNoKind)
        {
            return may;
        }

        var start = match.End - match.Entry.Key.Length;
        var afterNamedNut = all.Any(other =>
            (other.Entry.Contains & TreeNutKinds.All) != FoodTraits.None
            && (other.End == start || (other.End == start - 1 && text[other.End] == ' ')));
        return afterNamedNut ? may & ~TreeNutKinds.All : may;
    }

    /// <summary>Convenience overload for a single text.</summary>
    public TraitMatch Match(string text) => Match(text, string.Empty);

    // ------------------------------------------------------------------
    // Matching
    // ------------------------------------------------------------------

    private List<(TraitEntry Entry, int End)> FindLongestMatches(string text)
    {
        var candidates = new List<(int Start, int Length, TraitEntry Entry)>();
        foreach (var entry in Entries)
        {
            foreach (var start in Occurrences(text, entry.Key, entry.Mode))
            {
                candidates.Add((start, entry.Key.Length, entry));
            }
        }

        var accepted = new List<(int Start, int End)>();
        var result = new List<(TraitEntry Entry, int End)>();
        foreach (var (start, length, entry) in candidates.OrderByDescending(c => c.Length).ThenBy(c => c.Start))
        {
            var end = start + length;
            if (accepted.Any(a => start < a.End && a.Start < end))
            {
                continue;
            }

            accepted.Add((start, end));
            result.Add((entry, end));
        }

        return result;
    }

    /// <summary>True when a match ending at <paramref name="end"/> is the head of its word.</summary>
    private static bool IsHead(string text, int end)
    {
        var wordEnd = text.IndexOf(' ', end, StringComparison.Ordinal);
        var tail = text[end..(wordEnd < 0 ? text.Length : wordEnd)];
        return HeadTails.Contains(tail, StringComparer.Ordinal);
    }

    /// <summary>
    /// Separates asides from the ingredient: purposes ("Öl <b>zum Anbraten</b>") and replaced
    /// ingredients ("Tofu (<b>statt Hähnchen</b>)") are dropped; exclusions
    /// ("Tamari <b>ohne Weizen</b>") are returned separately because they remove traits.
    /// An aside runs to the next comma or parenthesis.
    /// </summary>
    private static (string Content, string Without) SplitAsides(string text)
    {
        var without = new StringBuilder();
        var content = AsideRegex().Replace(text, m =>
        {
            if (m.Groups["word"].Value.Equals("ohne", StringComparison.OrdinalIgnoreCase))
            {
                _ = without.Append(' ').Append(m.Groups["rest"].Value);
            }

            return " ";
        });
        return (content, without.ToString());
    }

    [GeneratedRegex(@"(?<![\p{L}])(?<word>zum|zur|statt|anstatt|anstelle|ohne)(?![\p{L}])(?<rest>[^,()]*)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AsideRegex();

    /// <summary>Start positions where <paramref name="key"/> occurs in the folded text in the given mode.</summary>
    private static IEnumerable<int> Occurrences(string text, string key, TraitMatchMode mode)
    {
        var index = text.IndexOf(key, StringComparison.Ordinal);
        while (index >= 0)
        {
            var end = index + key.Length;
            var atWordStart = index == 0 || text[index - 1] == ' ';
            var atWordEnd = end == text.Length || text[end] == ' ';
            var fits = mode switch
            {
                TraitMatchMode.Word => atWordStart && atWordEnd,
                TraitMatchMode.Prefix => atWordStart,
                TraitMatchMode.Suffix => atWordEnd && !atWordStart,
                TraitMatchMode.Part => true,
                _ => false,
            };
            if (fits)
            {
                yield return index;
            }

            index = text.IndexOf(key, index + 1, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Cuts the text at the first word that introduces an alternative and drops parentheses
    /// containing one ("Butter (oder vegane Margarine)"). Plain qualifiers like "(vegan)" stay.
    /// </summary>
    private static string WithoutAlternatives(string rawText)
    {
        var builder = new StringBuilder();
        var depth = 0;
        var group = new StringBuilder();
        foreach (var c in rawText)
        {
            if (c == '(')
            {
                depth++;
                continue;
            }

            if (c == ')' && depth > 0)
            {
                depth--;
                if (depth == 0)
                {
                    var inner = group.ToString();
                    if (!HasAlternativeMarker(Fold(inner)))
                    {
                        _ = builder.Append(' ').Append(inner).Append(' ');
                    }

                    _ = group.Clear();
                }

                continue;
            }

            _ = depth > 0 ? group.Append(c) : builder.Append(c);
        }

        var main = Fold(builder.ToString());
        var cut = AlternativeMarkers
            .Select(m => FirstWordIndex(main, m))
            .Where(i => i >= 0)
            .DefaultIfEmpty(main.Length)
            .Min();
        return main[..cut];
    }

    private static bool HasAlternativeMarker(string folded) =>
        AlternativeMarkers.Any(m => FirstWordIndex(folded, m) >= 0);

    private static int FirstWordIndex(string text, string word)
    {
        var padded = $" {text} ";
        var index = padded.IndexOf($" {word} ", StringComparison.Ordinal);
        return index < 0 ? -1 : index;
    }

    // ------------------------------------------------------------------
    // Text folding: lower case, umlauts to ae/oe/ue, accents removed,
    // every non-letter becomes a single space.
    // ------------------------------------------------------------------

#pragma warning disable CA1308 // lower case is intentional (matching key)
    /// <summary>Folds text for matching (public for tests and the knowledge-base tooling).</summary>
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lower = text.ToLowerInvariant()
            .Replace("ä", "ae", StringComparison.Ordinal)
            .Replace("ö", "oe", StringComparison.Ordinal)
            .Replace("ü", "ue", StringComparison.Ordinal)
            .Replace("ß", "ss", StringComparison.Ordinal);

        var builder = new StringBuilder(lower.Length);
        var lastWasSpace = true;
        foreach (var c in lower.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (c is >= 'a' and <= 'z')
            {
                _ = builder.Append(c);
                lastWasSpace = false;
            }
            else if (!lastWasSpace)
            {
                _ = builder.Append(' ');
                lastWasSpace = true;
            }
        }

        return builder.ToString().TrimEnd();
    }
#pragma warning restore CA1308
}
