using System.Globalization;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>
/// The weight or volume of a line someone typed ("1/2 kg Hackfleisch", "6 Butter 250g"). Stricter than
/// <see cref="PackSize.InName"/>, which reads printed receipt lines: any number that is left
/// unexplained makes the size unknown, because a wrong amount at the border costs more than none. Pure.
/// </summary>
public static partial class LineSize
{
    /// <summary>The size of everything the line stands for, or null when it is not certain.</summary>
    public static PackSize? Of(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var text = Percent().Replace(Spelled(name), " ");
        if (Fraction().Match(text) is { Success: true } part && decimal.Parse(part.Groups["d"].Value, CultureInfo.InvariantCulture) is > 0 and var divisor)
        {
            var whole = part.Groups["w"].Success ? decimal.Parse(part.Groups["w"].Value, CultureInfo.InvariantCulture) : 0;
            var amount = whole + (decimal.Parse(part.Groups["n"].Value, CultureInfo.InvariantCulture) / divisor);
            return HasNumber(text[part.Length..]) ? null : PackSize.OfLine((double)amount, part.Groups["u"].Value);
        }

        var count = Count().Match(text);
        var rest = count.Success ? text[count.Length..] : text;
        return HasNumber(Size().Replace(rest, " ", 1))
            ? null
            : PackSize.InName(rest, count.Success ? int.Parse(count.Groups["c"].Value, CultureInfo.InvariantCulture) : 1);
    }

    private static string Spelled(string name) => name
        .Replace("½", " 1/2", StringComparison.Ordinal).Replace("¼", " 1/4", StringComparison.Ordinal)
        .Replace("¾", " 3/4", StringComparison.Ordinal).Replace("⅓", " 1/3", StringComparison.Ordinal);

    private static bool HasNumber(string text) => text.Any(char.IsDigit);

    [GeneratedRegex(@"\d+(?:[.,]\d+)?\s*%")]
    private static partial Regex Percent();

    // "1/2 kg", "1 1/2 l"
    [GeneratedRegex(@"^\s*(?:(?<w>\d{1,2})\s+)?(?<n>\d{1,2})\s*/\s*(?<d>\d{1,2})\s*(?<u>kg|gr|g|ml|cl|dl|lt|l)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Fraction();

    // "6 Butter 250g", "2x Hackfleisch 500 g": a count in front of a word that is no unit, not the "2 x 250g" of a multipack.
    [GeneratedRegex(@"^\s*(?<c>\d{1,2})\s*(?:[x×]\s+(?=\p{L})|(?<=\d)\s+(?!(?:kg|gr|g|mg|ml|cl|dl|lt|l|x)\b)(?=\p{L}))", RegexOptions.IgnoreCase)]
    private static partial Regex Count();

    [GeneratedRegex(@"(?:\d{1,2}\s*[x×]\s*)?\d+(?:[.,]\d+)?\s*(?:kg|gr|g|mg|ml|cl|dl|lt|l)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Size();
}
