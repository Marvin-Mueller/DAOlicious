using System.Globalization;

namespace DAOlicious.Data;

/// <summary>Time limits: "unter 30 Minuten", "1 1/2 Stunden", "bis 1 Stunde 30 Minuten".</summary>
internal sealed partial class RecipeSentenceReader
{
    /// <summary>Longest time that is taken for a limit.</summary>
    private const int MaxMinutes = 600;

    private static readonly (char Sign, double Value)[] Fractions = [('¼', 0.25), ('½', 0.5), ('¾', 0.75)];

    private int Time(int at)
    {
        var over = tokens.LengthAt(at, words.Over);
        var lead = over > 0 ? over : tokens.LengthAt(at, words.UpTo);
        var (minutes, length) = Amount(at + lead);
        if (length == 0 && lead > 0)
        {
            lead += tokens.LengthAt(at + lead, words.Article);
            (minutes, length) = Amount(at + lead);
        }

        if (length == 0)
        {
            return lead == 0 && tokens.LengthAt(at, words.Quick) is > 0 and var quick && FoodAt(at) <= quick
                ? Add(WishKind.Time, at, quick, minutes: RecipeSentence.QuickMinutes)
                : 0;
        }

        _ = over > 0 ? Add(WishKind.Unread, at, lead + length) : Add(WishKind.Time, at, lead + length, minutes: minutes);
        if (lead == 0 && Sign(tokens.Ahead(at)) is { } sign)
        {
            _parts[^1] = _parts[^1] with { Start = _parts[^1].Start - tokens.Ahead(at).Length + tokens.Ahead(at).IndexOf(sign.Sign, StringComparison.Ordinal) };
        }

        return lead + length;
    }

    /// <summary>A whole length of time; the longest reading, so "an hour and a half" is never an hour.</summary>
    private (int Minutes, int Length) Amount(int at)
    {
        var (total, length) = Hours(at);
        if (length == 0)
        {
            var (value, digits) = Number(at);
            return digits > 0 && tokens.Is(at + digits, words.Minutes) ? Limit(value, digits + 1) : (0, 0);
        }

        var and = tokens.LengthAt(at + length, words.And);
        var (more, count) = Number(at + length + and);
        var end = at + length + and + count;
        if (count > 0 && tokens.Is(end, words.Minutes))
        {
            return Limit(total + more, end + 1 - at);
        }

        // "1 h 30"
        return count > 0 && and == 0 && more is >= 5 and < 60 && (end == tokens.Count || tokens.BreaksBefore(end))
            ? Limit(total + more, end - at)
            : Limit(total, length);

        static (int Minutes, int Length) Limit(double minutes, int length)
        {
            return minutes is >= 1 and <= MaxMinutes ? ((int)Math.Round(minutes), length) : (0, 0);
        }
    }

    /// <summary>An amount of hours, or one in words, in minutes.</summary>
    private (double Minutes, int Length) Hours(int at)
    {
        var (inWords, named) = words.Durations.Select(d => (d.Key, Length: tokens.LengthAt(at, d.Value))).MaxBy(d => d.Length);
        var (value, digits) = Number(at);
        if (digits == 0 && Sign(tokens.Ahead(at)) is { } sign)
        {
            return tokens.Is(at, words.Hours) ? (sign.Value * 60, 1) : (inWords, named);
        }

        var inside = digits > 0 ? tokens.LengthAt(at + digits, words.Half) : 0;
        if (digits == 0 || !tokens.Is(at + digits + inside, words.Hours))
        {
            return (inWords, named);
        }

        var length = digits + inside + 1;
        var behind = inside == 0 ? tokens.LengthAt(at + length, words.Half) : 0;
        return ((value + (inside + behind > 0 ? 0.5 : 0)) * 60, length + behind);
    }

    /// <summary>A number with its fraction: "1,5", "1/2", "1 1/2", "1½", "1:30"; of a range the upper end.</summary>
    private (double Value, int Length) Number(int at)
    {
        if (!IsNumber(at))
        {
            return (0, 0);
        }

        var value = Parse(tokens[at]);
        if (Sign(tokens.Before(at + 1)) is { } sign)
        {
            return (value + sign.Value, 1);
        }

        if (IsNumber(at + 1))
        {
            var (next, between) = (Parse(tokens[at + 1]), tokens.Before(at + 1).Trim());
            switch (between)
            {
                case "/" when next > 0:
                    return (value / next, 2);
                case ",":
                    return (Parse($"{tokens[at]}.{tokens[at + 1]}"), 2);
                case "" when IsNumber(at + 2) && tokens.Before(at + 2).Trim() == "/" && Parse(tokens[at + 2]) is > 0 and var divisor:
                    return (value + (next / divisor), 3);
                case "-" or "–":
                    var (upper, rest) = Number(at + 1);
                    return (upper, rest + 1);
                default:
                    return (value, 1);
            }
        }

        // "20 bis 30 Minuten"
        return tokens.LengthAt(at + 1, words.UpTo) is > 0 and var to && Number(at + 1 + to) is { Length: > 0 } end
            ? (end.Value, 1 + to + end.Length)
            : (value, 1);
    }

    private bool IsNumber(int at) => tokens[at] is [>= '0' and <= '9', ..];

    private static double Parse(string number)
    {
        var parts = number.Split(':');
        var value = double.Parse(parts[0].Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        return parts.Length == 1 ? value : value + (double.Parse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture) / 60);
    }

    private static (char Sign, double Value)? Sign(string between)
    {
        var at = Array.FindIndex(Fractions, f => between.Contains(f.Sign, StringComparison.Ordinal));
        return at < 0 ? null : Fractions[at];
    }
}
