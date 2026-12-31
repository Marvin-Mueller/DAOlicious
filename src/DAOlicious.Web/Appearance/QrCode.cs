using System.Globalization;
using System.Text;
using QRCoder;

namespace DAOlicious.Web.Appearance;

/// <summary>A QR code as one SVG path, sharp at any size on paper and on the screen (ADR 0093).</summary>
/// <param name="Side">Modules per side, quiet zone included.</param>
/// <param name="Path">The dark modules, one unit each.</param>
public sealed record QrCode(int Side, string Path)
{
    /// <summary>The code for an address; null when it is too long for one that a phone still reads.</summary>
    public static QrCode? Of(string? address)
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

        return new QrCode(rows.Count, path.ToString());
    }
}
