using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>The words of a line, told apart into foods and the notes behind them, see TraitMatcher.OwnFood.cs.</summary>
public sealed partial class TraitMatcher
{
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

    private static bool IsNoteWord(string word) => word.Length <= 2 || StateRegex().IsMatch(word) || NoteWordRegex().IsMatch(word);

    [GeneratedRegex("(?:frei|vegan|pflanzlich|vegetarisch|schwefelt)e[mnrs]?$", RegexOptions.CultureInvariant)]
    private static partial Regex InflectedRegex();

    [GeneratedRegex("^(?:bio|typ|sorte|marke|packung|pack|pck|pckg|dose|glas|beutel|am|besten|bitte|nur|auch|roh|frisch|fein|grob|[a-z]+iert|(?:ab|an|auf|aus|ein|tief|vor)?ge[a-z]+(?:t|en))$", RegexOptions.CultureInvariant)]
    private static partial Regex NoteWordRegex();

    [GeneratedRegex("^(?:(?:un)?(?:ge)?(?:paniert|schwefelt)|mehlig)$", RegexOptions.CultureInvariant)]
    private static partial Regex StateRegex();
}
