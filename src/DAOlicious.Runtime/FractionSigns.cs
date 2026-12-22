using System.Globalization;

namespace DAOlicious.Data;

/// <summary>
/// The value of a fraction sign ("½", "⅕"), for every sign Unicode has: the ingest reads them
/// all as amounts, so a line must also scale and convert with each of them.
/// </summary>
internal static class FractionSigns
{
    /// <summary>The value between 0 and 1, or null when <paramref name="c"/> is no fraction sign.</summary>
    internal static double? Value(char c) =>
        !char.IsAscii(c) && CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.OtherNumber
        && CharUnicodeInfo.GetNumericValue(c) is > 0 and < 1 and var value
            ? value
            : null;

    /// <summary>The value of a token that is one fraction sign, or null.</summary>
    internal static double? Value(string token) => token.Length == 1 ? Value(token[0]) : null;
}
