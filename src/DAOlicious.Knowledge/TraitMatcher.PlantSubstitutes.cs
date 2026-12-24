using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// What a plant substitute may be made of ("plantSubstitutes" in traits.json).
/// </summary>
/// <param name="Replaces">The animal traits of the entry that the qualifier takes away.</param>
/// <param name="MayContain">What the substitute may hold instead.</param>
/// <param name="Keys">Only these entries, also when they only may hold the replaced trait; null = any that surely holds it.</param>
/// <param name="NotKeys">Entries whose substitute is no such product.</param>
/// <param name="Binders">The part of <paramref name="MayContain"/> a named plant leaves open: a soy sausage may be bound with egg.</param>
/// <param name="Flavoured">true = a plant in front of the food is its flavour ("Mandel-Eis"), only "aus" or "-basis" names the base.</param>
/// <param name="Bakes">true = only bakes and doughs, also when they only may hold the replaced trait: butter or margarine is up to the recipe. <paramref name="Keys"/> then adds to them.</param>
/// <param name="Words">Only where the word the food stands in ends like one of these ("Hühner<b>brühe</b>"); null = anywhere.</param>
public sealed record PlantSubstitute(
    FoodTraits Replaces, FoodTraits MayContain, IReadOnlyList<string>? Keys, IReadOnlyList<string> NotKeys,
    FoodTraits Binders, bool Flavoured, bool Bakes, IReadOnlyList<string>? Words, IReadOnlyList<string>? WholeWords);

