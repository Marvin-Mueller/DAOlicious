using System.Globalization;
using System.Text;
using QRCoder;

namespace DAOlicious.Web.Cookbooks;

/// <summary>A QR code as one SVG path, so it prints sharp at any size (ADR 0091).</summary>
/// <param name="Side">Modules per side, quiet zone included.</param>
/// <param name="Path">The dark modules, one unit each.</param>
public sealed record PaperQr(int Side, string Path)
{
    /// <summary>The code for an address; null when it is too long for one that a phone still reads from paper.</summary>
    public static PaperQr? Of(string? address)
    {
        if (string.IsNullOrWhiteSpace(address) || address.Length > 500)
        {
            return null;
        }

        using var data = QRCodeGenerator.GenerateQrCode(address, QRCodeGenerator.ECCLevel.M);
        var rows = data.ModuleMatrix;
        var path = new StringBuilder();
        for (var y = 0; y < rows.Count; y++)
        {
            for (var x = 0; x < rows.Count; x++)
            {
                if (!rows[y][x])
                {
                    continue;
                }

                // Neighbours as one bar: single squares show hairlines between them in some PDF viewers.
                var from = x;
                while (x + 1 < rows.Count && rows[y][x + 1])
                {
                    x++;
                }

                _ = path.Append(CultureInfo.InvariantCulture, $"M{from} {y}h{x - from + 1}v1h-{x - from + 1}z");
            }
        }

        return new PaperQr(rows.Count, path.ToString());
    }
}
