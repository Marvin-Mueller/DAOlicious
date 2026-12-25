using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Shopping;

/// <summary>A chain's logo.</summary>
/// <param name="Url">Address with a version, so a changed file is loaded again.</param>
/// <param name="Ratio">Width by height: the page keeps the room before the picture is there.</param>
/// <param name="Plate">Too dark for a dark page: there it stands on a light plate.</param>
public sealed record MarketLogo(string Url, double Ratio, bool Plate = false);

/// <summary>
/// The logos of the chains (docs/features/market-logos.md): SVG or PNG files named by chain key
/// ("migros.png", or "migros.plate.png" for one that is too dark for a dark page) in a folder
/// that is not part of this repository. Read once at the start; without a folder there are none and
/// the market's name is shown. They are trademarks and for private use alone: a second household
/// switches them off at once, without anybody having to think of it.
/// </summary>
public sealed class MarketLogos
{
    /// <summary>Setting with the folder; unset means no logos.</summary>
    public const string PathKey = "Daolicious:MarketLogosPath";

    /// <summary>Where the files are served.</summary>
    public const string WebPath = "/market-logos";

    private const string PlateMark = ".plate";

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private readonly Dictionary<string, MarketLogo> _logos = [];
    private readonly HouseholdRegistry _households;

    /// <summary>Reads the logos in <paramref name="folder"/>.</summary>
    public MarketLogos(string? folder, HouseholdRegistry households)
    {
        _households = households;
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return;
        }

        Folder = Path.GetFullPath(folder);
        foreach (var file in Directory.EnumerateFiles(Folder))
        {
            var ratio = Path.GetExtension(file) switch
            {
                ".svg" => RatioOfSvg(file),
                ".png" => RatioOfPng(file),
                _ => null,
            };
            if (ratio is not null)
            {
                var version = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)))[..8];
                var name = Path.GetFileNameWithoutExtension(file);
                var plate = name.EndsWith(PlateMark, StringComparison.Ordinal);
                _logos[plate ? name[..^PlateMark.Length] : name] = new($"{WebPath}/{Path.GetFileName(file)}?v={version}", ratio.Value, plate);
            }
        }
    }

    /// <summary>The folder the files are served from; null without logos.</summary>
    public string? Folder { get; }

    /// <summary>Whether there are logos and they may be shown.</summary>
    public bool MayShow => _logos.Count > 0 && _households.IsOnlyHousehold;

    /// <summary>The logo of the market's chain, if there is one and the market goes by that name.</summary>
    public MarketLogo? Of(Market market)
    {
        ArgumentNullException.ThrowIfNull(market);
        return GoesByTheChainsName(market) && MayShow ? _logos.GetValueOrDefault(market.Chain) : null;
    }

    /// <summary>One chain key can cover shops with logos of their own.</summary>
    private static bool GoesByTheChainsName(Market market) =>
        market.Chain.Length > 0
        && market.Name.StartsWith(MarketChains.Name(market.Chain), StringComparison.OrdinalIgnoreCase)
        && market.Chain switch
        {
            "aldi" => !market.Name.Contains("nord", StringComparison.OrdinalIgnoreCase),
            "netto" => market.Name.Contains("marken", StringComparison.OrdinalIgnoreCase),
            _ => true,
        };

    /// <summary>From the view box, else from width and height; null when the file says neither.</summary>
    private static double? RatioOfSvg(string file)
    {
        try
        {
            using var reader = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
            var root = XDocument.Load(reader).Root;
            var box = ((string?)root?.Attribute("viewBox") ?? "").Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
            var (width, height) = box.Length == 4 ? (box[2], box[3]) : ((string?)root?.Attribute("width"), (string?)root?.Attribute("height"));
            return Number(width) is { } w && Number(height) is { } h ? w / h : null;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>Width and height stand at a fixed place in the header.</summary>
    private static double? RatioOfPng(string file)
    {
        var bytes = File.ReadAllBytes(file).AsSpan();
        return bytes.Length > 24 && bytes[..8].SequenceEqual(PngSignature)
            ? (double)BinaryPrimitives.ReadUInt32BigEndian(bytes[16..]) / Math.Max(1, BinaryPrimitives.ReadUInt32BigEndian(bytes[20..]))
            : null;
    }

    private static double? Number(string? text) =>
        double.TryParse(text?.Replace("px", "", StringComparison.Ordinal), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0 ? value : null;
}
