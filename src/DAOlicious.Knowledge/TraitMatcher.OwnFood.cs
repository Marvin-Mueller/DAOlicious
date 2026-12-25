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
        List<(TraitEntry Entry, int End)> found, IngredientLine foods, AsideSplit name, AsideSplit line, int lineStart, Freed whole, FoodTraits noWheat)
    {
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
    /// "Paniermehl + glutenfreie Nudeln": an ending makes the word speak of a noun that may follow, so "paniermehl
    /// glutenfrei" is not named. Whose word it is, the foods of the line tell; the plain crumbs it frees may hold
    /// wheat just the same, see <see cref="KeptWithoutGluten"/>. Not where the name ends and the written line begins: both
    /// say the same food.
    /// </summary>
    private static bool TakesTheWordOfTheNextFood(TraitEntry entry, string text, int start, NameGaps gaps)
    {
        var end = start + entry.Key.Length;
        return entry.Key.EndsWith(FreeBehind, StringComparison.Ordinal) && end - FreeBehind.Length != gaps.NameLength
            && end < text.Length && text[end] != ' ' && WordEnd(text, end) < text.Length;
    }

    private const string FreeBehind = " glutenfrei";

    /// <summary>
    /// What gluten-free bakes, doughs and crumbs may still hold: the wheat starch they may be made of (plain pasta is
    /// mostly maize or rice), and in a bread full of dried fruit the fructans of the fruit.
    /// </summary>
    private FoodTraits KeptWithoutGluten(TraitEntry entry, FoodTraits removed) =>
        removed.HasFlag(FoodTraits.Gluten)
        && (entry.Bake || entry.Grain == GrainRole.Dough || IsBreadOrBiscuit(entry) || BoughtPasta.Contains(entry.Key) || _crumbs.Exists(c => entry.Key.EndsWith(c, StringComparison.Ordinal)))
            ? entry.Contains & (HoldsDriedFruit(entry) ? FoodTraits.Wheat | FoodTraits.Fructans : FoodTraits.Wheat)
            : FoodTraits.None;

    /// <summary>
    /// What a dough labelled gluten-free may hold (<see cref="TraitEntry.MayGlutenFree"/>). "Pizzateig aus
    /// glutenfreier Mehlmischung" is mixed at home: without the fibres of a bought one, but the flour may hold wheat starch.
    /// </summary>
    private static FoodTraits GlutenFreeMayOf(TraitEntry entry, string text, FoodTraits removed)
    {
        var may = removed.HasFlag(FoodTraits.Gluten) ? entry.MayGlutenFree : FoodTraits.None;
        return may != FoodTraits.None && FromGlutenFreeFlourRegex().Matches(text).Any(m => m.Groups["dough"].Value.Contains(entry.Key, StringComparison.Ordinal))
            ? may & FoodTraits.Wheat
            : may;
    }

    /// <summary>
    /// Fruit sugars and possible sulphites: dried fruit, certain in a "Früchtebrot" and possible in a "Christbrot",
    /// not the fresh apple of an "Apfelschnecke".
    /// </summary>
    private static bool HoldsDriedFruit(TraitEntry entry) =>
        (entry.Contains | entry.MayContain).HasFlag(FoodTraits.Fructose | FoodTraits.Sorbitol) && entry.MayContain.HasFlag(FoodTraits.Sulphites);

    /// <summary>A word in the name says that the food has no lactose ("laktosefreie Milch", "vegane Butter").</summary>
    internal bool TakesLactose(string name) => QualifiersIn(Fold(name)).LactoseFree;

    /// <summary>What the qualifiers of a folded text ("vegan", "glutenfrei") take away.</summary>
    private Freed QualifiersIn(string folded) =>
        _qualifiers.Where(q => Occurrences(folded, q.Key, q.Mode).Any())
            .Aggregate(default(Freed), (all, q) => all.Or(new Freed(q.Removes, q.RemovesAlong, q.RemovesLactose)));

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
        var opening = PieceOpening.Food;
        var pieceFrom = 0;
        var opens = false;
        var optionalIn = 0;
        var choices = new HashSet<int>();
        var parenthesis = new List<int>();
        var isChoice = false;
        foreach (Match token in LineTokenRegex().Matches(text))
        {
            if (token.Value == "(")
            {
                (outer, bracket, opens) = (inBracket > 0 ? outer : food, ++brackets, true);
                inBracket = bracket;
                (piece, pieceFrom) = (piece + 1, token.Index + 1);
                continue;
            }

            if (token.Value == ")")
            {
                (food, bracket, inBracket, opens) = (outer, 0, 0, false);
                (piece, pieceFrom) = (piece + 1, token.Index + 1);
                continue;
            }

            var folded = Fold(token.Value);
            var isJoiner = token.Groups["joiner"].Success;
            if (isJoiner)
            {
                (piece, pieceFrom) = (piece + 1, token.Index + token.Length);
                if (bracket == 0 || opens)
                {
                    optionalIn = folded == OptionalWith ? inBracket : optionalIn;
                    var joiner = added.Exists(a => a.Index == token.Index) ? AddedWith : JoinerOf(token.Value, folded);
                    joiners.Add(inBracket > 0 && inBracket == optionalIn ? OptionalWith : joiner);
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
                opening = OpeningOf(text, pieceFrom);
            }

            // Behind "oder" a qualifier speaks of the other choice, and so it does anywhere in a bracket with
            // one, see WithoutAlternatives.
            if (AlternativeMarkers.Contains(folded, StringComparer.Ordinal) || (folded == "b" && words is [.., { Text: "z" }]))
            {
                isChoice |= inBracket == 0;
                _ = choices.Add(inBracket);
            }

            var free = isJoiner || isChoice || added.Exists(a => a.Index <= token.Index && token.Index < a.End)
                || part.Prepared.Any(p => p.Start <= token.Index && token.Index < p.End) ? default : QualifiersIn(folded);
            parenthesis.Add(inBracket);
            words.Add(new(folded, offset, food, bracket, piece, char.IsUpper(token.Value[0]), free,
                found.Exists(f => pieceStart <= StartOf(f) && StartOf(f) < offset + folded.Length && offset < f.End), opening));
            offset += folded.Length + 1;
        }

        return new([.. words.Zip(parenthesis, (w, p) => p > 0 && choices.Contains(p) ? w with { Free = default } : w)], joiners);
    }

    /// <summary>What the qualifiers of a text take from the food each word belongs to.</summary>
    private static List<(LineWord Word, Freed Freed)> FreedByWord(FoodsOfText text)
    {
        var scopes = text.Words.Where(w => w.IsFree).Select(w => (w.Free, Holds: ScopeOf(w, text))).ToList();

        // The word itself names nothing: "Alkoholfreies, helles Bier" holds no alcohol.
        return text.Words.ConvertAll(w => (w, scopes.Where(s => s.Holds(w)).Aggregate(w.Free, (all, s) => all.Or(s.Free))));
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

    /// <summary>A "mit oder ohne", and in a bracket that begins one also every further joiner.</summary>
    private const string OptionalWith = "mit ohne";

    private static string JoinerOf(string written, string folded) => written switch
    {
        "," or ";" or "-" or "–" or "—" => ",",
        "&" or "+" => "und",
        _ => folded,
    };

    private static bool IsJoiner(LineWord word) => JoinerWords.Contains(word.Text, StringComparer.Ordinal);

    private static readonly string[] JoinerWords = ["und", "u", "sowie", "plus", "mit", OptionalWith, "samt", "nebst", "inkl", "inklusive", "dazu"];

    // Not the "und" of "Salz- und Pfeffermischung", not the decimal comma. A dash between spaces separates like a comma.
    [GeneratedRegex(@"[()]|(?<joiner>(?<![\p{L}\p{M}])(?<!-\s?)(?:und|u(?=\.)|sowie|plus|mit(?:/ohne)?|samt|nebst|inkl|inklusive|dazu)(?![\p{L}\p{M}])|[;&+]|,(?!\d)|(?<=\s)[-–—](?=\s))|[\p{L}\p{M}]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LineTokenRegex();

    [GeneratedRegex("^(?:alles|alle|beides|beide|jeweils|saemtliche|saemtliches|komplett)$", RegexOptions.CultureInvariant)]
    private static partial Regex AllOfThemRegex();

    [GeneratedRegex(@"(?<dough>\p{L}+(?:[ -]\p{L}+)?) (?:aus|mit) glutenfrei\p{L}* (?:\p{L}+ )?\p{L}*mehl", RegexOptions.CultureInvariant)]
    private static partial Regex FromGlutenFreeFlourRegex();

    [GeneratedRegex("(?<!panier)mehl(?:mischung|mix)?$", RegexOptions.CultureInvariant)]
    private static partial Regex FlourRegex();
}
