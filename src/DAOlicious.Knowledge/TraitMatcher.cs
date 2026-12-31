using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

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
        _keys = new KeyIndex(entries);
        _nameEntries = [.. entries.Where(e => e.Mode == TraitMatchMode.Name)];
        _bridges = [.. entries.Where(e => e.Bridges)];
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
        (canonicalName, rawText) = SplitCherryNames.NameMeasuredSpirit(canonicalName, rawText);
        (canonicalName, rawText) = OfferedFreeWords.Drop(canonicalName, Crescents.AsSettled(canonicalName, rawText));
        var name = SplitAsides(Respell(canonicalName));
        var line = SplitAsides(Respell(rawText));
        var (canonicalContent, rawContent) = (name.Content, line.Content);
        var written = $"{canonicalContent} {rawContent}";
        var text = Fold(written);
        var joined = Fold(JoinHyphens(written));
        var shape = LineShape.Of(name, line);
        shape = shape with { HasAsides = shape.HasAsides || somethingFollows };
        var found = WithoutMeatOfProteins(FindLongestMatches(text, joined, NameHeads(name), written, shape), text, name, line);
        var lineStart = Fold(canonicalContent) is { Length: > 0 } foldedName ? foldedName.Length + 1 : 0;
        List<(int Start, int End)> freeWords = [.. FreeWordSpans(name, 0), .. FreeWordSpans(line, lineStart)];
        _ = found.RemoveAll(f => IsAdded(f, freeWords));
        var all = found.ToList();
        var texts = new LineTexts(canonicalContent, rawContent);
        _ = found.RemoveAll(f => IsSettledCut(f, all, text) || IsPurposeBake(f, all, text, texts)
            || IsMixtureOfPurposeBake(f, all, text, texts));
        if (found.Count == 0)
        {
            return TraitMatch.Empty;
        }

        found = WithGrainRoles(
            WithPorridge(found, texts).ConvertAll(f => AsPurposeOfDough(WithSwapOnlyForPastry(f, text, joined), all, text, texts)), text, joined, texts);
        found = WithNamedPulses(WithPoultrySausages(found, text, canonicalContent, rawContent), text, written, canonicalContent);
        var added = AddedFoods(name).Concat(AddedFoods(line, lineStart)).ToList();
        var segments = SegmentStarts(text, canonicalContent, rawContent);
        List<PreparedSpan> prepared = [.. PreparedSpans(name, 0), .. PreparedSpans(line, lineStart)];
        found = WithNamedFruit(WithMarinade(found, text, lineStart, segments, prepared), text, written, segments);
        List<int> foodStarts = [.. segments, .. added.Select(span => span.Start)];
        var foods = IngredientLine.Of(text, written, foodStarts, canonicalContent);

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

        if (LeavesOutAllFruit(foldedWithout))
        {
            leftOut |= FoodTraits.LtpFoods;
        }

        // A substitute without gluten is not made of spelt or wheat protein either.
        var noWheat = leftOut.HasFlag(FoodTraits.Gluten) ? FoodTraits.Wheat : FoodTraits.None;

        List<(int Start, int End)> optional = [.. OptionalFoods(name, 0), .. OptionalFoods(line, lineStart)];
        var optionalQualifiers = QualifiersBehindOptional(name).Or(QualifiersBehindOptional(line));

        // Qualifiers only count for the ingredient itself, never inside an alternative:
        // "Hackfleisch oder veganes Hack" stays meat. Nor in what an "ohne … mit" adds, nor for another food.
        var ofLine = QualifiersIn($"{WithoutAlternatives(WithoutAdded(name))} {WithoutAlternatives(WithoutAdded(line))}");
        var (byFood, (removes, along, lactoseFree), plantMays) = QualifiedByFood(found, foods, name, line, lineStart, ofLine, noWheat);
        byFood = QualifiedAsPrepared(byFood, foods, prepared, noWheat);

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
        var excluded = WithoutAddedBack(leftOut, settledForAdded, addedToTheEnd.Select(f => f.Entry), removes)
            & ~(LeavesOutAllFruit(foldedWithout) ? FoodTraits.None : StillOpen(counted.ConvertAll(f => f.Entry), leftOutFoods.ConvertAll(f => f.Entry)));
        var nuts = excluded & (FoodTraits.TreeNuts | TreeNutKinds.All);
        var kept = counted.Where(f => IsAdded(f, behindOptional)).Aggregate(FoodTraits.None, (all, f) => all | f.Entry.Contains) & ~nuts;
        removes = (removes | nuts) & ~kept;

        contains &= ~removes;
        may = ((may & ~(removes | excluded)) | mayBeAdded | (GlutenWithoutWheat(counted, prepared) & ~removes)) & ~contains;
        (contains, may) = WithOpenNutFodmaps(PollenKinds.Normalize(TreeNutKinds.Normalize(contains, LegumeKinds.Settled(may), removes & ~mayBeAdded)), counted, text);
        return new TraitMatch(contains, may, lactoseFree ? LactoseLoad.None : lactose, lactoseFree, found.ConvertAll(f => f.Entry))
        {
            HeadEntries = [.. found.Where(f => IsHead(text, f.End) && SplitBakeAround(f, found, text) is null).Select(f => f.Entry).Distinct()],
            OpenFilling = HasOpenFilling(found, text, joined),
            EntriesInLine = counted.ConvertAll(f => f.Entry),
            PlantMays = plantMays,
        };
    }
}
