using System.Collections.Frozen;
using System.Text.Json;

namespace DAOlicious.Web.Journey;

/// <summary>A country of the culinary journey on the map.</summary>
/// <param name="Code">ISO 3166-1 alpha-2, lower case, as in the recipe id.</param>
/// <param name="Region">The continent it is listed under, one of <see cref="WorldMap.Regions"/>.</param>
/// <param name="Path">Its outline as SVG path data.</param>
/// <param name="Dot">Where a dot stands for a country too small to see; null for the others.</param>
public sealed record MapCountry(string Code, string Region, string Path, (int X, int Y)? Dot);

/// <summary>
/// The culinary journey's world map (docs/features/journey.md), drawn ahead of time by
/// <c>scripts/journey-map/build.cjs</c> and embedded, so the page only fills in what was cooked.
/// </summary>
public sealed class WorldMap
{
    /// <summary>The continents in the order the page lists them.</summary>
    public static readonly IReadOnlyList<string> Regions = ["europe", "asia", "africa", "america", "oceania"];

    private static readonly Lazy<WorldMap> SharedInstance = new(ReadEmbedded);

    private readonly FrozenDictionary<string, MapCountry> _byCode;

    private WorldMap(int width, int height, string rest, IReadOnlyList<MapCountry> countries)
    {
        Width = width;
        Height = height;
        Rest = rest;
        Countries = countries;
        _byCode = countries.ToFrozenDictionary(c => c.Code, StringComparer.Ordinal);
    }

    /// <summary>The map embedded in this assembly.</summary>
    public static WorldMap Shared => SharedInstance.Value;

    /// <summary>Width of the drawing's coordinates.</summary>
    public int Width { get; }

    /// <summary>Height of the drawing's coordinates.</summary>
    public int Height { get; }

    /// <summary>The countries without a dish, as one path.</summary>
    public string Rest { get; }

    /// <summary>The countries with a dish.</summary>
    public IReadOnlyList<MapCountry> Countries { get; }

    /// <summary>The country with this code; null when it has no dish.</summary>
    public MapCountry? Find(string code) => _byCode.GetValueOrDefault(code);

    private static WorldMap ReadEmbedded()
    {
        using var stream = typeof(WorldMap).Assembly.GetManifestResourceStream("DAOlicious.Web.Journey.world-map.json")
            ?? throw new InvalidOperationException("Embedded world-map.json is missing.");
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        return new WorldMap(
            root.GetProperty("width").GetInt32(),
            root.GetProperty("height").GetInt32(),
            root.GetProperty("rest").GetString()!,
            [.. root.GetProperty("countries").EnumerateObject().Select(c => new MapCountry(
                c.Name,
                c.Value.GetProperty("region").GetString()!,
                c.Value.GetProperty("path").GetString()!,
                c.Value.TryGetProperty("dot", out var dot) ? (dot[0].GetInt32(), dot[1].GetInt32()) : null))]);
    }
}
