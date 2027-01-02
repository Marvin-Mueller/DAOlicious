using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Recipes;

/// <summary>How an oven heats.</summary>
public enum OvenMode
{
    /// <summary>Top and bottom heat.</summary>
    Conventional = 0,

    /// <summary>A fan moves the hot air.</summary>
    Fan = 1,
}

/// <summary>One oven temperature of a step whose mode the recipe names, as the household cooks it.</summary>
/// <param name="Text">The words in the shown step ("180 °C Umluft").</param>
/// <param name="Label">The temperature alone ("180 °C").</param>
/// <param name="Mode">The mode of <paramref name="Text"/>; null while the step names both and the household has said neither.</param>
/// <param name="Conventional">The temperature with top and bottom heat ("200 °C").</param>
/// <param name="Fan">The temperature with fan ("180 °C").</param>
/// <param name="Named">The one mode the recipe names; null when it names both.</param>
/// <param name="Changed">Whether <paramref name="Text"/> differs from the recipe's words.</param>
public sealed record OvenSetting(string Text, string Label, OvenMode? Mode, string Conventional, string Fan, OvenMode? Named, bool Changed)
{
    /// <summary>Element id of the sheet that offers both temperatures; steps with the same two share it.</summary>
    public string SheetId { get; init; } = $"oven-{Digits(Conventional)}-{Digits(Fan)}";

    /// <summary>The setting with its words changed, as for the device's measures; it keeps its sheet.</summary>
    /// <param name="shown">What the device makes of a piece of step text.</param>
    public OvenSetting In(Func<string, string> shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        return this with { Text = shown(Text), Label = shown(Label), Conventional = shown(Conventional), Fan = shown(Fan), SheetId = SheetId };
    }

    private static string Digits(string label) => string.Concat(label.Where(c => char.IsAsciiDigit(c) || c == '-'));
}

/// <summary>
/// Oven temperatures in the household's own mode (docs/plans/kitchen-fit.md, A1). Only a temperature
/// whose mode the recipe names is read: a bare one could mean either, so it stays as written, and
/// so does the whole step it stands in, or the step would mix two scales.
/// Fan is top and bottom heat less <see cref="Difference"/> degrees. Reads the stored, metric step.
/// </summary>
public static partial class StepOven
{
    /// <summary>What a fan saves, in degrees Celsius.</summary>
    public const int Difference = 20;

    private const int Coldest = 50;
    private const int Hottest = 300;

    /// <summary>The step in the household's mode, and its oven temperatures in reading order.</summary>
    /// <param name="step">The step as stored.</param>
    /// <param name="oven">The household's mode; null = not known, so the step stays as written.</param>
    public static (string Step, IReadOnlyList<OvenSetting> Settings) Apply(string step, OvenMode? oven)
    {
        ArgumentNullException.ThrowIfNull(step);
        var found = Read(step);
        if (found.Count == 0)
        {
            return (step, []);
        }

        var shown = new StringBuilder(step.Length + 16);
        var settings = new List<OvenSetting>(found.Count);
        var at = 0;
        foreach (var span in found)
        {
            if (span.For(step, oven) is not { } setting)
            {
                return (step, []);
            }

            _ = shown.Append(step, at, span.Start - at).Append(setting.Text);
            settings.Add(setting);
            at = span.End;
        }

        return (shown.Append(step, at, step.Length - at).ToString(), settings);
    }

