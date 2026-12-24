using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// What was done to a food behind an "ohne" ("Mozzarella ohne Kräuter <b>laktosefrei paniert</b>"). A free-from word
/// there speaks of the breading or the marinade only: the mozzarella keeps its lactose, seitan its gluten.
/// </summary>
public sealed partial class TraitMatcher
{
    private const string FreeWord = @"(?:\p{L}+frei|vegan|pflanzlich|vegetarisch|veggie)";

    private const string AndSign = @"(?:und|sowie|u\.|[&+/])";

    /// <summary>"glutenfrei", "gluten- und laktosefrei", "nicht", "fertig", each with the space behind it.</summary>
    private const string BeforePrepared =
        "(?:(?:" + FreeWord + @"|\p{L}+-(?=\s*" + AndSign + @"\s*\p{L}+-?frei))\s*(?:(?<=\s)|(?=[&+/]))(?:" + AndSign + @"\s*)?"
        + @"|(?:nicht|selbst|selber|hausgemacht|fertig|fein)\s+)*";

    private const string AsideStart = @"(?:ohne|zum|zur|statt|anstatt|anstelle)(?!\p{L})";

    private const string MarinatedInWords = "(?:(?!" + AsideStart + @")[^\s,()]+\s+){0,4}?";

    /// <summary>
    /// "in Zitronensaft und Öl mariniert", but not "in Würfeln und Nüsse mariniert": behind a cut the "und" goes on
    /// with what the line leaves out. "In Öl ohne Zucker mariniert" is marinated, "in Stücken ohne Marinade" is not.
    /// </summary>
    private const string MarinatedIn =
        "(?:in|an)(?!" + AddingWords.Shape + @"\s*" + AndSign + @")\s+" + MarinatedInWords
        + @"(?:(?<done>\p{L}*marinade)|(?:" + AsideStart + @"\s+(?:[^\s,()]+\s+){1,4}?)?(?<done>\p{L}*mariniert))";

    /// <summary>
    /// What was done to the food in front, not to what it leaves out ("Pouletbrust ohne Haut <b>mariniert</b>", "… <b>nicht paniert</b>",
    /// "… <b>in Kräutermarinade</b>"): it can bring allergens of its own. "Ohne marinierte Haut" is about the skin.
    /// </summary>
    private const string Prepared =
        @"(?<!\p{L})(?<prepared>(?<before>" + BeforePrepared + @")(?:(?<done>\p{L}*(?:mariniert|paniert|[bg]emehlt))|" + MarinatedIn + @"))(?!\p{L})";

    /// <summary>What was done to a food, behind its "ohne".</summary>
    /// <param name="Start">Where it stands in the content.</param>
    /// <param name="Before">The words in front that hold for all of it ("glutenfrei und").</param>
    /// <param name="Text">All of it as it stands in the content, <paramref name="Before"/> included.</param>
    /// <param name="Without">What the exclusion in front and those inside leave out.</param>
    private readonly record struct PreparedPart(int Start, string Before, string Text, string Without)
    {
        public int End => Start + Text.Length;
    }

    /// <summary>A part of a <see cref="PreparedPart"/> in the folded line and what is not in it.</summary>
    /// <param name="Start">First position.</param>
    /// <param name="End">Position behind it.</param>
    /// <param name="Free">What its own words take away.</param>
    /// <param name="NoWheat">The line leaves wheat out; a spelt breading would still have gluten.</param>
    private readonly record struct PreparedSpan(int Start, int End, Freed Free, bool NoWheat)
    {
        public bool Holds(int position) => Start <= position && position < End;
    }

    /// <summary>The content with blanks for what was done to the food, so that its free-from words reach no other food.</summary>
    private static string WithoutPrepared(AsideSplit part) =>
        part.Prepared.Aggregate(part.Content, (text, p) => text[..p.Start] + new string(' ', p.Text.Length) + text[p.End..]);

