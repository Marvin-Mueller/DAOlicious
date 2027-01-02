namespace DAOlicious.Data;

/// <summary>
/// Goes through a wish word by word (<see cref="RecipeSentence"/>). Words behind "ohne" are never searched for,
/// whether they are known or not: read the other way round, somebody who must not eat eggs would be shown egg dishes.
/// </summary>
internal sealed partial class RecipeSentenceReader(SentenceTokens tokens, RecipeWords words, Func<string, bool> isFood, Func<string, string?> freeOf)
{
    /// <summary>Longest name of a food in words ("fein gemahlene Mandeln").</summary>
    private const int MaxFoodWords = 3;

    private readonly List<WishPart> _parts = [];
    private readonly List<List<string>> _search = [];

    /// <summary>Single words searched for right before the current one, which may be one name with it.</summary>
    private int _run;
    private bool _dropped;
    private Step _last;

    /// <summary>What the words before the current one were.</summary>
    private enum Step
    {
        None = 0,
        Word = 1,
        List = 2,
        Wish = 3,

        /// <summary>A wish that ended a list: without it, the words behind would belong to the list.</summary>
        WishBehindList = 4,
    }

    /// <summary>Reads the whole text.</summary>
    public RecipeSentence Read()
    {
        for (var at = 0; at < tokens.Count;)
        {
            at += First([Wish, List, Or, Searched], at);
        }

        // "Heute Abend" alone is no wish: then the words themselves are searched, as typed.
        return _parts.Count == 0 && (_search.Count == 0 || !_dropped)
            ? new([], [.. Enumerable.Range(0, tokens.Count).Select(i => (IReadOnlyList<string>)[tokens.Written(i, i)])], IsPlain: true)
            : new(_parts, _search, IsPlain: false);
    }

    private int Wish(int at)
    {
        var length = Understood(at);
        if (length > 0)
        {
            (_last, _run) = (_last == Step.List ? Step.WishBehindList : Step.Wish, 0);
        }

        return length;
    }

    /// <summary>How many words from here on are one part of a wish; 0 when they are none.</summary>
    private int Understood(int at) => First([Time, FreeOf, Named], at);

    /// <summary>The first reading that fits here; 0 when none does.</summary>
    private static int First(IEnumerable<Func<int, int>> readings, int at) => readings.Select(read => read(at)).FirstOrDefault(length => length > 0);

    /// <summary>The wish that starts here, without taking it.</summary>
    private (WishKind Kind, int Length) Ahead(int at)
    {
        var known = _parts.Count;
        var length = Understood(at);
        var kind = length > 0 ? _parts[known].Kind : WishKind.Unread;
        _parts.RemoveRange(known, _parts.Count - known);
        return (kind, length);
    }

    /// <summary>"Ohne Ofen", "ohne Milch, Eier und Nüsse": goes on up to "mit" or a wish.</summary>
    private int List(int at)
    {
        var no = tokens.LengthAt(at, words.No);
        if (no == 0)
        {
            return 0;
        }

        // From: the first word not yet in a part. Named: where the thing itself is named, behind "und" and "ohne".
        var (i, from, named, denied, head) = (at + no, at, -1, true, _parts.Count);
        while (i < tokens.Count && !tokens.Is(i, words.With))
        {
            denied &= i == at + no || !tokens.BreaksBefore(i);
            var (kind, length) = Ahead(i);
            if (length > 0 && kind != WishKind.Unread && !denied)
            {
                break;
            }

            if (length == 0 && tokens.LengthAt(i, words.And) is > 0 and var and)
            {
                (i, named, denied) = (i + and, -1, false);
                continue;
            }

            if (length == 0 && tokens.LengthAt(i, words.No) is > 0 and var again)
            {
                (i, named, denied) = (i + again, -1, true);
                continue;
            }

            var wished = length > 0;
            if (!wished)
            {
                (kind, length) = Left(i);
            }
            else
            {
                // "Nicht im Ofen" says it; "kein Dessert" and "keine vegane Sahne" are wishes nothing answers.
                kind = kind == WishKind.Oven ? WishKind.NoOven : WishKind.Unread;
            }

            named = named < 0 ? i : named;
            if (length == 0)
            {
                i += Math.Max(1, Math.Max(tokens.LengthAt(i, words.Article), tokens.LengthAt(i, words.Filler)));
                continue;
            }

            Put(kind, from, named, i, length);
            (i, from, named, denied) = (i + length, i + length, -1, denied && wished && kind == WishKind.Unread);
        }

        _dropped |= _parts.Count == head;
        (_last, _run) = (Step.List, 0);
        return i - at;

        void Put(WishKind kind, int start, int first, int item, int length)
        {
            var second = _parts.Count == head + 1;
            _ = Add(kind, start, item + length - start, kind == WishKind.Without ? tokens.Written(item, item + length - 1) : "");
            if (kind == WishKind.Unread && start != at)
            {
                _parts[^1] = _parts[^1] with { Word = tokens.Written(first, item + length - 1) };
            }

            if (second)
            {
                _parts[head] = _parts[head] with { Lead = tokens.Written(at, at + no - 1), Next = tokens.Place(first, first).Start };
            }
        }
    }