    /// <summary>
    /// The oven temperatures of the step that are read to the end. A step is read whole or not at all: next to a
    /// temperature, a mode word or a bracket that is not understood, a changed number would contradict the rest.
    /// </summary>
    private static List<Span> Read(string step)
    {
        if (Fahrenheit().IsMatch(step))
        {
            return [];
        }

        // The inside of a roast and the water of a bath are no setting of the oven, and no mode word is theirs.
        var heats = Temperature().Matches(step).Select(Heat.Of).OfType<Heat>().Where(heat => StepScenes.IsOvenHeat(step, heat.Start)).ToList();
        if (heats.Count == 0)
        {
            return [];
        }

        foreach (Match word in Mode().Matches(step))
        {
            if (!Bind(step, heats, word))
            {
                return [];
            }
        }

        var spans = new List<Span>();
        for (var i = 0; i < heats.Count; i++)
        {
            var heat = heats[i];
            var span = i + 1 < heats.Count ? Pair(step, heat, heats[i + 1]) : null;
            i += span is null ? 0 : 1;
            span ??= heat.Mode is not null && Closed(step, heat.End, heat.Opened) is { } end ? new(heat.Start, end, heat, null) : null;
            if (span is null)
            {
                return [];
            }

            spans.Add(span);
        }

        return spans;
    }

