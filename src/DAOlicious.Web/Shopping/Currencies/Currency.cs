using System.Text.RegularExpressions;

namespace DAOlicious.Web.Shopping.Currencies;

/// <summary>The currencies the app can tell apart, as ISO codes.</summary>
public static partial class Currency
{
    /// <summary>Swiss franc.</summary>
    public const string Franc = "CHF";

    /// <summary>Euro.</summary>
    public const string Euro = "EUR";

    /// <summary>Every currency a household can choose as its own.</summary>
    public static IReadOnlyList<string> All { get; } = [Franc, Euro];

    /// <summary>What stands behind an amount.</summary>
    public static string Symbol(string currency) => currency == Euro ? "\u20ac" : currency;

    /// <summary>A known code, or null.</summary>
    public static string? Known(string? code) => All.FirstOrDefault(c => string.Equals(c, code?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The one currency a text names ("2,40 €", "CHF 2.40", a whole receipt), or null when it names none
    /// or both: Swiss receipts near the border print the total in euros too.
    /// </summary>
    public static string? In(string? text)
    {
        return (Euros().IsMatch(text ?? ""), Francs().IsMatch(text ?? "")) switch
        {
            (true, false) => Euro,
            (false, true) => Franc,
            _ => null,
        };
    }

    [GeneratedRegex(@"\u20ac|(?<!\p{L})EUR(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Euros();

    [GeneratedRegex(@"(?<!\p{L})(?:CHF|SFR)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Francs();
}