    /// <summary>What a word behind "ohne" leaves out; length 0 for one that only leads to it.</summary>
    private (WishKind Kind, int Length) Left(int at)
    {
        var (oven, food) = (tokens.LengthAt(at, words.Oven), FoodAt(at));
        return (oven, food) switch
        {
            ( > 0, _) when oven >= food => (WishKind.NoOven, oven),
            (_, > 1) => (WishKind.Without, food),
            _ when tokens.Is(at, words.Article) || tokens.Is(at, words.Filler) => (WishKind.Unread, 0),
            (_, 1) => (WishKind.Without, 1),
            _ => (WishKind.Unread, 1),
        };
    }

    /// <summary>"Glutenfrei", "gluten free", and several that share the ending: "gluten- und laktosefrei", "cream and egg free".</summary>
    private int FreeOf(int at)
    {
        if (tokens.LengthAt(at, words.LowHistamine) is > 0 and var low)
        {
            return Add(WishKind.Without, at, low, words.Histamine);
        }

        if (!tokens.Is(at, words.NoOven) && freeOf(tokens[at]) is { } substance)
        {
            return Add(WishKind.Without, at, 1, substance);
        }

        // The ending first: most texts have none, and asking for a food compares every name.
        if (!Enumerable.Range(at + 1, tokens.Count - at - 1).Any(i => tokens.Is(i, words.Free) || (IsCut(at) && freeOf(tokens[i]) is not null)))
        {
            return 0;
        }

        var items = new List<(WishKind Kind, string Word)>();
        for (var i = at; i < tokens.Count;)
        {
            if (items.Count > 0 && IsCut(at) && freeOf(tokens[i]) is { } last)
            {
                return Share(at, i + 1, [.. items, (WishKind.Without, last)]);
            }

            var food = FoodAt(i);
            var length = IsCut(i) ? 1 : food;
            if (length == 0)
            {
                return 0;
            }

            items.Add((food > 0 ? WishKind.Without : WishKind.Unread, tokens.Written(i, i + length - 1)));
            i += length;
            if (tokens.Is(i, words.Free) && !tokens.BreaksBefore(i))
            {
                return Share(at, i + 1, items);
            }

            var and = tokens.LengthAt(i, words.And);
            if (and == 0 && tokens.Before(i).IndexOfAny([',', '&', '/']) < 0)
            {
                return 0;
            }

            i += and;
        }

        return 0;
    }

    /// <summary>Whether a word ends in a hyphen that stands for an ending to come ("gluten- und laktosefrei").</summary>
    private bool IsCut(int at) => tokens.Before(at + 1) is ['-', _, ..];

    /// <summary>One part for each food of a shared ending. Without one of them, the others are written out behind "ohne".</summary>
    private int Share(int at, int end, List<(WishKind Kind, string Word)> items)
    {
        for (var i = 0; i < items.Count; i++)
        {
            _ = Add(items[i].Kind, at, end - at, items[i].Word);
            var others = string.Join(", ", items.Where((_, other) => other != i).Select(o => o.Word));
            _parts[^1] = _parts[^1] with { Word = items[i].Word };
            if (others.Length > 0)
            {
                _parts[^1] = _parts[^1] with
                {
                    Lead = $"{words.No[0]} {others}{(end < tokens.Count && !tokens.Is(end, words.With) ? $" {words.With[0]}" : "")}",
                    Next = end < tokens.Count ? tokens.Place(end, end).Start : _parts[^1].End,
                };
            }
        }

        return end - at;
    }

