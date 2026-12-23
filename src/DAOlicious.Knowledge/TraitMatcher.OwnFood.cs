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

    /// <summary>A word of a line and the food it belongs to.</summary>
    /// <param name="Text">The word, folded.</param>
    /// <param name="Start">Where it stands in the folded line.</param>
    /// <param name="Food">Number of its food in the line.</param>
    /// <param name="Bracket">Number of the bracket that describes this food; 0 = outside.</param>
    /// <param name="Piece">Number of its piece between two separators.</param>
    /// <param name="Capital">Written with a capital.</param>
    /// <param name="Free">What it takes away; default for any other word.</param>
    /// <param name="IsEntry">Part of an entry that begins in its own piece, unlike the "getrocknet" of "Aprikosen, getrocknet".</param>
    private sealed record LineWord(string Text, int Start, int Food, int Bracket, int Piece, bool Capital, Freed Free, bool IsEntry)
    {
        public bool IsFree => Free != default;

        /// <summary>A qualifier with an ending ("glutenfreie") stands in front of its noun, one without may stand behind it.</summary>
        public bool IsInflected => IsFree && InflectedRegex().IsMatch(Text);

        /// <summary>An amount or a unit ("2 EL"), not the "Ei".</summary>
        public bool IsShort => Text.Length <= 2 && !IsEntry;

        /// <summary>Names no food: "geröstet", and also "paniert", which brings traits of its own; not "Gersten".</summary>
        public bool IsNote => IsFree || IsShort || StateRegex().IsMatch(Text) || (!IsEntry && NoteWordRegex().IsMatch(Text));
    }

    /// <summary>One text of a line, cut into its foods.</summary>
    private sealed class FoodsOfText
    {
        private readonly List<string> _joiners;
        private readonly bool _hasCapitals;
        private readonly bool[] _isOnlyFree;
        private readonly bool[] _isNote;
        private readonly int[] _owners;

        /// <param name="words">The words of the text.</param>
        /// <param name="joiners">What stands in front of each food: "", ",", "und", "mit" or <see cref="AddedWith"/>.</param>
        public FoodsOfText(List<LineWord> words, List<string> joiners)
        {
            Words = words;
            _joiners = joiners;
            _hasCapitals = words.Exists(w => w.Capital);
            var byFood = words.Where(w => !IsJoiner(w)).ToLookup(w => w.Food);
            _isOnlyFree = [.. joiners.Select((_, food) => byFood[food].All(w => w.IsFree))];

            // "Aprikosen, getrocknet, ungeschwefelt"; what "und" or "mit" adds is a food.
            _isNote = [.. joiners.Select((joiner, food) => joiner == "," && IsOnlyNotes(byFood[food]))];

            // A note goes with the food in front of it: its "getrocknet" brings the sulphites of the apricots.
            _owners = new int[joiners.Count];
            for (var food = 0; food < _owners.Length; food++)
            {
                _owners[food] = IsFood(food) ? food : FoodInFrontOf(food) ?? food;
            }
        }

        public List<LineWord> Words { get; }

        public int Last => _joiners.Count - 1;

        /// <summary>true = no joiner tells foods apart, neither in the line nor in a bracket ("Sauce (vegane Sahne, Käse)").</summary>
        public bool IsOneFood => _joiners.Count < 2
            && Words.Where(w => w.Bracket > 0).GroupBy(w => w.Bracket).All(b => b.DistinctBy(w => w.Piece).Count() == 1);

        public bool IsNote(int food) => _isNote[food];

        public bool IsBehindWith(int food) => _joiners[food] is "mit" or AddedWith;

        /// <summary>What the dish in front holds instead of the food it leaves out ("Quiche ohne Speck mit Sahne").</summary>
        public bool IsAddedToDish(int food) => _joiners[food] == AddedWith;

        /// <summary>The food and the notes behind it, also when asked for one of the notes.</summary>
        public Func<LineWord, bool> WordsOf(int food)
        {
            var owner = _owners[food];
            return w => _owners[w.Food] == owner;
        }

        /// <summary>
        /// What a word without a noun speaks of in a bracket that lists: the nearest food in front ("(Sahne, vegan,
        /// Käse)"). Null when the bracket names one food at most, or none in front: then it describes the whole bracket.
        /// </summary>
        public Func<LineWord, bool>? InListOf(LineWord free)
        {
            var named = Words.Where(w => w.Bracket == free.Bracket && !IsJoiner(w)).GroupBy(w => w.Piece).Where(p => !IsOnlyNotes(p)).Select(p => p.Key).ToList();
            if (named.Count < 2)
            {
                return null;
            }

            var isBehind = named[0] < free.Piece;
            if (!isBehind && !free.IsInflected)
            {
                return null;
            }

            var from = isBehind ? named.FindLast(p => p < free.Piece) : named[0];
            var to = named.Find(p => p > from) is > 0 and var next ? next : int.MaxValue;
            return w => w.Bracket == free.Bracket && w.Piece >= from && w.Piece < to;
        }

        public int? FoodInFrontOf(int food)
        {
            for (var i = food - 1; i >= 0; i--)
            {
                if (IsFood(i))
                {
                    return i;
                }
            }

            return null;
        }

        /// <summary>
        /// The food whose noun follows an adjective without one: "glutenfreie und vegane Nudeln". Null when
        /// it does not follow, as in "Butter, vegane, Milch".
        /// </summary>
        public int? FoodAfterAdjective(int food)
        {
            var isFirst = FoodInFrontOf(food) is null;
            var next = food + 1;
            while (next <= Last && (_isOnlyFree[next] || (isFirst && _isNote[next])))
            {
                next++;
            }

            return next <= Last && !_isNote[next] && Words.Find(w => w.Food == next && !IsJoiner(w)) is { } first
                && (isFirst || Words.Exists(w => w.Food == food + 1 && w.IsInflected) || (_hasCapitals && !first.Capital))
                    ? next
                    : null;
        }

        private bool IsOnlyNotes(IEnumerable<LineWord> words) =>
            words.All(w => w.IsNote || (_hasCapitals && !w.Capital && !w.IsEntry));

        private bool IsFood(int food) => !_isNote[food] && !_isOnlyFree[food];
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

    private static bool IsNoteWord(string word) => word.Length <= 2 || StateRegex().IsMatch(word) || NoteWordRegex().IsMatch(word);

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

    [GeneratedRegex("(?:frei|vegan|pflanzlich|vegetarisch|schwefelt)e[mnrs]?$", RegexOptions.CultureInvariant)]
    private static partial Regex InflectedRegex();

    [GeneratedRegex("^(?:alles|alle|beides|beide|jeweils|saemtliche|saemtliches|komplett)$", RegexOptions.CultureInvariant)]
    private static partial Regex AllOfThemRegex();

    [GeneratedRegex("^(?:bio|typ|sorte|marke|packung|pack|pck|pckg|dose|glas|beutel|am|besten|bitte|nur|auch|roh|frisch|fein|grob|[a-z]+iert|(?:ab|an|auf|aus|ein|tief|vor)?ge[a-z]+(?:t|en))$", RegexOptions.CultureInvariant)]
    private static partial Regex NoteWordRegex();

    [GeneratedRegex(@"\)|[,;]\s*(?<next>[^,;()]*)", RegexOptions.CultureInvariant)]
    private static partial Regex WordClosedRegex();

    [GeneratedRegex("^(?:(?:un)?(?:ge)?(?:paniert|schwefelt)|mehlig)$", RegexOptions.CultureInvariant)]
    private static partial Regex StateRegex();

    [GeneratedRegex("(?<!panier)mehl(?:mischung|mix)?$", RegexOptions.CultureInvariant)]
    private static partial Regex FlourRegex();
}
