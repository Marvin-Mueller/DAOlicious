using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Meat words that name no meat, because a fish or a plant protein stands right in front of them:
/// "Lachssteak", "Tofu-Hack", "Quorn Chicken".
/// </summary>
public sealed partial class TraitMatcher
{
    private const FoodTraits AnyMeat = FoodTraits.Meat | MeatKinds.All;
    private const FoodTraits Seafood = FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs;

    /// <summary>Linking letters between a protein word and the cut ("Linse<b>n</b>schnitzel").</summary>
    private static readonly string[] CutLinks = ["", "n", "s", "e", "en"];

    /// <summary>
    /// A meat word right after a protein that is no meat, in the same word or the word before, is
    /// that protein. It loses its meat traits and its meat substitutes, but keeps those for its
    /// breading ("Fischnuggets"). One rule instead of a counter-entry per pair:
    /// a bare cut (<see cref="TraitEntry.Cut"/>) after fish, seafood or a plant protein, mince,
    /// sausage and the like (<see cref="TraitEntry.MeatForm"/>) after a plant protein, and every
    /// meat word, a species too, after a meat-free brand (<see cref="TraitEntry.MeatFree"/>).
    /// "Tofu, Hackfleisch" and "Tofu/Hackfleisch" are two foods, and so is what a dish or mix joins
    /// ("Tofu-Hackfleisch-Lasagne"): mince and sausage lose their meat only when nothing but the
    /// form of a product follows. After a brand only a mix joins two foods, "Planted Chicken Curry"
    /// is a product of the brand.
    /// </summary>
    private List<(TraitEntry Entry, int End)> WithoutMeatOfProteins(
        List<(TraitEntry Entry, int End)> found, string text, AsideSplit name, AsideSplit line)
    {
        var (canonical, raw) = (name.Content, line.Content);
        // The canonical name and the line as written are two texts, whatever ends the one and starts the other.
        var written = BrandSignRegex().Replace(WithoutDotsInBrands(SignInNameRegex().Replace($"{canonical} {raw}", " ")), string.Empty);
        List<int> gaps = [.. LooseGaps(written), Fold(canonical).Length];
        // "Tofu (Geschnetzeltes)", "Hack (Rind)": here the bracket says more about the food in front.
        List<int> gapsWithoutBrackets = [.. LooseGaps(BracketSignRegex().Replace(written, " ")), Fold(canonical).Length];
        var brands = found.FindAll(f => f.Entry.MeatFree);
        var ofBrands = new List<(TraitEntry Entry, int End)>();
        var result = new List<(TraitEntry Entry, int End)>(found);
        foreach (var (match, index) in found.Select((f, i) => (f, i)).OrderBy(x => x.f.End))
        {
            var start = match.End - match.Entry.Key.Length;
            if (((match.Entry.Contains | match.Entry.MayContain) & AnyMeat) == FoodTraits.None)
            {
                continue;
            }

            string? GapAfter(int end)
            {
                return end <= start ? text[end..start] : null;
            }

            bool IsJoined(int end, List<int> loose)
            {
                return !loose.Exists(g => g >= end && g < start);
            }

            var behind = NameBehind(text, match.End, gaps);
            var isOfUnknownOrigin = IsOfUnknownOrigin(match, found, text);

            // "Quorn Chicken Schnitzel": the brand reaches past its own words, but only to more of the product's name.
            bool IsOfBrand((TraitEntry Entry, int End) front, bool handedOn)
            {
                return GapAfter(front.End) is { } gap && FormGapRegex().IsMatch(gap) && IsJoined(front.End, gaps)
                    && (handedOn ? MayFollowInBrandName(front.Entry, match.Entry, gap) : !HasMeatWordBetween(found, front.End, start));
            }

            if ((brands.Exists(p => IsOfBrand(p, handedOn: false)) || ofBrands.Exists(p => IsOfBrand(p, handedOn: true)))
                && !isOfUnknownOrigin && !MeatMixRegex().IsMatch(behind) && !(match.Entry.Species && StockRegex().IsMatch(text[match.End..]))
                && !IsOfAnimalBehind(match, found, text, gapsWithoutBrackets, ofBrand: true))
            {
                result[index] = WithoutMeat(match);
                ofBrands.Add(match);
            }
            else if (match.Entry.Cut && found.Any(p => IsProtein(p.Entry) && GapAfter(p.End) is { } gap
                && IsCutGap(gap) && !(p.Entry.Protein && isOfUnknownOrigin)
                && (!(p.Entry.Protein || IsMeatDish(match.Entry)) || IsJoined(p.End, gapsWithoutBrackets))))
            {
                result[index] = WithoutMeat(match);
            }
            else if (match.Entry.MeatForm && !isOfUnknownOrigin && ProductFormRegex().IsMatch(behind) && !IsOfAnimalBehind(match, found, text, gapsWithoutBrackets, ofBrand: false)
                && found.FindIndex(p => IsProtein(p.Entry) && p.Entry.Protein && !p.Entry.MeatFree && GapAfter(p.End) is { } gap && FormGapRegex().IsMatch(gap) && IsJoined(p.End, gaps)) is >= 0 and var protein)
            {
                var isBound = !match.Entry.ByTitle || BoundFormRegex().IsMatch(text[found[protein].End..match.End] + behind);
                result[index] = WithoutMeat(match, isBound ? MeatBinders : FoodTraits.None);
            }
        }

        return name.Asides.Concat(line.Asides).All(AsideSaysNothingOfMeat)
            ? WithoutMeatMadeOfPlants(result, text, gapsWithoutBrackets, Fold(canonical).Length)
            : result;
    }

