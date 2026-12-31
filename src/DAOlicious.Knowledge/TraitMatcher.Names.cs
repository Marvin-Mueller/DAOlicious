using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Entries that hold only for the name of the ingredient itself (<see cref="TraitMatchMode.Name"/>).</summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// The word an ingredient is named by and where it starts in the folded canonical name: the
    /// whole name, or its last word when only describing words stand before it ("gepökelte zunge"
    /// → "zunge"). The histamine list knows such names by their last word too, so without this the
    /// food would count as known and its traits would be missing.
    /// </summary>
    private static (string Name, int Start) NameHead(string canonical)
    {
        var name = Fold(canonical);
        var words = name.Split(' ');
        var head = words[^1];
        return words.Length > 1
            && NameEndings.TryGetValue(head, out var endings)
            && words[..^1].All(w => Describes(w, endings))
                ? (head, name.Length - head.Length)
                : (name, 0);
    }

    /// <summary>
    /// Adjective endings that agree with each noun. German nouns end like adjectives too, so any
    /// ending would turn "Orangen-Filets" into meat and "Heidelbeeren wild" into game; the ending
    /// the noun asks for keeps them apart.
    /// </summary>
    private static readonly Dictionary<string, string[]> NameEndings = new(StringComparer.Ordinal)
    {
        ["wild"] = ["es", "em"],
        ["filet"] = ["es", "em"],
        ["gluten"] = ["es", "em"],
        ["strauss"] = ["er"],
        ["essig"] = ["er"],
        ["dunst"] = ["er"],
        ["zunge"] = ["e", "er"],
        ["laktose"] = ["e", "er"],
        ["lactose"] = ["e", "er"],
        ["zungen"] = ["e"],
        ["filets"] = ["e"],
        ["sushi"] = ["es", "e"],
        ["sashimi"] = ["es", "e"],
        ["berliner"] = ["e", "er"],
        ["rippchen"] = ["e", "es"],
    };

    /// <summary>Words without an ending that say how the food is cut, kept or sold, not what it is.</summary>
    private static readonly string[] PlainWords =
    [
        "tk", "bio", "ch", "rosa", "gut", "fein", "grob", "frisch", "roh", "duenn", "dick", "leicht",
    ];

    /// <summary>Herbs whose name ends like the adjective of "Strauss": a bunch of them is no ostrich.</summary>
    private static readonly string[] BunchHerbs = ["kraeuter", "koriander"];

    private static bool Describes(string word, string[] endings) =>
        PlainWords.Contains(word, StringComparer.Ordinal)
        || (word.Length > 3
            && endings.Any(e => word.EndsWith(e, StringComparison.Ordinal))
            && !BunchHerbs.Any(h => word.EndsWith(h, StringComparison.Ordinal)));

    /// <summary>
    /// A bare cut that may be meat or fish ("Filet") says nothing more once the animal stands right
    /// next to it: "Filet (Rind)" is no fish, "Filets (Lachs)" and "Lachs Filets" no meat. Only
    /// right next to it: "Filet in Fischfond" leaves the animal open.
    /// </summary>
    private static bool IsSettledCut((TraitEntry Entry, int End) cut, List<(TraitEntry Entry, int End)> found, string text)
    {
        const FoodTraits either = FoodTraits.Meat | FoodTraits.Fish;
        return cut.Entry.Mode == TraitMatchMode.Name
            && (cut.Entry.MayContain & either) == either
            && found.Any(f => f.Entry != cut.Entry
                && (f.Entry.Species || (f.Entry.Contains & (FoodTraits.Pork | FoodTraits.Fish)) != FoodTraits.None)
                && (IsRightBefore(f.End, cut, text)
                    || CutLinkWords.Any(link => text[..(f.End - f.Entry.Key.Length)].EndsWith($" {cut.Entry.Key} {link}", StringComparison.Ordinal))));
    }

    /// <summary>"schweine filets": only the rest of the animal's own word lies between it and the cut.</summary>
    private static bool IsRightBefore(int animalEnd, (TraitEntry Entry, int End) cut, string text)
    {
        var cutStart = cut.End - cut.Entry.Key.Length;
        return animalEnd < cutStart && !text[animalEnd..(cutStart - 1)].Contains(' ', StringComparison.Ordinal);
    }

    /// <summary>What may stand between a cut and its animal ("Filet <b>vom</b> Rind").</summary>
    private static readonly string[] CutLinkWords = ["", "vom ", "von "];

    /// <summary>
    /// The rest of a word after an animal name: a plural or linking ending, then only names of cuts,
    /// up to the end of the word ("<b>en</b>", "<b>nrückenfilets</b>").
    /// </summary>
    [GeneratedRegex($@"\G{Link}(?:{Cut}|{Piece})*(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex OnlyCutsRegex();

    /// <summary>True when the folded word is the name, alone, in the plural or joined to cuts only ("salmons", "salmonfilet").</summary>
    internal static bool IsWithCuts(string name, string word) =>
        word.StartsWith(name, StringComparison.Ordinal) && OnlyCutsRegex().IsMatch(word, name.Length);

    /// <summary>
    /// The same with at least one cut, which may be a word of its own. A mere piece is not enough:
    /// "Brosmen (1 Stück)" are still breadcrumbs.
    /// </summary>
    [GeneratedRegex($@"\G{Link} ?{Cut}(?:{Cut}|{Piece})*(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex BeforeCutRegex();

    /// <summary>Further cuts between an animal and its last cut ("Stör<b>rücken</b>steak").</summary>
    [GeneratedRegex($@"\A{Link}(?:{Cut}|{Piece})+\z", RegexOptions.CultureInvariant)]
    private static partial Regex OnlyCutsBetweenRegex();

    private const string Link = "(?:en|n|e|s)?";
    private const string Cut = "(?:(?:filet|fillet|steak|loin|ruecken|bauch|schwanz|fluegel|flosse|kotelett|karree|tranche|medaillon|baeckchen)(?:chen|li|en|n|e|s|i)?)";
    private const string Piece = "(?:(?:stueck|streifen|wuerfel|haelfte|spiess)(?:chen|li|en|n|e|s|i)?)";

    /// <summary>
    /// True when the word right after the key makes the whole name something else, so its parts are
    /// matched on their own. A hyphen makes one compound of both, so there every word that
    /// <see cref="TraitEntry.HyphenBefore"/> does not know rules the entry out (the safe side). After
    /// a space the next word may just as well be a unit or "gewürfelt", so only the words of
    /// <see cref="TraitEntry.NotBefore"/> do. For an entry that must stand <see cref="TraitEntry.Together"/>
    /// they are products named after the dish, see TraitMatcher.DishProducts.cs.
    /// </summary>
    private static bool IsRuledOut(TraitEntry entry, string text, string? joined, int start, NameGaps gaps)
    {
        if (OnlySpansTwoParts(entry, text, start) || TakesTheWordOfTheNextFood(entry, text, start, gaps)
            || (entry.EndsLine && !EndsLine(entry, text, gaps)))
        {
            return true;
        }

        var next = start + entry.Key.Length + 1;
        if (next >= text.Length)
        {
            return false;
        }

        var word = text[next..WordEnd(text, next)];
        return (entry.Together ? ProductBehind(entry, text, joined, start, gaps) == DishInProduct.None : StartsWithAny(entry.NotBefore, word))
            || (entry.HyphenBefore is { } known
                && IsJoinedTo(entry.Key, word, joined)
                && !StartsWithAny(known, word));
    }

    /// <summary>The words of the key may be joined themselves ("<b>Kokos-Mehl</b>-Mischung") or stand apart ("<b>halbe Walnuss</b>-Ecke").</summary>
    private static bool IsJoinedTo(string key, string word, string? joined) =>
        joined is not null
        && (joined.Contains(key + word, StringComparison.Ordinal)
            || joined.Contains(key.Replace(" ", string.Empty, StringComparison.Ordinal) + word, StringComparison.Ordinal));

    /// <summary>
    /// "Brachsen|filet" holds the letters of "senf" across its two parts. At the start of a word there is
    /// no part before the key, so there it is the food itself.
    /// </summary>
    private static bool OnlySpansTwoParts(TraitEntry entry, string text, int start) =>
        start > 0 && text[start - 1] != ' ' && StartsWithAny(entry.SpansBefore, text[(start + entry.Key.Length)..]);

    private static bool StartsWithAny(IReadOnlyList<string>? starts, string word) =>
        starts?.Any(start => word.StartsWith(start, StringComparison.Ordinal)) == true;

    /// <summary>The text as the entries expect it: many names of one food folded onto one spelling.</summary>
    private static string Respell(string text) => FondueNames.Respell(SweetNames.Respell(FlavouredIces.Respell(Patties.Respell(Leckerlis.Respell(OtherCaviars.Respell(ForeignFishSpices.Respell(NutritionalYeasts.Respell(PlantGravlax.Respell(CuredFishSauces.Respell(PlantCreams.Respell(
        NutForms.Respell(NutProducts.Respell(VarietyExamples.Drop(SausageNames.Respell(PickledVegetables.Respell(PulseNames.Respell(WithWholeFreeWords(AddingWords.Respell(NamesInOneWord.Respell(SplitCherryNames.Respell(BorrowedNames.Respell(BreadedDishes.Respell(EnglishNutButters.Respell(ExamplePhrases.Respell(WithPlainHyphens(text)))))))))))))))))))), keepListed: true))))));

    /// <summary>Convenience overload for a single text.</summary>
    public TraitMatch Match(string text) => Match(text, string.Empty);
}