    private List<PreparedSpan> PreparedSpans(AsideSplit part, int offset)
    {
        List<PreparedSpan> spans = [];
        foreach (var prepared in part.Prepared)
        {
            var without = Fold(prepared.Without);
            var freeOf = FreeOf(prepared.Text);
            var free = QualifiersIn(Fold(SharedFreePartRegex().Replace(prepared.Before, "$1frei ")))
                .Or(Occurrences(without, "gluten", TraitMatchMode.Word).Any() ? QualifiersIn("glutenfrei") : default)
                .Or(new(ExcludedAllergens(freeOf), FoodTraits.None, LactoseFree: false));
            var noWheat = Occurrences($"{without} {freeOf}", "weizen", TraitMatchMode.Word).Any();
            var rest = prepared.Text[prepared.Before.Length..];
            foreach (var piece in ListWordRegex.EnumerateSplits(rest))
            {
                var text = Fold(rest[piece]);
                if (text.Length > 0)
                {
                    var start = FoldedStart(part, prepared.Start + prepared.Before.Length + piece.Start.Value, offset);
                    spans.Add(new(start, start + text.Length, free.Or(QualifiersIn(text)), noWheat));
                }
            }
        }

        return spans;
    }

    /// <summary>Where the free-from words of a breading or marinade stand: "senffrei mariniert" names no food that is in it.</summary>
    private static List<(int Start, int End)> FreeWordSpans(AsideSplit part, int offset)
    {
        List<(int Start, int End)> spans = [];
        foreach (var prepared in part.Prepared)
        {
            foreach (Match word in FreeFromRegex().Matches(prepared.Text))
            {
                var start = FoldedStart(part, prepared.Start + word.Index, offset);
                spans.Add((start, start + Fold(word.Value).Length));
            }
        }

        return spans;
    }

    /// <summary>Where a position of the content is in the folded text that starts at <paramref name="offset"/>.</summary>
    private static int FoldedStart(AsideSplit part, int position, int offset) =>
        Fold(part.Content[..position]) is { Length: > 0 } before ? offset + before.Length + 1 : offset;

    /// <summary>What the free-from words of a text name, folded: "senf- und milchfrei" → "senf milch".</summary>
    private static string FreeOf(string text) => Fold(string.Join(' ', FreeFromRegex().Matches(text).Select(m => m.Groups["food"].Value)));

    /// <summary>
    /// The allergens that are named as such. Not gluten: "dinkelfrei paniert" may be wheat, and "glutenfrei" is a qualifier.
    /// </summary>
    private FoodTraits ExcludedAllergens(string foods) =>
        Excludes(FindInText(foods).FindAll(f => NamesTheAllergen(f, foods))) & ~GrainKinds.WithKinds(FoodTraits.Gluten);

    /// <summary>The breading, and what a food was marinated in, without what the line says is not in them.</summary>
    private List<(TraitEntry Entry, int End)> QualifiedAsPrepared(
        List<(TraitEntry Entry, int End)> found, IngredientLine foods, List<PreparedSpan> prepared, FoodTraits settled)
    {
        const FoodTraits wheat = FoodTraits.Gluten | FoodTraits.Wheat;
        return prepared.TrueForAll(p => p.Free == default && !p.NoWheat) ? found : found.ConvertAll(f =>
        {
            var span = prepared.Find(p => p.Holds(StartOf(f)));
            var entry = span.Free == default ? f.Entry : WithoutFreed(f, found, foods, span.Free, settled).Entry;
            return (span.NoWheat && entry.Contains.HasFlag(FoodTraits.Wheat)
                ? entry with { Contains = entry.Contains & ~wheat, MayContain = entry.MayContain | FoodTraits.Gluten }
                : entry, f.End);
        });
    }

    /// <summary>"Ohne Weizen paniert": the wheat the line leaves out settles the gluten of any other food, but not of its breading.</summary>
    private static FoodTraits GlutenWithoutWheat(List<(TraitEntry Entry, int End)> found, List<PreparedSpan> prepared) =>
        found.Exists(f => f.Entry.MayContain.HasFlag(FoodTraits.Gluten) && prepared.Exists(p => p.NoWheat && p.Holds(StartOf(f))))
            ? FoodTraits.Gluten
            : FoodTraits.None;

    /// <summary>"senffrei", "milchfreier" and the "senf-" of "senf- und milchfrei".</summary>
    [GeneratedRegex(@"(?<!\p{L})(?<food>\p{L}+?)(?:-?frei(?:e[mnrs]?)?(?!\p{L})|-(?=\s*" + AndSign + @"\s*(?:\p{L}+-\s*" + AndSign + @"\s*)*\p{L}+-?frei))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FreeFromRegex();

    /// <summary>"gluten- und laktosefrei": the first part shares the "frei". Only for a breading or marinade, see <see cref="WithWholeFreeWords"/>.</summary>
    [GeneratedRegex(@"(\p{L}+)-(?=\s*" + AndSign + ")", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SharedFreePartRegex();
}
