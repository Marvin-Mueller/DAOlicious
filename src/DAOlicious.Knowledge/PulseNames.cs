using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for the pulses whose parts name another food when they stand apart: read word by
/// word, "Kicher-Erbsen" are peas and "Soja Bohnen" are beans. Also one spelling for dal and for the
/// Indian names of its pulse ("Channa Dhal", "Arhar Dal"), so the entries need each of them once.
/// The label traces have their own twin of the first two (label_traces.py).
/// </summary>
internal static partial class PulseNames
{
    /// <summary>Any gaps and dashes: "Kicher" alone is no food, so the two always belong together.</summary>
    private const string Join = @"[\s\p{Pd}\u00AD\u2212]*";

    /// <summary>
    /// Also broken at a line end ("Kicher- erbsen"), the common misspelling "Kicherbsen" and the Swiss
    /// "Chichererbse" and "Chichererbsli".
    /// </summary>
    [GeneratedRegex($"(?:k|ch)i{Join}cher{Join}(?:er)?b{Join}s{Join}(?:e|li)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Chickpea();

    /// <summary>
    /// One gap or one hyphen, also at a line end ("Soja- bohnen"): in "Soja - Bohnen" the dash separates two foods. Not sprouts, which are
    /// mostly mung beans whatever the pack calls them.
    /// </summary>
    [GeneratedRegex(@"(?<!\p{L})so[jy]a(?:\s+|[\u002D\u2010\u2011]\s*)?bohne(?!n?[\s\u002D\u2010\u2011]*(?:spross|keim))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Soybean();

    [GeneratedRegex(
        @"(?<!\p{L})(?:(?:(?<chana>chann?a)|(?<toor>toor|tur|tuvar|toovar|arhar)|(?<urad>ur[ai]d)|(?<mung>mungo?|moong)|(?<masoor>massoor|masoor|masur))"
        + @"(?:\s+|[\u002D\u2010\u2011]))?(?:dal|dhal|daal|dahl)(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Dal();

    private static readonly string[] DalPulses = ["chana", "toor", "urad", "mung", "masoor"];

    /// <summary>The text with these names in their one spelling.</summary>
    public static string Respell(string text) =>
        Dal().Replace(
            Soybean().Replace(Chickpea().Replace(text, "kichererbse"), "sojabohne"),
            m => DalPulses.FirstOrDefault(p => m.Groups[p].Success) is { } pulse ? $"{pulse} dal" : "dal");
}