    /// <summary>Gives the mode word to the temperature it stands with: the one before it, or the one after it where a bracket, comma or "or" starts anew.</summary>
    /// <returns>False when the word stands with no temperature, or names the oven itself ("a fan oven"), which no number can replace.</returns>
    private static bool Bind(string step, List<Heat> heats, Match word)
    {
        var before = heats.FindLast(h => h.Mode is null && h.End <= word.Index && Leads().IsMatch(step[h.End..word.Index]));
        var after = heats.Find(h => h.Mode is null && h.Start >= word.Index + word.Length && Follows().IsMatch(step[(word.Index + word.Length)..h.Start]));
        var anew = before is not null && step.AsSpan(before.End, word.Index - before.End).Trim().Length > 0;
        var mode = word.Groups["fan"].Success ? OvenMode.Fan : OvenMode.Conventional;
        if (word.Value.EndsWith("oven", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (after is not null && (before is null || anew))
        {
            after.Take(word, mode, opened: false);
            return true;
        }

        before?.Take(word, mode, opened: step.AsSpan(before.End, word.Index - before.End).Contains('('));
        return before is not null;
    }

    /// <summary>Two temperatures side by side for the two modes; one of them may go unnamed when it is the hotter or cooler one as it must be.</summary>
    private static Span? Pair(string step, Heat first, Heat second)
    {
        var between = step[first.End..second.Start];
        if ((first.Mode ?? second.Mode) is null || first.Mode == second.Mode || !Joins().IsMatch(between) || (first.High is null) != (second.High is null))
        {
            return null;
        }

        var fan = (first.Mode ?? Other(second.Mode!.Value)) == OvenMode.Fan ? first : second;
        var conventional = ReferenceEquals(fan, first) ? second : first;
        var gap = conventional.Low - fan.Low;
        var sameStep = conventional.High is not { } top || top - fan.High == gap;
        var both = first.Mode is not null && second.Mode is not null;
        // An unnamed second number must end the pair in plain sight, or words behind it may still say what it is.
        var ends = second.Mode is not null || Ends().IsMatch(step.AsSpan(second.End));
        return gap is >= 10 and <= 30 && sameStep && (both || gap == Difference) && ends
            && Closed(step, second.End, between.Contains('(', StringComparison.Ordinal) || second.Opened) is { } end
            ? new(first.Start, end, conventional, fan)
            : null;
    }

    /// <summary>Where the span ends: behind the bracket it opened. Null when that bracket goes on with something else.</summary>
    private static int? Closed(string step, int end, bool opened)
    {
        if (!opened)
        {
            return end;
        }

        var rest = step.AsSpan(end);
        var bracket = rest.TrimStart();
        return bracket.StartsWith(")") ? end + (rest.Length - bracket.Length) + 1 : null;
    }

    private static OvenMode Other(OvenMode mode) => mode == OvenMode.Fan ? OvenMode.Conventional : OvenMode.Fan;

    /// <summary>One or two temperatures that say the same thing for the two modes.</summary>
    /// <param name="Start">Where the words start in the step.</param>
    /// <param name="End">Where they end.</param>
    /// <param name="First">The only temperature, or the one for top and bottom heat.</param>
    /// <param name="Fan">The one for fan when the step names two.</param>
    private sealed record Span(int Start, int End, Heat First, Heat? Fan)
    {
        /// <returns>Null when the other mode would be hotter or colder than an oven goes: nothing to offer.</returns>
        internal OvenSetting? For(string step, OvenMode? oven)
        {
            var (conventional, fan) = Fan is null
                ? (First.Mode == OvenMode.Conventional ? First : null, First.Mode == OvenMode.Fan ? First : null)
                : (First, Fan);
            var named = Fan is null ? First.Mode : null;
            var labels = (Conventional: conventional?.Label(step, 0) ?? fan!.Label(step, Difference), Fan: fan?.Label(step, 0) ?? conventional!.Label(step, -Difference));
            var written = step[Start..End];
            if (labels.Conventional is null || labels.Fan is null)
            {
                return null;
            }

            if (oven is not { } mode || mode == named)
            {
                return new(written, (Fan is null ? First : conventional!).Label(step, 0)!, named, labels.Conventional, labels.Fan, named, false);
            }

            var own = mode == OvenMode.Fan ? fan : conventional;
            var label = mode == OvenMode.Fan ? labels.Fan : labels.Conventional;
            var word = own?.Word ?? Words.Of((conventional?.Word is null ? fan ?? conventional! : conventional).Language, mode);
            return new($"{label} {word}", label, mode, labels.Conventional, labels.Fan, named, true);
        }
    }

    /// <summary>A temperature, with the mode word that stands with it.</summary>
    private sealed class Heat
    {
        private readonly Match _match;

        private Heat(Match match, int low, int? high)
        {
            (_match, Low, High, Start, End) = (match, low, high, match.Index, match.Index + match.Length);
        }

        internal int Low { get; }

        internal int? High { get; }

        internal int Start { get; private set; }

        internal int End { get; private set; }

        internal OvenMode? Mode { get; private set; }

        /// <summary>The mode in the recipe's words.</summary>
        internal string? Word { get; private set; }

        /// <summary>The word stands in a bracket opened behind the temperature.</summary>
        internal bool Opened { get; private set; }

        internal string Language { get; private set; } = "de";

        internal static Heat? Of(Match match)
        {
            var low = int.Parse(match.Groups["low"].ValueSpan, CultureInfo.InvariantCulture);
            int? high = match.Groups["high"].Success ? int.Parse(match.Groups["high"].ValueSpan, CultureInfo.InvariantCulture) : null;
            return low >= Coldest && (high ?? low) <= Hottest && (high ?? low) >= low ? new(match, low, high) : null;
        }

        internal void Take(Match word, OvenMode mode, bool opened)
        {
            (Mode, Word, Opened) = (mode, word.Value, opened);
            Language = (word.Groups["en"].Success, word.Groups["es"].Success, word.Groups["gsw"].Success) switch
            {
                (true, _, _) => "en",
                (_, true, _) => "es",
                (_, _, true) => "gsw",
                _ => "de",
            };
            (Start, End) = (Math.Min(Start, word.Index), Math.Max(End, word.Index + word.Length));
        }

        /// <summary>The temperature as the recipe writes it, hotter or cooler by <paramref name="shift"/>; null when no oven goes there.</summary>
        internal string? Label(string step, int shift)
        {
            if (Low + shift < Coldest || (High ?? Low) + shift > Hottest)
            {
                return null;
            }

            var (low, high) = (_match.Groups["low"], _match.Groups["high"]);
            var label = new StringBuilder().Append(CultureInfo.InvariantCulture, $"{Low + shift}");
            if (high.Success)
            {
                _ = label.Append(step, low.Index + low.Length, high.Index - low.Index - low.Length).Append(CultureInfo.InvariantCulture, $"{High + shift}");
            }

            var last = high.Success ? high : low;
            return label.Append(step, last.Index + last.Length, _match.Index + _match.Length - last.Index - last.Length).ToString();
        }
    }

    /// <summary>The mode words the app writes where the recipe names only the other mode.</summary>
    private static class Words
    {
        internal static string Of(string language, OvenMode mode) => (language, mode) switch
        {
            ("en", OvenMode.Fan) => "fan",
            ("en", _) => "top and bottom heat",
            ("es", OvenMode.Fan) => "con ventilador",
            ("es", _) => "calor arriba y abajo",
            ("gsw", OvenMode.Conventional) => "Ober-/Underhitz",
            (_, OvenMode.Fan) => "Umluft",
            _ => "Ober-/Unterhitze",
        };
    }

    private const RegexOptions Options = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

    /// <summary>Degrees Celsius, single or as a range; no Fahrenheit and no bare number.</summary>
    [GeneratedRegex(@"(?<![\d,.]|\d/)(?<low>\d{2,3})(?:\s?(?:-|\u2013|bis|to|a)\s?(?<high>\d{2,3}))?\s?(?:[\u00b0\u00ba]\s?C\b|[\u00b0\u00ba](?!\s?F)|Grad(?:\sCelsius)?\b|degrees(?:\sCelsius)?\b|grados\b)", Options, RegexLimits.MatchMs)]
    private static partial Regex Temperature();

    /// <summary>The two modes in the three languages of the steps. No grill setting and no device named after its air.</summary>
    [GeneratedRegex(
        @"(?<fan>\b(?:Umluft|Hei(?:ss|\u00df)luft)\b(?![-\s]?(?:grill|fritt))|(?<en>\bfan(?:[-\s](?:oven|forced|assisted))?\b|\bconvection\b)|(?<es>\bcon ventilador\b|\bventilador\b|\bconvecci[o\u00f3]n\b|\bcon aire\b))"
        + @"|(?<conv>\bOber-?\s?(?:/|und|&|\+)?\s?-?\s?Unterhitze\b|(?<gsw>\bOber-?\s?(?:/|und|&|\+)?\s?-?\s?Underhitz\b)|\bO\.?\s?/\s?U\b\.?(?:-Hitze)?|(?<en>\btop(?:\s(?:and|&)\s|\s?/\s?|-)bottom heat\b|\bconventional(?:\s(?:oven|heat))?\b)|(?<es>\bcalor arriba y abajo\b))",
        Options, RegexLimits.MatchMs)]
    private static partial Regex Mode();

    /// <summary>A second scale beside the Celsius one: changing one of the two would make them disagree.</summary>
    [GeneratedRegex(@"\d\s?[\u00b0\u00ba]\s?F\b|Fahrenheit|\bGas\s?(?:mark|Stufe)", Options, RegexLimits.MatchMs)]
    private static partial Regex Fahrenheit();

    /// <summary>Behind the last number of a pair: the bracket closes, the sentence ends or goes on after a comma.</summary>
    [GeneratedRegex(@"^\s*(?:[).,;:!]|$)", Options, RegexLimits.MatchMs)]
    private static partial Regex Ends();

    /// <summary>What may stand between a temperature and the mode word behind it.</summary>
    [GeneratedRegex(@"^[\s,(/]*(?:(?:oder|bzw\.?|or|o|und|and|y|bei|mit|with|con)\s)?$", Options, RegexLimits.MatchMs)]
    private static partial Regex Leads();

    /// <summary>What may stand between a mode word and the temperature behind it.</summary>
    [GeneratedRegex(@"^[\s:,]*(?:(?:bei|auf|mit|von|at|to|a|de)\s)?$", Options, RegexLimits.MatchMs)]
    private static partial Regex Follows();

    /// <summary>What may stand between the two temperatures of a pair.</summary>
    [GeneratedRegex(@"^[\s,;(/]*(?:(?:oder|bzw\.?|or|o|und|and|y)\s)?[\s(]*$", Options, RegexLimits.MatchMs)]
    private static partial Regex Joins();
}