    /// <summary>The rest of the name behind a meat word: up to a comma, a bracket or a word like "mit" that starts something else.</summary>
    private static string NameBehind(string text, int end, List<int> gaps)
    {
        var behind = text[end..gaps.Where(g => g >= end).DefaultIfEmpty(text.Length).Min()];
        return LinkWordRegex().Match(behind) is { Success: true } link ? behind[..link.Index].TrimEnd() : behind;
    }

    /// <summary>
    /// "Tofu Hackfleisch vom Rind", "Tofu Hack (Rind)": the animal behind the meat word says whose
    /// meat it is, so it is real meat and keeps its swaps. Behind a comma or "mit" the animal is
    /// another food, and right behind a word of a brand it is the brand's ("Quorn Hack Chicken").
    /// </summary>
    private static bool IsOfAnimalBehind(
        (TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> found, string text, List<int> gaps, bool ofBrand) =>
        found.Any(animal => (animal.Entry.Species || (animal.Entry.Contains & MeatKinds.All) != FoodTraits.None)
            && animal.End - animal.Entry.Key.Length is var start && start >= match.End
            && OriginRegex().IsMatch(text[match.End..start])
            && !gaps.Exists(g => g >= match.End && g < start)
            && !(ofBrand && FormGapRegex().IsMatch(text[match.End..start])));

    /// <summary>
    /// A finished dish of meat: listed behind fish it is a second food ("Lachs, Pulled Pork"), while a cut or a
    /// breading there still describes the fish ("Lachs, Filet", "Lachs, Nuggets").
    /// </summary>
    private static bool IsMeatDish(TraitEntry entry) => entry.Bake && entry.Contains.HasFlag(FoodTraits.Meat);

    private static bool IsProtein(TraitEntry entry) =>
        (entry.Protein || (entry.Contains & Seafood) != FoodTraits.None) && (entry.Contains & AnyMeat) == FoodTraits.None;

    private static bool IsCutGap(string gap)
    {
        var letters = gap is [.. var rest, ' '] ? rest : gap;
        return CutLinks.Contains(letters, StringComparer.Ordinal) || OnlyCutsBetweenRegex().IsMatch(letters);
    }

    /// <summary>
    /// The match as the plant or fish product it is. A sausage or patty needs something that holds it
    /// together, <paramref name="binders"/> says what that may be; plain mince does not.
    /// </summary>
    private static (TraitEntry Entry, int End) WithoutMeat((TraitEntry Entry, int End) match, FoodTraits binders = FoodTraits.None) =>
        (match.Entry with
        {
            Contains = match.Entry.Contains & ~AnyMeat,
            MayContain = (match.Entry.MayContain & ~AnyMeat) | binders,
            Species = false,
            IsNoMeat = true,
            Alternatives = [.. match.Entry.Alternatives.Where(a => a.FixesTraits != FoodTraits.None && (a.FixesTraits & AnyMeat) == FoodTraits.None)],
        }, match.End);

    /// <summary>What a meat substitute may be bound with, from the "plantSubstitutes" of traits.json.</summary>
    private FoodTraits MeatBinders =>
        _plantSubstitutes.Where(r => r.Keys is null && r.Replaces.HasFlag(FoodTraits.Meat)).Aggregate(FoodTraits.None, (all, r) => all | r.Binders);

    /// <summary>
    /// What may stand between the protein and the meat word: a linking ending and the kind of
    /// sausage or roast ("Tofu-<b>Grill</b>würstchen"). Never an animal, known or not.
    /// </summary>
    [GeneratedRegex(@"\A(?:n|s|e|en)? ?(?:(?:grill|brat|rost|curry|knack|weiss|brueh|koch|fleisch|hack|mini|wiener|frankfurter|nuernberger|thueringer|pulled|crispy) ?)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex FormGapRegex();

    /// <summary>A mix of both foods: there the meat stays, also after a brand.</summary>
    [GeneratedRegex("misch|mix", RegexOptions.CultureInvariant)]
    private static partial Regex MeatMixRegex();

    /// <summary>
    /// All that may follow mince or sausage of a plant: its plural, a shape and how it is sold or
    /// prepared. Any other word may be a dish that holds real meat too, so the meat stays.
    /// </summary>
    [GeneratedRegex(
        @"\A(?:e|n|s|en|er|chen|li)?(?: ?(?:baell(?:chen|e|i)|kugeln?|streifen|wuerfel(?:chen|i)?|stuecke?(?:chen|li)?|scheiben?|scheibchen|broesel|kruemel|granulat|fleisch|patt(?:y|ys|ies)|nuggets?|sticks?|medaillons?|taler|laibchen|pflanzerl|taetschli|kuechle|kebab|kebap|ersatz|alternative|(?:[a-z]+er )?art|style|vegan(?:e[rsn]?)?|vegetarisch(?:e[rsn]?)?|bio|natur|classic|fein|grob|frisch|roh|tk|tiefgekuehlt|gefroren|aufgetaut|trocken|getrocknet|gewuerzt|mariniert|geraeuchert|(?:an)?gebraten|gekocht|gegart|zerbroeselt|zerkruemelt|zerkleinert|gehackt|gewuerfelt|geschnitten))*\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex ProductFormRegex();

    /// <summary>Shapes of mince that need something to hold them together ("Tofu-<b>Hackbraten</b>"), read from the protein on.</summary>
    [GeneratedRegex("hack(?:fleisch)? ?braten|baell|kugel|patt(?:y|ie)|nugget|stick|medaillon|taler|laibchen|pflanzerl|taetschli|kuechle", RegexOptions.CultureInvariant)]
    private static partial Regex BoundFormRegex();

    /// <summary>Words that end the name of the food.</summary>
    [GeneratedRegex(@"(?<![a-z])(?:mit|und|oder|sowie|bzw|in|im|fuer|zum|zur|zu|aus|nach|auf|als|wie|ohne|von|vom)(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex LinkWordRegex();

    /// <summary>What may stand between a meat word and the animal it is from.</summary>
    [GeneratedRegex(@"\A[a-z]{0,2} (?:(?:vom|von|von der|von dem|aus) )?\z", RegexOptions.CultureInvariant)]
    private static partial Regex OriginRegex();

    /// <summary>A trademark sign belongs to the name in front of it, it separates nothing.</summary>
    [GeneratedRegex(@"[\u00AE\u2122](?=[\s\-]|\z)", RegexOptions.CultureInvariant)]
    private static partial Regex BrandSignRegex();

    [GeneratedRegex(@"[()\[\]]", RegexOptions.CultureInvariant)]
    private static partial Regex BracketSignRegex();

    /// <summary>The trademark sign inside a name ("Quorn®Hack").</summary>
    [GeneratedRegex(@"(?<=\p{L})[\u00AE\u2122](?=\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex SignInNameRegex();
}
