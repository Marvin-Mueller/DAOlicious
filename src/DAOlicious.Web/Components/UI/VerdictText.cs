using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>
/// User-facing wording for a <see cref="Verdict"/> and the "why?" facts. One place, so
/// list, detail and design page always say the same thing (see docs/design/README.md,
/// "Ampel"). Texts come from the locale files; keys are literal so CI can check them.
/// </summary>
public static class VerdictText
{
    /// <summary>Short label shown next to the colored dot.</summary>
    public static string Label(this Texts t, Verdict v)
    {
        ArgumentNullException.ThrowIfNull(t);
        return v switch
        {
            Verdict.Green => t["Verdict.Green"],
            Verdict.Yellow => t["Verdict.Yellow"],
            Verdict.Red => t["Verdict.Red"],
            _ => t["Verdict.Red"],
        };
    }

    /// <summary>
    /// Short label, with "Ungeprüft" for a Yellow that only comes from lines no list knows
    /// (ADR 0074): same colour as Yellow, but nothing to replace.
    /// </summary>
    public static string Label(this Texts t, Verdict v, bool uncertain)
    {
        ArgumentNullException.ThrowIfNull(t);
        return uncertain && v == Verdict.Yellow ? t["Verdict.Uncertain"] : t.Label(v);
    }

    /// <summary>"Pfeffer: keine Daten": the lines behind an uncertain verdict.</summary>
    public static string Unchecked(this Texts t, IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(names);
        return t["Verdict.Uncertain.Lines", string.Join(", ", names)];
    }

    /// <summary>CSS modifier: ok / warn / stop.</summary>
    public static string Tone(Verdict v) => v switch
    {
        Verdict.Green => "ok",
        Verdict.Yellow => "warn",
        Verdict.Red => "stop",
        _ => "stop",
    };

    /// <summary>One sentence explaining the verdict when no ingredient is flagged.</summary>
    public static string Explanation(this Texts t, Verdict v)
    {
        ArgumentNullException.ThrowIfNull(t);
        return v switch
        {
            Verdict.Green => t["Verdict.Green.Explanation"],
            Verdict.Yellow => t["Verdict.Yellow.Explanation"],
            Verdict.Red => t["Verdict.Red.Explanation"],
            _ => t["Verdict.Red.Explanation"],
        };
    }

    /// <summary>Cooking context a substitution was chosen for; null for "Any".</summary>
    public static string? Context(this Texts t, string context)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(context);
        return context switch
        {
            "Searing" => t["Swap.Context.Searing"],
            "Baking" => t["Swap.Context.Baking"],
            "RawTopping" => t["Swap.Context.RawTopping"],
            "Sauce" => t["Swap.Context.Sauce"],
            _ => null,
        };
    }

    /// <summary>A duration in minutes as "1 h 20 min" in the reader's language.</summary>
    public static string Minutes(this Texts t, int minutes)
    {
        ArgumentNullException.ThrowIfNull(t);
        var (hours, mins) = (Math.Max(0, minutes) / 60, Math.Max(0, minutes) % 60);
        return (hours, mins) switch
        {
            ( > 0, > 0) => t["Time.HoursMinutes", hours, mins],
            ( > 0, 0) => t["Time.Hours", hours],
            _ => t["Time.Minutes", mins],
        };
    }
}
