using System.Globalization;

namespace DAOlicious.Data;

/// <summary>What a part of a wish asks for.</summary>
public enum WishKind
{
    /// <summary>A wish the stored recipes have no answer to; it narrows nothing and is shown as not understood.</summary>
    Unread = 0,

    /// <summary>Ready within <see cref="WishPart.Minutes"/>.</summary>
    Time = 1,

    /// <summary>Without the oven.</summary>
    NoOven = 2,

    /// <summary>From the oven.</summary>
    Oven = 3,

    /// <summary>A diet; <see cref="WishPart.Word"/> is its value in the list's address.</summary>
    Diet = 4,

    /// <summary>Without the food or substance <see cref="WishPart.Word"/>.</summary>
    Without = 5,

    /// <summary>In season.</summary>
    Season = 6,

    /// <summary>A favourite.</summary>
    Favorite = 7,

    /// <summary>With what is at home.</summary>
    Pantry = 8,

    /// <summary>A category; <see cref="WishPart.Word"/> is its key.</summary>
    Category = 9,
}

/// <summary>One understood part of a typed wish.</summary>
/// <param name="Kind">What it asks for.</param>
/// <param name="Start">Where it starts in the text, so it can be taken out again.</param>
/// <param name="End">Where it ends.</param>
/// <param name="Word">The food, diet, category or the words nobody understood.</param>
/// <param name="Minutes">The time limit.</param>
/// <param name="Lead">The "ohne" that the foods behind this one hang on; empty when none does.</param>
/// <param name="Next">Where the next of those foods starts.</param>
public sealed record WishPart(WishKind Kind, int Start, int End, string Word = "", int Minutes = 0, string Lead = "", int Next = 0);

/// <summary>
/// Understands what somebody types into the recipe search ("schnell, ohne Ofen, mit Zucchini") by fixed
/// words (<see cref="RecipeWords"/>, docs/features/one-field.md). Pure and the same every time: no model,
/// no network. It only sorts the words; whether a recipe is free of something is decided from its stored rating.
/// </summary>
/// <param name="Parts">What was understood, in the order it was typed.</param>
/// <param name="Words">What is left to search for: every group must be found, one of its words is enough ("Zucchini oder Aubergine").</param>
/// <param name="IsPlain">Nothing but words to search for: the text is an ordinary search.</param>
public sealed record RecipeSentence(IReadOnlyList<WishPart> Parts, IReadOnlyList<IReadOnlyList<string>> Words, bool IsPlain)
{
    /// <summary>What "schnell" means: the first step of the time filter.</summary>
    public const int QuickMinutes = 30;

    /// <summary>Longest time that is taken for a limit.</summary>
    private const int MaxMinutes = 600;

    /// <summary>Longest name of a food in words ("fein gemahlene Mandeln").</summary>
    private const int MaxFoodWords = 3;

    /// <summary>Reads a text.</summary>
    /// <param name="text">What was typed.</param>
    /// <param name="words">The words of the person's language.</param>
    /// <param name="isFood">Whether the app knows a food or substance by this name, so "ohne" can keep its promise.</param>
    /// <param name="freeOf">What a word like "glutenfrei" is free of; null for any other word.</param>
    public static RecipeSentence Read(string? text, RecipeWords words, Func<string, bool> isFood, Func<string, string?> freeOf)
    {
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(isFood);
        ArgumentNullException.ThrowIfNull(freeOf);
        var reader = new Reader(new SentenceTokens(text ?? ""), words, isFood, freeOf);
        return reader.Read();
    }