/// <summary>
/// "Veganer Rahm" holds no milk, but it is made of soy, oats, almonds or something else, and the
/// name does not say which. Without this a qualifier that only removes traits would turn the line
/// Green for someone who avoids soy, gluten or nuts.
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// What the line may hold because a qualifier replaced the animal food of this match. Each
    /// replaced trait takes the first rule that fits: a St. Galler Bratwurst holds meat and milk, and
    /// "vegetarisch" replaces only the meat. A curated plant product ("Pflanzenkäse") already says
    /// what stands in for the milk of its own food.
    /// </summary>
    private FoodTraits PlantSubstituteMayOf(
        (TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> found, IngredientLine line, FoodTraits removed)
    {
        // In "Soja-Schnitzel" the soy already took the meat off the cut; it is a meat substitute all the same.
        var entry = match.Entry;
        var replaced = entry.Cut || entry.IsNoMeat ? entry with { Contains = entry.Contains | FoodTraits.Meat } : entry;
        var open = removed & (replaced.Contains | replaced.MayContain);
        if (open.HasFlag(FoodTraits.Milk)
            && IsSettled(match, found, line, HoldsMilk, m => found.Any(f => IsCuratedPlant(f.Entry) && line.PartOf(f) == line.PartOf(m))))
        {
            open &= ~FoodTraits.Milk;
        }

        var may = FoodTraits.None;
        foreach (var rule in _plantSubstitutes.Where(r => Fits(r, replaced) && StandsInWord(r, match, line)))
        {
            if ((rule.Replaces & open) == FoodTraits.None)
            {
                continue;
            }

            open &= ~rule.Replaces;
            may |= IsSettled(match, found, line, e => e == entry, m => NamesPlant(line, m, rule)) ? rule.Binders : rule.MayContain;
        }

        return may;
    }

    /// <summary>
    /// What a named plant takes off a curated meat substitute: "Fleischersatz" may be soy, pea or
    /// lupin, "Fleischersatz aus Soja" is soy and only its binder stays open.
    /// </summary>
    private FoodTraits SettledByPlant(
        (TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> found, IngredientLine line)
    {
        var entry = match.Entry;
        return entry.Substitute
            && _plantSubstitutes.FirstOrDefault(r => r.Words is null && r.Replaces.HasFlag(FoodTraits.Meat)) is { } rule
            && IsSettled(match, found, line, e => e == entry, m => NamesPlant(line, m, rule))
                ? entry.MayContain & ~rule.Binders
                : FoodTraits.None;
    }

    private static bool StandsInWord(PlantSubstitute rule, (TraitEntry Entry, int End) match, IngredientLine line) =>
        rule.Words is not { } words || line.WordsAround(match).Any(word =>
        {
            var food = ProductFormEndRegex().Replace(word, string.Empty);
            return words.Any(w => word.EndsWith(w, StringComparison.Ordinal) || food.EndsWith(w, StringComparison.Ordinal))
                || (rule.WholeWords?.Any(w => w == word || w == food) ?? false);
        });

    private static bool HoldsMilk(TraitEntry entry) => (entry.Contains | entry.MayContain).HasFlag(FoodTraits.Milk);

    private static bool IsCuratedPlant(TraitEntry entry) =>
        entry.States && entry.Key.StartsWith("pflanzen", StringComparison.Ordinal);

    /// <summary>
    /// True when the line says what this food is made of. Every food speaks for itself: in "Joghurt
    /// oder Soja-Joghurt" the first one stays open. The canonical name repeats the first food of the
    /// written line, so what only one of the two says counts for both ("pflanzenkäse" for
    /// "Pflanzlicher Reibkäse").
    /// </summary>
    private static bool IsSettled(
        (TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> found, IngredientLine line,
        Func<TraitEntry, bool> isSameKind, Func<(TraitEntry Entry, int End), bool> says)
    {
        if (says(match))
        {
            return true;
        }

        var written = line.IsWritten(match);
        var inSameText = found.Where(f => line.IsWritten(f) == written).ToList();
        return !inSameText.Any(f => f.End < match.End && isSameKind(f.Entry))
            && !inSameText.Any(says)
            && found.Any(f => line.IsWritten(f) != written && says(f));
    }

    private static bool Fits(PlantSubstitute rule, TraitEntry entry)
    {
        var isKey = rule.Keys?.Contains(entry.Key, StringComparer.Ordinal) ?? false;
        if (rule.Keys is not null && !rule.Bakes)
        {
            return isKey;
        }

        var held = rule.Bakes ? entry.Contains | entry.MayContain : entry.Contains;
        return (rule.Replaces & held) != FoodTraits.None
            && (!rule.Bakes || isKey || IsBakeOrDough(entry))
            && !rule.NotKeys.Contains(entry.Key, StringComparer.Ordinal);
    }

    private static bool IsBakeOrDough(TraitEntry entry) =>
        entry.Contains.HasFlag(FoodTraits.Gluten) && !entry.Coating && (entry.Bake || entry.Grain == GrainRole.Dough);

    /// <summary>
    /// True when the line names the plant the substitute is made of: right before the food
    /// ("Soja-Joghurt", "Cashew Mozzarella") or as its base ("auf Haferbasis", "aus Soja"). Only within
    /// the food's own part of the line: in "Mandeln, Joghurt" and "Joghurt mit Mandeln" the almonds
    /// are an ingredient of their own. In front of a bake or batter the plant is the flour
    /// ("Dinkel-Pfannkuchen") and says nothing about the milk.
    /// </summary>
    private static bool NamesPlant(IngredientLine line, (TraitEntry Entry, int End) match, PlantSubstitute rule)
    {
        var start = match.End - match.Entry.Key.Length;
        var (from, to) = line.PartOf(match);
        return (!rule.Flavoured && !match.Entry.Contains.HasFlag(FoodTraits.Gluten) && PlantBeforeRegex().IsMatch(line.Text[from..start]))
            || PlantBaseRegex().IsMatch(line.Text[from..to]);
    }

    /// <summary>
    /// The folded line: the canonical name up to <paramref name="WrittenStart"/>, then the line as
    /// written. <paramref name="Starts"/> are the starts of its parts, one food each, <paramref name="Hyphens"/>
    /// and <paramref name="Loose"/> the spaces that stand for a hyphen and for a comma, a bracket or the like.
    /// </summary>
    private sealed record IngredientLine(string Text, List<int> Starts, int WrittenStart, List<int> Hyphens, List<int> Loose)
    {
        public static IngredientLine Of(string text, string written, List<int> segments, string canonical)
        {
            var name = Fold(canonical);
            return new(
                text,
                [.. segments, .. AlternativeRegex().Matches(text).Select(m => m.Index + m.Length)],
                name.Length == 0 ? 0 : name.Length + 1,
                GapsAt(HyphenRegex(), written),
                LooseGaps(written));
        }

        public bool IsWritten((TraitEntry Entry, int End) match) => match.End > WrittenStart;

        public (int From, int To) PartOf((TraitEntry Entry, int End) match)
        {
            var start = match.End - match.Entry.Key.Length;
            return (Starts.Where(s => s <= start).DefaultIfEmpty(0).Max(),
                Math.Min(Starts.Where(s => s > start).DefaultIfEmpty(Text.Length).Min(), Text.Length));
        }

        /// <summary>
        /// The word the food stands in, and the whole name of a stock or seasoning written in several: "Hühner-Bouillon"
        /// and "Fisch Sauce" are the stock and the sauce, "Fisch, Sauce" and "Würstchen-Brühe" are not.
        /// </summary>
        public IEnumerable<string> WordsAround((TraitEntry Entry, int End) match)
        {
            var to = WordEnd(Text, match.End - 1);
            var word = Text[(Text.LastIndexOf(' ', to - 1, StringComparison.Ordinal) + 1)..to];
            yield return word;

            // The key may hold several words itself ("fish sauce").
            var start = Text.LastIndexOf(' ', match.End - match.Entry.Key.Length, StringComparison.Ordinal) + 1;
            if (StockNameRegex().Match(Text, start) is not { Success: true } stock
                || start + stock.Length > PartOf(match).To || Loose.Exists(gap => gap > start && gap < start + stock.Length))
            {
                yield break;
            }

            to = Math.Max(to, WordEnd(Text, start + stock.Length));
            while (to < Text.Length && Hyphens.Contains(to) && to + 1 != WrittenStart)
            {
                to = WordEnd(Text, to + 1);
            }

            var name = Text[start..to].Replace(" ", string.Empty, StringComparison.Ordinal);
            if (name != word)
            {
                yield return name;
            }
        }
    }

    [GeneratedRegex("(?:^| )(?:oder|bzw) ", RegexOptions.CultureInvariant)]
    private static partial Regex AlternativeRegex();

    /// <summary>A hyphen inside a name; a spaced dash separates two foods.</summary>
    [GeneratedRegex(@"(?<=[\p{L}\p{M}])[-\u2010\u2011](?=\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex HyphenRegex();

    /// <summary>What a stock is cooked from. A finished product ("Würstchen", "Fleischbällchen") is a food of its own in the broth.</summary>
    private const string StockBase =
        "(?:huehner|huhn|haehnchen|poulet|gefluegel|puten?|truthahn|enten?|gaense|gans|rinds?|rinder|ochsen|kalbs?|lamm|schweine?|schweins|wild|kaninchen"
        + "|fleisch|knochen|fisch|krebs|krustentier|hummer|garnelen|shrimps?|krabben|muschel)(?: ?(?:fleisch|knochen))?";

    /// <summary>
    /// The start of a stock, sauce or paste name written with a hyphen or a space. Only these pairs: other
    /// words side by side may be two foods.
    /// </summary>
    [GeneratedRegex(
        $@"\G(?:{StockBase} ?(?:kraft ?)?(?:brueh|bouillon|fond|schmalz|glace)|(?:fisch|fish|austern|oyster) (?:sauce|sosse)"
        + $"|(?:{StockBase} ?)?braten ?(?:sauce|sosse|saft|fond)|(?:garnelen|krabben|shrimps?|sardellen|anchovi?s?|anchovy) paste)",
        RegexOptions.CultureInvariant)]
    private static partial Regex StockNameRegex();

    /// <summary>Endings that keep the food what it is: "Hühnerbrüh<b>würfel</b>", "Bouillon<b>pulver</b>".</summary>
    [GeneratedRegex("(?:n|s|pulver|wuerfeli?|granulat|konzentrat|paste)$", RegexOptions.CultureInvariant)]
    private static partial Regex ProductFormEndRegex();

    /// <summary>Plants in front of the food; hazelnut and coconut are left out, they are usually its flavour.</summary>
    private const string PlantInFront =
        "(?:soja|tofu|seitan|hafer|dinkel|reis|mandel|cashew|erbsen|kichererbsen|lupinen?|hanf|sonnenblumen|jackfruit)";

    private const string Plant =
        "(?:soja|tofu|seitan|hafer|dinkel|reis|mandel|cashew|haselnuss|kokos|erbsen|kichererbsen|lupinen?|hanf|sonnenblumen|jackfruit)";

    [GeneratedRegex($"(?:^| ){PlantInFront}(?:n|nuss|kern|protein)? ?$", RegexOptions.CultureInvariant)]
    private static partial Regex PlantBeforeRegex();

    [GeneratedRegex($"(?:^| )(?:aus {Plant}|auf (?:der )?basis von {Plant}|{Plant}(?:n|nuss|kern|protein)? ?basis)", RegexOptions.CultureInvariant)]
    private static partial Regex PlantBaseRegex();
}