    private int FoodAt(int at)
    {
        for (var length = Math.Min(MaxFoodWords, tokens.Count - at); length > 0; length--)
        {
            if (tokens.InOneClause(at, at + length - 1)
                && !Enumerable.Range(at, length).Any(i => tokens.Is(i, words.And) || tokens.Is(i, words.With) || tokens.Is(i, words.No))
                && isFood(tokens.Written(at, at + length - 1)))
            {
                return length;
            }
        }

        return 0;
    }

    private int Named(int at)
    {
        (WishKind Kind, IReadOnlyList<string> Patterns, string Word)[] kinds =
        [
            (WishKind.NoOven, words.NoOven, ""),
            (WishKind.Oven, words.FromOven, ""),
            (WishKind.Season, words.Season, ""),
            (WishKind.Favorite, words.Favorites, ""),
            (WishKind.Pantry, words.Pantry, ""),
            .. words.Diets.Select(d => (WishKind.Diet, d.Value, d.Key)),
            .. words.Categories.Select(c => (WishKind.Category, c.Value, c.Key)),
            (WishKind.Unread, words.Unread, ""),
        ];
        var (found, length) = kinds.Select(k => (k, Length: tokens.LengthAt(at, k.Patterns))).MaxBy(k => k.Length);
        return length == 0 || (found.Kind is WishKind.Category or WishKind.Unread && FoodAt(at) > length)
            ? 0
            : Add(found.Kind, at, length, found.Word);
    }

    /// <summary>"Zucchini oder Aubergine", "vegetarisch oder vegan". Between a word and a wish it is shown as not understood.</summary>
    private int Or(int at)
    {
        if (!tokens.Is(at, words.Or))
        {
            return 0;
        }

        var other = at + 1;
        while (!tokens.Is(other, words.No) && Ahead(other).Length == 0 && tokens.LengthAt(other, words.Filler) is > 0 and var filler)
        {
            other += filler;
        }

        if (_last == Step.None || other >= tokens.Count)
        {
            _dropped = true;
            return 1;
        }

        var (kind, length) = Ahead(other);
        if (_last is Step.Wish or Step.WishBehindList && length > 0 && IsChoice(kind) && IsChoice(_parts[^1].Kind))
        {
            var first = _parts.Count - 1;
            _ = Wish(other);
            if (!_parts[first].Or)
            {
                _parts[first] = _parts[first] with { Next = tokens.Place(other, other).Start };
            }

            _parts[^1] = _parts[^1] with { Start = tokens.Place(at, at).Start, Or = true };
            return other + length - at;
        }

        if (_last != Step.Word || length > 0 || tokens.Is(other, words.No))
        {
            return Add(WishKind.Unread, at, 1);
        }

        var name = Enumerable.Range(2, MaxFoodWords - 1).LastOrDefault(n => n <= _run && tokens.InOneClause(at - n, at - 1) && isFood(tokens.Written(at - n, at - 1)));
        if (name > 0)
        {
            _search.RemoveRange(_search.Count - name, name);
            _search.Add([tokens.Written(at - name, at - 1)]);
        }

        var more = Math.Max(1, FoodAt(other));
        _search[^1].Add(tokens.Written(other, other + more - 1));
        (_dropped, _run) = (true, 0);
        return other + more - at;
    }

    /// <summary>Wishes one stored value of a recipe answers, so either of two can be enough.</summary>
    private static bool IsChoice(WishKind kind) =>
        kind is WishKind.Time or WishKind.NoOven or WishKind.Oven or WishKind.Diet or WishKind.Season or WishKind.Favorite or WishKind.Category;

    private int Searched(int at)
    {
        if (_last == Step.WishBehindList && !tokens.Is(at, words.With))
        {
            _parts[^1] = _parts[^1] with { Lead = words.With[0], Next = tokens.Place(at, at).Start };
        }

        if (tokens.LengthAt(at, words.Filler) is > 0 and var filler)
        {
            (_dropped, _run) = (true, 0);
            _last = _last == Step.WishBehindList ? Step.Wish : _last;
            return filler;
        }

        _search.Add([tokens.Written(at, at)]);
        (_last, _run) = (Step.Word, _run + 1);
        return 1;
    }

    private int Add(WishKind kind, int at, int length, string word = "", int minutes = 0)
    {
        var (start, end) = tokens.Place(at, at + length - 1);
        _parts.Add(new WishPart(kind, start, end, kind == WishKind.Unread ? tokens.Written(at, at + length - 1) : word, minutes));
        return length;
    }
}
