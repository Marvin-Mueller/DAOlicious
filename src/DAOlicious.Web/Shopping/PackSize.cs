using System.Globalization;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// How much a paid price bought (wish 27c, docs/features/budget.md point 4): grams, millilitres or pieces.
/// Read from the printed receipt line ("Vollmilch UHT 1l", "Rüebli 0.512 kg", "Eier 6er"),
/// never guessed. With it a recipe line costs the share of the pack it uses. Pure, no I/O.
/// </summary>
/// <param name="Amount">Size in <paramref name="Unit"/>, more than 0.</param>
/// <param name="Unit">One of <see cref="Grams"/>, <see cref="Millilitres"/>, <see cref="Pieces"/>.</param>
public sealed partial record PackSize(decimal Amount, string Unit)
{
    /// <summary>Base unit for weights.</summary>
    public const string Grams = "g";

    /// <summary>Base unit for volumes.</summary>
    public const string Millilitres = "ml";

    /// <summary>Base unit for counted items.</summary>
    public const string Pieces = "stk";

    /// <summary>Largest pack read (100 kg, 100 l or 100 000 pieces); anything larger is a misread.</summary>
    public const decimal Max = 100_000m;

    /// <summary>
    /// The pack size printed in a receipt line's name, times <paramref name="count"/> packs on
    /// that line ("Vollmilch UHT 1l" bought twice = 2000 ml). The last size in the name wins
    /// ("Joghurt 4x125g" = 500 g). Null when the name prints none.
    /// </summary>
    public static PackSize? InName(string? name, int count = 1)
    {
        if (count < 1 || string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var sizes = SizeInName().Matches(name);
        if (sizes.Count == 0)
        {
            return null;
        }

        var match = sizes[^1];
        var times = match.Groups["times"].Success ? int.Parse(match.Groups["times"].Value, CultureInfo.InvariantCulture) : 1;
        return Of(Number(match.Groups["n"].Value), match.Groups["u"].Value, times * count);
    }

    /// <summary>A weighed receipt row ("0.512 kg x 2.90"): the weight bought, or null for pieces.</summary>
    public static PackSize? Weighed(string? quantity, string? unit) =>
        unit is { Length: > 0 } && Number(quantity) is { } q ? Of(q, unit) : null;

    /// <summary>
    /// The base amount of a recipe or list line (amount and unit as the ingest stores them),
    /// or null when it does not convert: no amount, or a unit like "EL", "Bund", "Dose".
    /// A line without a unit counts pieces ("2 Eier").
    /// </summary>
    public static PackSize? OfLine(double? amount, string? unit) =>
        amount is > 0 and < (double)Max ? Of((decimal)amount.Value, string.IsNullOrWhiteSpace(unit) ? Pieces : unit) : null;

    /// <summary>Stored form ("1000 ml") for a form field; read back by <see cref="Parse"/>.</summary>
    public string Invariant() => $"{Amount.ToString("0.###", CultureInfo.InvariantCulture)} {Unit}";

    /// <summary>Reads <see cref="Invariant"/> (or any "1 l", "500 g"); null for empty or tampered input.</summary>
    public static PackSize? Parse(string? text)
    {
        var parts = (text ?? "").Trim().Split(' ', 2, StringSplitOptions.TrimEntries);
        return parts.Length == 2 && Number(parts[0]) is { } n ? Of(n, parts[1]) : null;
    }

    /// <summary>Share of this pack that <paramref name="needed"/> uses (2 for twice the pack); null when the units differ.</summary>
    public decimal? Share(PackSize needed)
    {
        ArgumentNullException.ThrowIfNull(needed);
        return needed.Unit == Unit ? needed.Amount / Amount : null;
    }

    private static PackSize? Of(decimal? amount, string unit, int times = 1)
    {
        var (factor, baseUnit) = unit.Trim().TrimEnd('.').ToUpperInvariant() switch
        {
            "G" or "GR" or "GRAMM" => (1m, Grams),
            "KG" => (1000m, Grams),
            "MG" => (0.001m, Grams),
            "ML" => (1m, Millilitres),
            "CL" => (10m, Millilitres),
            "DL" => (100m, Millilitres),
            "L" or "LT" or "LITER" => (1000m, Millilitres),
            "STK" or "ST" or "ST\u00DCCK" or "ER" or "PCE" or "PC" => (1m, Pieces),
            _ => (0m, ""),
        };
        var size = amount * factor * times;
        return factor > 0 && size is > 0 and <= Max ? new PackSize(decimal.Round(size.Value, 3), baseUnit) : null;
    }

    private static decimal? Number(string? text) =>
        decimal.TryParse((text ?? "").Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) ? n : null;

    // "1l", "0.5 l", "500g", "2,5dl", "4x125g", "6 x 0.5l", "6er", "10 Stk": a number glued to or followed by a unit,
    // standing on its own (not inside "M-Budget2" or a code); optional multipack factor in front.
    [GeneratedRegex(@"(?<![\p{L}\d.,])(?:(?<times>\d{1,2})\s*[x×]\s*)?(?<n>\d{1,5}(?:[.,]\d{1,3})?)\s*(?<u>kg|gr|g|mg|ml|cl|dl|lt|l|stk\.?|st\.?|st\u00FCck|er|pce?)(?![\p{L}\d])", RegexOptions.IgnoreCase)]
    private static partial Regex SizeInName();
}
