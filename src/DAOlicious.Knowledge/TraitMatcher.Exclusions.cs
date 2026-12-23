using System.Text;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Where an exclusion ends: "Müsli ohne Nüsse mit Mandeln" leaves the other nuts out and holds
/// almonds, so what a later "mit" names is in the food.
/// </summary>
public sealed partial class TraitMatcher
{
    private const string With = @"(?<![\p{L}])mit(?![\p{L}])";

    /// <summary>Words that offer another food instead, folded.</summary>
    internal static readonly string[] ChoiceMarkers = ["oder", "alternativ", "bzw", "ersatzweise", "wahlweise"];

    /// <summary>Words that introduce an alternative, folded; qualifiers after them do not count.</summary>
    private static readonly string[] AlternativeMarkers = [.. ChoiceMarkers, "statt", "z b", "zb", "mit ohne"];

    /// <summary>What separates the foods of a list as written: every alternative, "und", "mit" and signs.</summary>
    private static readonly Regex ListWordRegex = new(
        @"(?<![\p{L}])(?:und|sowie|mit|"
        + string.Join('|', AlternativeMarkers.Select(m => m.Replace(" ", @"[^\p{L}]+", StringComparison.Ordinal)))
        + @")(?![\p{L}])|[;&+/]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// Words that exclude an allergen as such, folded. Any other excluded word is one product with it:
    /// "ohne Butter" says nothing about the milk in a chocolate, "ohne Milch" does.
    /// </summary>
    private static readonly HashSet<string> AllergenWords =
    [
        "milch", "kuhmilch", "milchprodukt", "milchprodukte", "ei", "eier", "huehnerei", "huehnereier",
        "weizen", "soja", "sellerie", "senf", "sesam", "lupine", "lupinen", "fisch", "fische",
        "krebstiere", "krustentiere", "weichtiere", "muscheln", "meeresfruechte", "sulfit", "sulfite", "schwefeldioxid", "alkohol",
        "erdnuss", "erdnuesse", "nuss", "nuesse", "schalenfruechte", "mandel", "mandeln", "haselnuss", "haselnuesse",
        "walnuss", "walnuesse", "cashew", "cashews", "cashewnuesse", "cashewkerne", "pekannuss", "pekannuesse",
        "paranuss", "paranuesse", "pistazie", "pistazien", "macadamia", "macadamias", "macadamianuesse",
        "fleisch", "schwein", "schweinefleisch",
    ];

    /// <summary>
    /// "Kasein- und glutenfreies Brot" leaves both out, so the first part gets the "frei" it shares.
    /// Casein only: it is never a food of its own, while "Ei- und glutenfreie Nudeln" may hold egg, and
    /// gluten taken out of a bread this way would lose the wheat starch it may still hold.
    /// </summary>
    private static string WithWholeFreeWords(string text) => SharedFreeRegex().Replace(text, "$1frei");

    [GeneratedRegex(@"(?<!\p{L})([kc]asein)-(?=(?:" + And + @"\p{L}+-)*" + And + @"\p{L}+-?frei(?:e[mnrs]?)?(?!\p{L}))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SharedFreeRegex();

    private const string And = @"\s*(?:,|/|&|\+|(?:und|sowie|u\.)(?!\p{L}))\s*";

    private const string AsideWord = @"(?<![\p{L}])(?:zum|zur|statt|anstatt|anstelle)(?![\p{L}])";

    /// <summary>"ohne …" up to the next comma, parenthesis, other aside or "mit" ("und mit", "dafür mit").</summary>
    private const string ExclusionPattern =
        @"(?<![\p{L}]|mit/)ohne(?![\p{L}])(?<without>[^,()]*?)(?=" + With + "|" + AsideWord + @"|[,()]|\z)";

    /// <summary>One text of a line without its asides.</summary>
    /// <param name="Content">What is in the food.</param>
    /// <param name="Without">What it leaves out.</param>
    /// <param name="ExcludedAt">Where in <paramref name="Content"/> the first exclusion stood; null = none.</param>
    /// <param name="HasAsides">The line says more than its content does.</param>
    private readonly record struct AsideSplit(string Content, string Without, int? ExcludedAt, bool HasAsides)
    {
        /// <summary>The food itself: what stands in front of the first exclusion.</summary>
        public string InFront => ExcludedAt is { } at ? Content[..at] : Content;
    }

    /// <summary>
    /// Separates asides from the ingredient: purposes ("Öl <b>zum Anbraten</b>") and replaced
    /// ingredients ("Tofu (<b>statt Hähnchen</b>)") are dropped; exclusions
    /// ("Tamari <b>ohne Weizen</b>") are returned separately because they remove traits.
    /// An aside runs to the next comma or parenthesis, an exclusion also ends at a "mit"
    /// ("Brot ohne Zucker <b>mit Haselnüssen</b>": the nuts are in it).
    /// </summary>
    private static AsideSplit SplitAsides(string text)
    {
        var content = new StringBuilder();
        var without = new StringBuilder();
        int? excludedAt = null;
        var position = 0;
        foreach (Match aside in AsideRegex().Matches(text))
        {
            _ = content.Append(text, position, aside.Index - position);
            position = aside.Index + aside.Length;
            if (aside.Groups["without"] is { Success: true } excluded)
            {
                excludedAt ??= content.Length;
                _ = without.Append(' ').Append(excluded.Value);
            }

            _ = content.Append(' ');
        }

        return new(content.Append(text, position, text.Length - position).ToString(), without.ToString(), excludedAt, position > 0);
    }

    /// <summary>
    /// The name without what it leaves out ("tomatensauce ohne zucker" → "tomatensauce"), for lists
    /// that rate a name by its last word: that word must not be the excluded food.
    /// </summary>
    public static string WithoutExclusions(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var split = SplitAsides(name);
        if (split.ExcludedAt is null)
        {
            return name;
        }

        var rest = string.Join(' ', split.Content.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return rest.Length > 0 ? rest : name;
    }

    /// <summary>
    /// What stays excluded once the foods named after the "mit" are taken into account. A nut or
    /// meat that names no kind also brings back what it may be: "ohne Fleisch mit Wurst" may be pork.
    /// "ohne Mandeln mit Nüssen" still holds no almonds, because only that kind was excluded, and
    /// "ohne Butter mit veganer Butter" no milk, because a qualifier took it from the added food.
    /// What an added food may contain is settled only by an allergen that is excluded as such
    /// (<paramref name="settled"/>): "ohne Schinken mit Hackfleisch" may still be pork.
    /// </summary>
    private static FoodTraits WithoutAddedBack(
        FoodTraits excluded, FoodTraits settled, IEnumerable<TraitEntry> added, FoodTraits removed)
    {
        const FoodTraits groups = FoodTraits.TreeNuts | FoodTraits.Meat;
        return added.Aggregate(excluded, (left, entry) =>
        {
            var contains = entry.Contains & ~removed;
            return left & ~((contains & excluded & groups) != FoodTraits.None
                ? contains | entry.MayContain
                : contains | (entry.MayContain & ~settled));
        });
    }

    /// <summary>True when the excluded word is the allergen itself ("Milch"), not a product with it ("Butter").</summary>
    private static bool NamesTheAllergen((TraitEntry Entry, int End) match, string without)
    {
        var start = without.LastIndexOf(' ', match.End - match.Entry.Key.Length, StringComparison.Ordinal) + 1;
        var end = without.IndexOf(' ', match.End, StringComparison.Ordinal);
        return AllergenWords.Contains(without[start..(end < 0 ? without.Length : end)]);
    }

    /// <summary>
    /// True for a food behind the first "mit" after an "ohne", to the end of the name or the line
    /// that starts at <paramref name="offset"/>. The food in front of the "ohne" is not added.
    /// </summary>
    private static bool IsAddedToTheEnd((TraitEntry Entry, int End) match, AsideSplit part, int offset)
    {
        if (part.ExcludedAt is not { } from || AddedRegex().Match(part.Content, from) is not { Success: true } with)
        {
            return false;
        }

        var start = match.End - match.Entry.Key.Length;
        return start >= offset + Fold(part.Content[..with.Index]).Length && match.End <= offset + Fold(part.Content).Length;
    }

    /// <summary>
    /// The words that name a food of the line; the food in front of an "ohne" keeps its name when a
    /// "mit" follows ("filet ohne butter mit käse" is a filet, although the name ends in the cheese), and so
    /// does the food in front of a "mit oder ohne".
    /// </summary>
    private static List<(string Name, int Start)> NameHeads(AsideSplit name)
    {
        var heads = NameHeads(name.Content);
        List<string> inFront = [];
        if (name.ExcludedAt is not null)
        {
            inFront.Add(name.InFront);
        }

        if (OptionalRegex().Match(name.Content) is { Success: true, Index: > 0 } optional)
        {
            inFront.Add(name.Content[..optional.Index]);
        }

        return inFront.Count == 0 ? heads : [.. heads.Union(inFront.SelectMany(NameHeads))];
    }

    private static bool IsAdded((TraitEntry Entry, int End) match, List<(int Start, int End)> added)
    {
        var start = match.End - match.Entry.Key.Length;
        return added.Any(span => span.Start <= start && start < span.End);
    }

    /// <summary>
    /// The text without what an "ohne … mit" adds, up to the next comma or parenthesis: a
    /// qualifier there describes the added food only ("Schnitzel ohne Panade mit veganer Sauce").
    /// An alternative among the added foods stays marked, because a qualifier behind it counts for
    /// that alternative only ("ohne Ei, mit Butter oder Margarine (vegan)").
    /// </summary>
    private static string WithoutAdded(AsideSplit part) =>
        part.ExcludedAt is { } from
            ? AddedRegex().Replace(part.Content, m => HasAlternativeMarker(Fold(m.Value)) ? $" {AlternativeMarkers[0]} " : " ", -1, from)
            : part.Content;

    /// <summary>
    /// The matches, with a qualifier behind the "mit" that follows an "ohne" applied to the food it
    /// stands with and to no other: "Quiche ohne Speck mit veganer Sahne und Käse" holds the milk of
    /// the cheese and of the quiche, not of the cream.
    /// </summary>
    private List<(TraitEntry Entry, int End)> QualifiedWhereAdded(
        List<(TraitEntry Entry, int End)> found, IngredientLine foods, List<(int Start, int End)> added, FoodTraits settled)
    {
        var spans = added
            .Select(span => (Span: span, Qualifiers: QualifiersIn(foods.Text[span.Start..span.End])))
            .Where(food => food.Qualifiers != default)
            .ToList();
        return spans.Count == 0 ? found : found.ConvertAll(f =>
        {
            var (removes, along, lactoseFree) = spans.Find(food => IsAdded(f, [food.Span])).Qualifiers;
            var gone = (f.Entry.Contains & removes) != FoodTraits.None ? removes | along : removes;
            var (contains, may) = TreeNutKinds.Normalize(f.Entry.Contains & ~gone, f.Entry.MayContain & ~gone, removes);
            return (f.Entry with
            {
                Contains = contains,
                MayContain = may | BakeMayOf(f, foods.Text, removes)
                    | (PlantSubstituteMayOf(f, found, foods, removes) & ~(along | settled)),
                Lactose = lactoseFree && f.Entry.Lactose is not null ? LactoseLoad.None : f.Entry.Lactose,
            }, f.End);
        });
    }

    /// <summary>Where the foods an "ohne … mit" adds stand in the folded text that starts at <paramref name="offset"/>.</summary>
    private static List<(int Start, int End)> AddedFoods(AsideSplit part, int offset = 0)
    {
        var foods = OptionalFoods(part, offset);
        if (part.ExcludedAt is not { } from)
        {
            return foods;
        }

        foreach (Match match in AddedRegex().Matches(part.Content, from))
        {
            var added = match.Groups["added"];
            foreach (var food in ListWordRegex.EnumerateSplits(added.Value))
            {
                var before = Fold(part.Content[..(added.Index + food.Start.Value)]).Length;
                var length = Fold(added.Value[food]).Length;
                if (length > 0)
                {
                    foods.Add((offset + before + 1, offset + before + 1 + length));
                }
            }
        }

        return foods;
    }

    /// <summary>Where the foods of a "mit oder ohne" stand in the folded text that starts at <paramref name="offset"/>.</summary>
    private static List<(int Start, int End)> OptionalFoods(AsideSplit part, int offset) =>
        [.. OptionalRegex().Matches(part.Content)
            .Select(m => (Start: offset + Fold(part.Content[..m.Groups["food"].Index]).Length + 1, Fold(m.Groups["food"].Value).Length))
            .Where(food => food.Length > 0)
            .Select(food => (food.Start, food.Start + food.Length))];

    /// <summary>"Müsli mit oder ohne Nüsse": whether the nuts are in it depends on the product.</summary>
    private static List<(TraitEntry Entry, int End)> OnlyPossible(
        List<(TraitEntry Entry, int End)> found, List<(int Start, int End)> optional) =>
        optional.Count == 0 ? found : found.ConvertAll(f =>
        {
            if (!IsAdded(f, optional))
            {
                return f;
            }

            var (_, may) = TreeNutKinds.Normalize(FoodTraits.None, f.Entry.Contains | f.Entry.MayContain);
            return (f.Entry with { Contains = FoodTraits.None, MayContain = may }, f.End);
        });

    /// <summary>
    /// A name taken apart at the first "mit" behind its "ohne", or at a "mit oder ohne": the food in front
    /// and what is added to it. null for any other name.
    /// </summary>
    public static (string Food, string Added, bool Optional)? AddedApart(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var split = SplitAsides(name);
        var optional = OptionalRegex().Match(split.Content);
        var with = AddedRegex().Match(split.Content, split.ExcludedAt ?? split.Content.Length);
        var isOptional = optional.Success && (!with.Success || optional.Index <= with.Index);
        var added = isOptional ? optional : with;
        var food = split.Content[..(isOptional ? optional.Index : split.ExcludedAt ?? 0)].Trim(' ', ',', '(');
        var addedFood = added.Groups[isOptional ? "food" : "added"].Value.Trim();
        return food.Length > 0 && addedFood.Length > 0 ? (food, addedFood, isOptional) : null;
    }

    [GeneratedRegex(@"(?<![\p{L}])mit/ohne(?![\p{L}])(?<food>[^,()]*?)(?=" + With + @"|[,()]|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OptionalRegex();

    [GeneratedRegex(AsideWord + "[^,()]*|" + ExclusionPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AsideRegex();

    [GeneratedRegex(With + "(?<added>[^,()]*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddedRegex();
}
