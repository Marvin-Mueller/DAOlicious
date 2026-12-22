namespace DAOlicious.Domain;

/// <summary>
/// Barcodes of retail products (EAN-8, UPC-A, EAN-13, GTIN-14) in the form the products table
/// keys them by: GTIN-13 or GTIN-14, shorter codes padded with leading zeros. Same rule as
/// <c>normalise_barcode</c> in the ingest (<c>products.py</c>).
/// </summary>
public static class Gtin
{
    private const int Gtin13 = 13;

    /// <summary>
    /// The normalised barcode, or null for anything that is not 8, 12, 13 or 14 digits with a
    /// valid GS1 check digit. Spaces and dashes are ignored (typed numbers).
    /// </summary>
    public static string? Normalise(string? code)
    {
        var digits = new string([.. (code ?? "").Where(c => c is not (' ' or '-'))]);
        var valid = digits.Length is 8 or 12 or 13 or 14 && digits.All(char.IsAsciiDigit) && HasValidCheckDigit(digits);
        return valid ? digits.PadLeft(Math.Max(Gtin13, digits.Length), '0') : null;
    }

    /// <summary>
    /// An 8-digit UPC-E (number system 0 or 1) as its 12-digit UPC-A; anything else stays as it is.
    /// Only the scanner knows that a code is a UPC-E: the digits alone could be an EAN-8. Same rule
    /// as <c>upce_to_upca</c> in the ingest.
    /// </summary>
    public static string ExpandUpcE(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (code.Length != 8 || !code.All(char.IsAsciiDigit) || code[0] is not ('0' or '1'))
        {
            return code;
        }

        var body = code[1..7];
        var middle = body[5] switch
        {
            '0' or '1' or '2' => $"{body[..2]}{body[5]}0000{body[2..5]}",
            '3' => $"{body[..3]}00000{body[3..5]}",
            '4' => $"{body[..4]}00000{body[4]}",
            _ => $"{body[..5]}0000{body[5]}",
        };
        return $"{code[0]}{middle}{code[7]}";
    }

    /// <summary>GS1 check digit: weights 3 and 1 from the right; the last digit makes a multiple of 10.</summary>
    public static bool HasValidCheckDigit(string digits)
    {
        ArgumentNullException.ThrowIfNull(digits);
        var total = 0;
        for (var i = 0; i < digits.Length - 1; i++)
        {
            var fromRight = digits.Length - 2 - i;
            total += (digits[i] - '0') * (fromRight % 2 == 0 ? 3 : 1);
        }

        return (10 - (total % 10)) % 10 == digits[^1] - '0';
    }
}
