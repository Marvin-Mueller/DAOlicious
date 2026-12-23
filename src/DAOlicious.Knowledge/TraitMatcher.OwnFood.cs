using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Which food of a line a free-from word speaks of. "Glutenfreie Nudeln und Paniermehl" buys gluten-free
/// pasta and ordinary crumbs, so the word counts for its own food only. Where the line leaves it open, the
/// nearest food takes the word: one allergen shown too much is the safer mistake.
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>What a qualifier takes away, see <see cref="TraitQualifier"/>.</summary>
    private readonly record struct Freed(FoodTraits Removes, FoodTraits Along, bool LactoseFree)
    {
        public Freed Or(Freed other) => new(Removes | other.Removes, Along | other.Along, LactoseFree || other.LactoseFree);

        public Freed And(Freed other) => new(Removes & other.Removes, Along & other.Along, LactoseFree && other.LactoseFree);
    }

    /// <summary>
    /// The matches with every qualifier applied to its own food, and what holds for the whole line. A line
    /// with one food needs no telling apart: there every qualifier holds for the line.
    /// </summary>
    private (List<(TraitEntry Entry, int End)> Found, Freed Line, List<(TraitEntry Entry, FoodTraits May)> PlantMays) QualifiedByFood(
        List<(TraitEntry Entry, int End)> found, IngredientLine foods, AsideSplit name, AsideSplit line, int lineStart, FoodTraits noWheat)
    {
        var whole = QualifiersIn($"{WithoutAlternatives(WithoutAdded(name))} {WithoutAlternatives(WithoutAdded(line))}");
        if (whole == default)
        {
            return (found, whole, []);
        }

        var (named, written) = (FoodsOf(name, 0, found), FoodsOf(line, lineStart, found));
        if (named.IsOneFood && written.IsOneFood)
        {
            return (found, whole, []);
        }

        var inName = FreedByWord(named);
        var inLine = FreedByWord(written);

        // The name leaves notes in brackets out, so a food named there also takes what the written line says of
        // it: when the line names it twice, only what both have.
        var freed = found.ConvertAll(f =>
        {
            var start = StartOf(f);
            if (start >= lineStart)
            {
                return At(inLine, start);
            }

            // By the word first: "Paniermehl, glutenfrei" is an entry of its own next to the plain crumbs of the
            // name. Last by its beginning, because the name is in the singular ("ei" for "Eier").
            var word = named.Words.FindLast(w => w.Start <= start)?.Text ?? string.Empty;
            List<Freed> InWriting(Func<LineWord, bool> isFood)
            {
                return [.. inLine.Where(w => isFood(w.Word)).Select(w => w.Freed)];
            }

            var inWriting = InWriting(w => w.Text == word);
            if (inWriting.Count == 0)
            {
                inWriting = [.. found.Where(other => other.Entry.Key == f.Entry.Key && StartOf(other) >= lineStart).Select(other => At(inLine, StartOf(other)))];
            }

            if (inWriting.Count == 0)
            {
                inWriting = InWriting(w => w.Text.StartsWith(word, StringComparison.Ordinal) || word.StartsWith(w.Text, StringComparison.Ordinal));
            }

            return At(inName, start).Or(inWriting.Count == 0 ? default : inWriting.Aggregate((all, one) => all.And(one)));
        });

        var plantMays = new List<(TraitEntry Entry, FoodTraits May)>();
        var result = new List<(TraitEntry Entry, int End)>();
        foreach (var (match, free) in found.Zip(freed))
        {
            if (free == default)
            {
                result.Add(match);
                continue;
            }

            // "Vegane Tarte, sojafrei": what stands in for the milk is free of soy as well.
            var (entry, plantMay) = WithoutFreed(match, found, foods, free, noWheat | free.Removes);
            entry = entry with { MayContain = entry.MayContain & ~free.Removes };

            // The species rules compare entries by reference, so one food named twice stays one entry.
            entry = result.Find(r => r.Entry == entry).Entry ?? entry;
            result.Add((entry, match.End));
            if (plantMay != FoodTraits.None)
            {
                plantMays.Add((entry, plantMay));
            }
        }

        var lactoseFree = freed.Exists(f => f.LactoseFree) && result.TrueForAll(f => f.Entry.Lactose is null or LactoseLoad.None);
        return (result, new Freed(FoodTraits.None, FoodTraits.None, lactoseFree), plantMays);
    }

    /// <summary>An entry without what a qualifier takes from it, and what a plant substitute may bring instead.</summary>
    private (TraitEntry Entry, FoodTraits PlantMay) WithoutFreed(
        (TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> found, IngredientLine foods, Freed free, FoodTraits settled)
    {
        var (removes, along, lactoseFree) = free;
        var gone = (match.Entry.Contains & removes) != FoodTraits.None ? removes | along : removes;
        var plantMay = PlantSubstituteMayOf(match, found, foods, removes) & ~(along | settled);
        var (contains, may) = TreeNutKinds.Normalize(match.Entry.Contains & ~gone, match.Entry.MayContain & ~gone, removes);
        return (match.Entry with
        {
            Contains = contains,
            MayContain = may | BakeMayOf(match, foods.Text, removes) | plantMay,
            Lactose = lactoseFree && match.Entry.Lactose is not null ? LactoseLoad.None : match.Entry.Lactose,
        }, plantMay);
    }

    /// <summary>
    /// "Paniermehl + glutenfreie Nudeln": an ending makes the word speak of the noun that follows, so "paniermehl
    /// glutenfrei" is not named. Not where the name ends and the written line begins: both say the same food. Nor
    /// where a bracket closes or a note follows: "Paniermehl (glutenfreies), Nudeln", "Paniermehl, glutenfreies, fein".
    /// </summary>
    private static bool TakesTheWordOfTheNextFood(TraitEntry entry, string text, int start, NameGaps gaps)
    {
        const string Free = " glutenfrei";
        var end = start + entry.Key.Length;
        if (!entry.Key.EndsWith(Free, StringComparison.Ordinal) || end - Free.Length == gaps.NameLength || end == text.Length || text[end] == ' ')
        {
            return false;
        }

        var wordEnd = WordEnd(text, end);
        var next = wordEnd + 1;
        return next < text.Length && !EndsWithTheWord(gaps.Written, wordEnd) && !JoinerWords.Contains(text[next..WordEnd(text, next)], StringComparer.Ordinal);
    }

    /// <summary>Behind the word that ends at this place of the folded line, no noun follows for it.</summary>
    private static bool EndsWithTheWord(string written, int wordEnd)
    {
        var mark = WordClosedRegex().Matches(written).FirstOrDefault(m => Fold(written[..m.Index]).TrimEnd().Length == wordEnd);
        return mark is not null && (mark.Value[0] == ')' || !char.IsLower(mark.Groups["next"].Value.FirstOrDefault())
            || Fold(mark.Groups["next"].Value).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(IsNoteWord));
    }

    private static int StartOf((TraitEntry Entry, int End) match) => match.End - match.Entry.Key.Length;

    private static Freed At(List<(LineWord Word, Freed Freed)> words, int position) =>
        words.FindLast(w => w.Word.Start <= position).Freed;

    /// <summary>Cuts a text into foods. A bracket belongs to the food in front, unless it opens with "und" or "mit".</summary>
    private FoodsOfText FoodsOf(AsideSplit part, int offset, List<(TraitEntry Entry, int End)> found)
    {
        var text = part.Content;
        var words = new List<LineWord>();
        var joiners = new List<string> { string.Empty };
        var added = part.ExcludedAt is { } from
            ? AddedRegex().Matches(text, from).Select(m => (m.Index, End: m.Index + m.Length)).ToList()
            : [];
        var (food, outer, bracket, inBracket, brackets, piece) = (0, 0, 0, 0, 0, 0);
        var (startedPiece, pieceStart) = (0, offset);
        var opens = false;
        var choices = new HashSet<int>();
        var parenthesis = new List<int>();
        var isChoice = false;
        foreach (Match token in LineTokenRegex().Matches(text))
        {
            if (token.Value == "(")
            {
                (outer, bracket, opens) = (inBracket > 0 ? outer : food, ++brackets, true);
                inBracket = bracket;
                piece++;
                continue;
            }

            if (token.Value == ")")
            {
                (food, bracket, inBracket, opens) = (outer, 0, 0, false);
                piece++;
                continue;
            }

            var folded = Fold(token.Value);
            var isJoiner = token.Groups["joiner"].Success;
            if (isJoiner)
            {
                piece++;
                if (bracket == 0 || opens)
                {
                    joiners.Add(added.Exists(a => a.Index == token.Index) ? AddedWith : JoinerOf(token.Value, folded));
                    food = joiners.Count - 1;
                    bracket = 0;
                }
            }

            opens = false;
            if (folded.Length == 0)
            {
                continue;
            }

            if (piece != startedPiece)
            {
                (startedPiece, pieceStart) = (piece, offset);
            }

            // Behind "oder" a qualifier speaks of the other choice, and so it does anywhere in a bracket with
            // one, see WithoutAlternatives.
            if (AlternativeMarkers.Contains(folded, StringComparer.Ordinal) || (folded == "b" && words is [.., { Text: "z" }]))
            {
                isChoice |= inBracket == 0;
                _ = choices.Add(inBracket);
            }

            var free = isJoiner || isChoice || added.Exists(a => a.Index <= token.Index && token.Index < a.End) ? default : QualifiersIn(folded);
            parenthesis.Add(inBracket);
            words.Add(new(folded, offset, food, bracket, piece, char.IsUpper(token.Value[0]), free,
                found.Exists(f => pieceStart <= StartOf(f) && StartOf(f) < offset + folded.Length && offset < f.End)));
            offset += folded.Length + 1;
        }

        return new([.. words.Zip(parenthesis, (w, p) => p > 0 && choices.Contains(p) ? w with { Free = default } : w)], joiners);
    }

    /// <summary>What the qualifiers of a text take from the food each word belongs to.</summary>
    private static List<(LineWord Word, Freed Freed)> FreedByWord(FoodsOfText text)
    {
        var scopes = text.Words.Where(w => w.IsFree).Select(w => (w.Free, Holds: ScopeOf(w, text))).ToList();
        return text.Words.ConvertAll(w => (w, scopes.Where(s => s.Holds(w)).Aggregate(default(Freed), (all, s) => all.Or(s.Free))));
    }

    /// <summary>The words a qualifier speaks of.</summary>
    private static Func<LineWord, bool> ScopeOf(LineWord free, FoodsOfText text)
    {
        var piece = text.Words.FindAll(w => w.Piece == free.Piece && !IsJoiner(w));
        if (piece.Exists(w => AllOfThemRegex().IsMatch(w.Text)))
        {
            return _ => true;
        }

        var food = free.Food;
        var isAlone = piece.TrueForAll(w => w.IsFree || w.IsShort);

        var isNote = piece.TrueForAll(w => w.IsNote);

        // "Joghurt im Glas, (am besten laktosefrei)" is a note behind a comma like any other.
        if (free.Bracket > 0 && !(isNote && food > 0 && !text.Words.Exists(w => w.Food == food && w.Bracket != free.Bracket)))
        {
            // "(vegane Sahne, Käse)" lists foods of its own; "(frisch, glutenfrei)" describes the one in front.
            var isList = text.Words.Exists(w => w.Bracket == free.Bracket && w.Piece != free.Piece);
            return isList && !isNote ? w => w.Piece == free.Piece : text.InListOf(free) ?? text.WordsOf(food);
        }

        if (free.IsInflected && !piece.Exists(w => w.Start > free.Start && !w.IsFree))
        {
            return text.WordsOf(text.FoodAfterAdjective(food) ?? (isAlone ? text.FoodInFrontOf(food) : null) ?? food);
        }

        if (!isAlone && (free.IsInflected || !text.IsNote(food)))
        {
            // "Pizzateig mit glutenfreiem Mehl" is made of that flour.
            var own = text.WordsOf(food);
            return text.IsBehindWith(food) && piece.Exists(w => FlourRegex().IsMatch(w.Text)) ? AlsoInFront(own, food) : own;
        }

        // A note speaks of the food in front of it. In front of all foods ("glutenfrei: Nudeln") it opens the next one.
        var front = text.FoodInFrontOf(food) ?? (isAlone && food < text.Last ? food + 1 : food);
        var named = text.WordsOf(front);
        return text.IsAddedToDish(front) ? AlsoInFront(named, front) : named;

        Func<LineWord, bool> AlsoInFront(Func<LineWord, bool> words, int from)
        {
            var dish = text.WordsOf(from - 1);
            return w => words(w) || dish(w);
        }
    }

    /// <summary>The "mit" behind an "ohne".</summary>
    private const string AddedWith = "ohne mit";

    private static string JoinerOf(string written, string folded) => written switch
    {
        "," or ";" or "-" or "–" or "—" => ",",
        "&" or "+" => "und",
        _ => folded,
    };

    private static bool IsJoiner(LineWord word) => JoinerWords.Contains(word.Text, StringComparer.Ordinal);

    private static readonly string[] JoinerWords = ["und", "u", "sowie", "plus", "mit", "samt", "nebst", "inkl", "inklusive", "dazu"];

    // Not the "und" of "Salz- und Pfeffermischung", not the decimal comma. A dash between spaces separates like a comma.
    [GeneratedRegex(@"[()]|(?<joiner>(?<![\p{L}\p{M}])(?<!-\s?)(?:und|u(?=\.)|sowie|plus|mit|samt|nebst|inkl|inklusive|dazu)(?![\p{L}\p{M}])|[;&+]|,(?!\d)|(?<=\s)[-–—](?=\s))|[\p{L}\p{M}]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LineTokenRegex();

    [GeneratedRegex("^(?:alles|alle|beides|beide|jeweils|saemtliche|saemtliches|komplett)$", RegexOptions.CultureInvariant)]
    private static partial Regex AllOfThemRegex();

    [GeneratedRegex(@"\)|[,;]\s*(?<next>[^,;()]*)", RegexOptions.CultureInvariant)]
    private static partial Regex WordClosedRegex();

    [GeneratedRegex("(?<!panier)mehl(?:mischung|mix)?$", RegexOptions.CultureInvariant)]
    private static partial Regex FlourRegex();
}