    /// <summary>The text without one of its parts, tidied up.</summary>
    /// <param name="text">What was typed.</param>
    /// <param name="part">The part to take out.</param>
    public static string Without(string text, WishPart part)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(part);
        var (before, after) = (text[..part.Start].TrimEnd(' ', ','), part.Lead.Length > 0 ? $"{part.Lead} {text[part.Next..]}" : text[part.End..].TrimStart(' ', ','));
        return before.Length == 0 || after.Length == 0 ? before + after : $"{before}, {after}";
    }

    private sealed class Reader(SentenceTokens tokens, RecipeWords words, Func<string, bool> isFood, Func<string, string?> freeOf)
    {
        private readonly List<WishPart> _parts = [];
        private readonly List<List<string>> _search = [];
        private bool _dropped;

        public RecipeSentence Read()
        {
            for (var at = 0; at < tokens.Count;)
            {
                at += Understood(at) is > 0 and var length ? length : Searched(at);
            }

            // "Heute Abend" alone is no wish: then the words themselves are searched, as typed.
            return _parts.Count == 0 && (_search.Count == 0 || !_dropped)
                ? new([], [.. Enumerable.Range(0, tokens.Count).Select(i => (IReadOnlyList<string>)[tokens.Written(i, i)])], IsPlain: true)
                : new(_parts, _search, IsPlain: false);
        }

        /// <summary>How many words from here on are one part of a wish; 0 when they are none.</summary>
        private int Understood(int at)
        {
            foreach (var part in (Func<int, int>[])[Time, Without, Named])
            {
                if (part(at) is > 0 and var length)
                {
                    return length;
                }
            }

            return 0;
        }

        private int Time(int at)
        {
            var over = tokens.LengthAt(at, words.Over);
            var lead = over > 0 ? over : tokens.LengthAt(at, words.UpTo);
            var (minutes, length) = Amount(at + lead);
            if (length == 0)
            {
                (minutes, length) = (QuickMinutes, lead == 0 ? tokens.LengthAt(at, words.Quick) : 0);
            }

            return (length, over) switch
            {
                (0, _) => 0,
                (_, > 0) => Add(WishKind.Unread, at, over + length),
                _ => Add(WishKind.Time, at, lead + length, minutes: minutes),
            };
        }

        private (int Minutes, int Length) Amount(int at)
        {
            foreach (var (minutes, patterns) in words.Durations)
            {
                if (tokens.LengthAt(at, patterns) is > 0 and var named)
                {
                    return (minutes, named);
                }
            }

            var hours = tokens.Is(at + 1, words.Hours);
            var unit = hours ? 60 : 1;
            return (hours || tokens.Is(at + 1, words.Minutes)) && double.TryParse(tokens[at].Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
                && number * unit is >= 1 and <= MaxMinutes and var limit
                ? ((int)limit, 2)
                : (0, 0);
        }

        /// <summary>
        /// "Ohne Ofen", "ohne Milch, Eier und Nüsse". A list goes on over commas as long as foods follow: read the
        /// other way round, somebody who must not eat eggs would be shown egg dishes.
        /// </summary>
        private int Without(int at)
        {
            if (tokens.LengthAt(at, words.NoOven) is > 0 and var cold)
            {
                return Add(WishKind.NoOven, at, cold);
            }

            var no = tokens.LengthAt(at, words.No);
            if (no == 0)
            {
                return FreeOf(at);
            }

            var first = at + no + tokens.LengthAt(at + no, words.Article);
            if (first >= tokens.Count)
            {
                _dropped = true;
                return tokens.Count - at;
            }

            if (tokens.LengthAt(first, words.Oven) is > 0 and var oven)
            {
                return Add(WishKind.NoOven, at, first + oven - at);
            }

            var food = FoodAt(first);
            if (food == 0)
            {
                return Add(WishKind.Unread, at, first + 1 - at);
            }

            _ = Add(WishKind.Without, at, first + food - at, tokens.Written(first, first + food - 1));
            var (end, head) = (first + food, _parts.Count - 1);
            while (Next(end) is var next && FoodAt(next) is > 0 and var more && (next > end || tokens.BreaksBefore(next)))
            {
                _ = Add(WishKind.Without, end, next + more - end, tokens.Written(next, next + more - 1));
                if (end == first + food)
                {
                    _parts[head] = _parts[head] with { Lead = tokens.Written(at, at + no - 1), Next = tokens.Place(next, next).Start };
                }

                end = next + more;
            }

            return end - at;
        }

        /// <summary>Behind "und", "oder ohne" and the like.</summary>
        private int Next(int at)
        {
            at += tokens.LengthAt(at, words.And);
            at += tokens.LengthAt(at, words.No);
            return at + tokens.LengthAt(at, words.Article);
        }

        private int FreeOf(int at)
        {
            if (tokens.LengthAt(at, words.LowHistamine) is > 0 and var low)
            {
                return Add(WishKind.Without, at, low, words.Histamine);
            }

            if (freeOf(tokens[at]) is { } substance)
            {
                return Add(WishKind.Without, at, 1, substance);
            }

            // "Free" first: most words have none behind them, and asking for a food compares every name.
            var food = Enumerable.Range(1, MaxFoodWords).FirstOrDefault(n => tokens.Is(at + n, words.Free));
            return food > 0 && tokens.InOneClause(at, at + food) && isFood(tokens.Written(at, at + food - 1))
                ? Add(WishKind.Without, at, food + 1, tokens.Written(at, at + food - 1))
                : 0;
        }

        private int FoodAt(int at)
        {
            for (var length = Math.Min(MaxFoodWords, tokens.Count - at); length > 0; length--)
            {
                if (tokens.InOneClause(at, at + length - 1) && !IsWish(at) && isFood(tokens.Written(at, at + length - 1)))
                {
                    return length;
                }
            }

            return 0;
        }

        private bool IsWish(int at) => tokens.Is(at, [.. words.Quick, .. words.With, .. words.Filler]);

        private int Named(int at)
        {
            (WishKind Kind, IReadOnlyList<string> Patterns, string Word)[] kinds =
            [
                (WishKind.Oven, words.FromOven, ""),
                (WishKind.Season, words.Season, ""),
                (WishKind.Favorite, words.Favorites, ""),
                (WishKind.Pantry, words.Pantry, ""),
                .. words.Diets.Select(d => (WishKind.Diet, d.Value, d.Key)),
                .. words.Categories.Select(c => (WishKind.Category, c.Value, c.Key)),
                (WishKind.Unread, words.Unread, ""),
            ];
            var (found, length) = kinds.Select(k => (k, Length: tokens.LengthAt(at, k.Patterns))).MaxBy(k => k.Length);
            return length == 0 ? 0 : Add(found.Kind, at, length, found.Word);
        }

        private int Searched(int at)
        {
            if (_search.Count > 0 && at + 1 < tokens.Count && tokens.Is(at, words.Or) && !tokens.Is(at + 1, words.No))
            {
                _search[^1].Add(tokens.Written(at + 1, at + 1));
                _dropped = true;
                return 2;
            }

            if (tokens.LengthAt(at, words.Filler) is > 0 and var filler)
            {
                _dropped = true;
                return filler;
            }

            _search.Add([tokens.Written(at, at)]);
            return 1;
        }

        private int Add(WishKind kind, int at, int length, string word = "", int minutes = 0)
        {
            var (start, end) = tokens.Place(at, at + length - 1);
            _parts.Add(new WishPart(kind, start, end, kind == WishKind.Unread ? tokens.Written(at, at + length - 1) : word, minutes));
            return length;
        }
    }
}
