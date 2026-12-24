using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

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

    /// <summary>
    /// true = a bake whose filling nobody knows ("Blubberstrudel"): its dough is known, the line is
    /// not checked. See TraitMatcher.Fillings.cs.
    /// </summary>
    public bool OpenFilling { get; init; }

    /// <summary>
    /// The entries with what they bring to this line: the noodles of "Strudel ohne Ei mit
    /// glutenfreien Nudeln" have no gluten here, while <see cref="Entries"/> names them as they are.
    /// </summary>
    public IReadOnlyList<TraitEntry> EntriesInLine { get; init; } = Entries;

    /// <summary>What a plant substitute in the line may be made of, per food it stands for ("vegane <b>Schnitzel</b>" may be wheat protein).</summary>
    public IReadOnlyList<(TraitEntry Entry, FoodTraits May)> PlantMays { get; init; } = [];

    /// <summary>
    /// Pollen kinds of the line whose cross-reaction cooking removes (ADR 0071): a kind counts
    /// only when every matched entry that brings it marks it heat labile, so a heat-stable food
    /// in the same line (celery next to apple) keeps it stable. A kind the whole line carries
    /// that no single entry brings (added when the line is put together, e.g. generic nuts
    /// that may be hazelnut) is stable too.
    /// </summary>
    public FoodTraits HeatLabile
    {
        get
        {
            var labile = FoodTraits.None;
            var stable = FoodTraits.None;
            var brought = FoodTraits.None;
            foreach (var entry in Entries)
            {
                var (contains, may) = PollenKinds.Normalize(TreeNutKinds.Normalize(entry.Contains, entry.MayContain));
                var kinds = (contains | may) & PollenKinds.Kinds;
                brought |= kinds;
                labile |= entry.HeatLabile;
                stable |= kinds & ~entry.HeatLabile;
            }

            // Cooking the apple does nothing for the soy a vegan sausage may be made of.
            stable |= PlantMays.Aggregate(FoodTraits.None, (all, p) => all | p.May) & PollenKinds.Kinds;
            var line = (Contains | MayContain) & PollenKinds.Kinds;
            stable |= line & ~brought;
            return labile & ~stable & line;
        }
    }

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

    /// <summary>
    /// Word endings after a matched key that still make it the head of the word:
    /// plural and linking forms ("Band<b>nudel</b>n"), product forms ("Hühner<b>brühe</b>pulver") and
    /// forms of a vegetable ("<b>Lauch</b>stangen", "<b>Zwiebel</b>ringe", "<b>Knoblauch</b>knolle").
    /// </summary>
    private static readonly string[] HeadTails =
        ["", "n", "s", "e", "en", "er", "es", "pulver", "paste", "konzentrat", "granulat", "wuerfel", "wuerfeli",
         "stange", "stangen", "ringe", "knolle", "knollen"];

    private readonly IReadOnlyList<TraitQualifier> _qualifiers;
    private readonly IReadOnlyList<PlantSubstitute> _plantSubstitutes;

    /// <summary>Foods with an entry of their own for the gluten-free ware ("paniermehl glutenfrei").</summary>
    private readonly List<string> _crumbs;

    private TraitMatcher(
        IReadOnlyList<TraitEntry> entries, IReadOnlyList<TraitQualifier> qualifiers, IReadOnlyList<PlantSubstitute> plantSubstitutes)
    {
        Entries = entries;
        _qualifiers = qualifiers;
        _plantSubstitutes = plantSubstitutes;
        _crumbs = [.. entries.Where(e => e.Key.EndsWith(FreeBehind, StringComparison.Ordinal)).Select(e => e.Key[..^FreeBehind.Length])];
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

    /// <summary>
    /// Matches an ingredient: entries anywhere in the canonical name and the original line,
    /// qualifiers only outside alternatives.
    /// </summary>
    public TraitMatch Match(string canonicalName, string rawText) => Match(canonicalName, rawText, somethingFollows: false);

    /// <param name="canonicalName">The food.</param>
    /// <param name="rawText">The original line.</param>
    /// <param name="somethingFollows">The caller knows that the line went on behind the name.</param>
    private TraitMatch Match(string canonicalName, string rawText, bool somethingFollows)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        ArgumentNullException.ThrowIfNull(rawText);
        (canonicalName, rawText) = OfferedFreeWords.Drop(canonicalName, rawText);
        var name = SplitAsides(Respell(canonicalName));
        var line = SplitAsides(Respell(rawText));
        var (canonicalContent, rawContent) = (name.Content, line.Content);
        var written = $"{canonicalContent} {rawContent}";
        var text = Fold(written);
        var joined = Fold(JoinHyphens(written));
        var shape = LineShape.Of(name, line);
        shape = shape with { HasAsides = shape.HasAsides || somethingFollows };
        var found = WithoutMeatOfProteins(FindLongestMatches(text, joined, NameHeads(name), written, shape), text, name, line);
        var all = found.ToList();
        _ = found.RemoveAll(f => IsSettledCut(f, all, text) || IsPurposeBake(f, all, text, canonicalContent, rawContent)
            || IsMixtureOfPurposeBake(f, all, text, canonicalContent, rawContent));
        if (found.Count == 0)
        {
            return TraitMatch.Empty;
        }

        found = WithGrainRoles(
            found.ConvertAll(f => AsPurposeOfDough(f, all, text, canonicalContent, rawContent)), text, joined, canonicalContent, rawContent);
        found = WithNamedPulses(WithPoultrySausages(found, text, canonicalContent, rawContent), text, written, canonicalContent);
        var lineStart = Fold(canonicalContent) is { Length: > 0 } foldedName ? foldedName.Length + 1 : 0;
        var added = AddedFoods(name).Concat(AddedFoods(line, lineStart)).ToList();
        var segments = SegmentStarts(text, canonicalContent, rawContent);
        found = WithMarinade(found, text, lineStart, segments);
        List<int> foodStarts = [.. segments, .. added.Select(span => span.Start)];
        var foods = IngredientLine.Of(text, foodStarts, canonicalContent);

        var without = $"{name.Without} {line.Without}";
        var foldedWithout = Fold(without);
        var leftOutFoods = FindInText(without);
        var leftOut = Excludes(leftOutFoods);
        var settledForAdded = Excludes(leftOutFoods.FindAll(f => NamesTheAllergen(f, foldedWithout)));
        if (Occurrences(foldedWithout, "gluten", TraitMatchMode.Word).Any())
        {
            leftOut |= GrainKinds.WithKinds(FoodTraits.Gluten);
            settledForAdded |= GrainKinds.WithKinds(FoodTraits.Gluten);
        }

        // A substitute without gluten is not made of spelt or wheat protein either.
        var noWheat = leftOut.HasFlag(FoodTraits.Gluten) ? FoodTraits.Wheat : FoodTraits.None;

        List<(int Start, int End)> optional = [.. OptionalFoods(name, 0), .. OptionalFoods(line, lineStart)];
        var optionalQualifiers = QualifiersBehindOptional(name).Or(QualifiersBehindOptional(line));

        // Qualifiers only count for the ingredient itself, never inside an alternative:
        // "Hackfleisch oder veganes Hack" stays meat. Nor in what an "ohne … mit" adds, nor for another food.
        var ofLine = QualifiersIn($"{WithoutAlternatives(WithoutAdded(name))} {WithoutAlternatives(WithoutAdded(line))}");
        var (byFood, (removes, along, lactoseFree), plantMays) = QualifiedByFood(found, foods, name, line, lineStart, ofLine, noWheat);

        // The result names the entries as they are, so that a "vegane Wurst" still counts as checked.
        var asNamed = QualifiedWhereAdded(byFood, foods, added, noWheat, optional, optionalQualifiers);
        var counted = OnlyPossible(asNamed, optional, text);

        // "Vegane Suppe mit oder ohne Speck mit Käse": only the soup is certainly vegan, so the cheese keeps its milk next to what a vegan one may hold.
        var behindOptional = ofLine == default ? [] : BehindOptional(added, optional, lineStart);
        List<(int Start, int End)> outOfReach = [.. optional, .. behindOptional];
        var qualified = removes;
        FoodTraits Own((TraitEntry Entry, int End) f, FoodTraits traits)
        {
            return !IsAdded(f, behindOptional) && (f.Entry.Contains & qualified) != FoodTraits.None ? traits & ~along : traits;
        }

        var contains = counted.Aggregate(FoodTraits.None, (all, f) => all | Own(f, f.Entry.Contains));
        // "Rindfleisch", "Hackfleisch vom Rind": the species is named, so the generic "might be
        // pork" or "might be mammal meat" of the head word does not apply. Only within the part
        // of the line the species belongs to: in "Hähnchenbrust und Hackfleisch" the mince may
        // still be pork or beef (alpha-gal must not be hidden by a neighbour), and so may the
        // cutlet in "Schnitzel ohne Panade mit Hühnerbrühe".
        var named = NamedBySpecies(counted.FindAll(f => !IsAdded(f, added)), segments);
        var namedWhereAdded = NamedBySpecies(counted.FindAll(f => IsAdded(f, added)), foodStarts);
        var mays = counted.Zip(asNamed, (f, whole) =>
        {
            var own = MayOf(f, counted, text) & ~SettledByPlant(f, counted, foods);
            var isNamed = (IsAdded(f, added) ? namedWhereAdded : named).Contains(f.Entry);
            var plantMay = PlantSubstituteMayOf(f, counted, foods, IsAdded(f, outOfReach) ? ofLine.Removes : qualified) & ~(along | noWheat);
            if (plantMay != FoodTraits.None)
            {
                plantMays.Add((f.Entry, plantMay));
            }

            // What an optional food certainly holds is only possible here, but no species of the line settles it, and an
            // "ohne" in front ("Suppe ohne Fleisch mit oder ohne Speck") takes away no more than from a food behind a "mit".
            var traits = BakeMayOf(f, text, qualified) | plantMay
                | Own(f, isNamed ? own & ~(MeatKinds.All & ~whole.Entry.Contains) : own);
            return IsAdded(f, outOfReach)
                ? (IsOutOfReach: true, Traits: traits & ~WithoutAddedBack(leftOut, settledForAdded, [whole.Entry], FoodTraits.None))
                : (IsOutOfReach: false, Traits: traits);
        }).ToList();
        var may = mays.Aggregate(FoodTraits.None, (all, f) => all | f.Traits);
        // "Vegane Suppe mit oder ohne Parmesan": only the soup is certainly vegan.
        var mayBeAdded = mays.Where(f => f.IsOutOfReach).Aggregate(FoodTraits.None, (all, f) => all | f.Traits);
        if (lactoseFree && counted.Exists(f => IsAdded(f, outOfReach) && f.Entry.Lactose > LactoseLoad.None))
        {
            lactoseFree = false;
            counted = WithoutLactoseInFront(counted, outOfReach);
        }

        var lactose = counted.Max(f => f.Entry.Lactose);

        // "Tamari ohne Weizen": what the line explicitly excludes is not in it. "Nüsse ohne
        // Mandeln" excludes almonds only, not nuts as such; "ohne Nüsse" excludes every nut.
        // Excluded nuts leave the line for good. Any other excluded trait settles only what
        // the rest of the line leaves open ("may"); a trait the rest carries itself stays,
        // because several foods share it ("Vollkornbrot ohne Nüsse" keeps the nickel of the
        // whole grain, "Nüsse ohne Mandeln" the nickel of the other nuts).
        var addedToTheEnd = counted.Where(f => IsAddedToTheEnd(f, name, 0) || IsAddedToTheEnd(f, line, lineStart));
        var excluded = WithoutAddedBack(leftOut, settledForAdded, addedToTheEnd.Select(f => f.Entry), removes);
        var nuts = excluded & (FoodTraits.TreeNuts | TreeNutKinds.All);
        var kept = counted.Where(f => IsAdded(f, behindOptional)).Aggregate(FoodTraits.None, (all, f) => all | f.Entry.Contains) & ~nuts;
        removes = (removes | nuts) & ~kept;

        contains &= ~removes;
        may = ((may & ~(removes | excluded)) | mayBeAdded) & ~contains;
        (contains, may) = WithOpenNutFodmaps(PollenKinds.Normalize(TreeNutKinds.Normalize(contains, LegumeKinds.Settled(may), removes & ~mayBeAdded)), counted, text);
        return new TraitMatch(contains, may, lactoseFree ? LactoseLoad.None : lactose, lactoseFree, found.ConvertAll(f => f.Entry))
        {
            HeadEntries = [.. found.Where(f => IsHead(text, f.End) && SplitBakeAround(f, found, text) is null).Select(f => f.Entry).Distinct()],
            OpenFilling = HasOpenFilling(found, text, joined),
            EntriesInLine = counted.ConvertAll(f => f.Entry),
            PlantMays = plantMays,
        };
    }

    // ------------------------------------------------------------------
    // Matching
    // ------------------------------------------------------------------

    /// <summary>The matches of a text as written, for texts that need nothing but its entries.</summary>
    private List<(TraitEntry Entry, int End)> FindInText(string written) =>
        FindLongestMatches(Fold(written), Fold(JoinHyphens(written)), written: written);

    private List<(TraitEntry Entry, int End)> FindLongestMatches(
        string text, string? joined = null, List<(string Name, int Start)>? heads = null, string? written = null, LineShape? shape = null)
    {
        var gaps = NameGaps.Of(written ?? text, shape);

        var candidates = new List<(int Start, int End, int Rank, TraitEntry Entry)>();
        foreach (var entry in Entries.Where(e => e.After is null))
        {
            foreach (var start in Occurrences(text, entry.Key, entry.Mode)
                .Where(s => !IsRuledOut(entry, text, joined, s, gaps) && StandsTogether(entry, s, gaps.Loose)))
            {
                candidates.Add((ClaimStart(entry, text, joined, start, gaps), start + entry.Key.Length, RankOf(entry), entry));
            }
        }

        foreach (var (name, start) in heads ?? [])
        {
            candidates.AddRange(Entries.Where(e => e.Mode == TraitMatchMode.Name && e.Key == name)
                .Select(e => (start, start + e.Key.Length, e.Key.Length * 2, e)));
        }

        candidates.AddRange(BridgedCandidates(text, joined));
        candidates.AddRange(SplitBakeCandidates(text, joined ?? text, shape ?? new LineShape(0, 0, [text]), candidates));
        candidates.AddRange([.. FillingCandidates(text, joined ?? text, candidates)]);
        var accepted = new List<(int Start, int End)>();
        var result = new List<(TraitEntry Entry, int End)>();
        foreach (var (start, end, _, entry) in candidates.OrderByDescending(c => c.Rank).ThenBy(c => c.Start).ThenBy(c => c.Entry.After is null))
        {
            if (accepted.Any(a => start < a.End && a.Start < end))
            {
                continue;
            }

            accepted.Add((start, end));
            result.Add(WithoutMeatOfSpiceMix((entry, end), text, joined));
        }

        return WithPossibleDishes(result, text, joined, gaps);
    }

    /// <summary>True when a match ending at <paramref name="end"/> is the head of its word.</summary>
    private static bool IsHead(string text, int end)
    {
        var wordEnd = text.IndexOf(' ', end, StringComparison.Ordinal);
        var tail = text[end..(wordEnd < 0 ? text.Length : wordEnd)];
        return HeadTails.Contains(tail, StringComparer.Ordinal);
    }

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
                TraitMatchMode.Cuts => atWordStart && OnlyCutsRegex().IsMatch(text, end),
                TraitMatchMode.BeforeCut => atWordStart && BeforeCutRegex().IsMatch(text, end),
                TraitMatchMode.Name => false,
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
