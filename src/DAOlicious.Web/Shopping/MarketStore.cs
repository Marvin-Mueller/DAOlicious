using System.Text.Json;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>A supermarket near the household, as loaded from OpenStreetMap by the ingest.</summary>
/// <param name="Id">OSM id ("node/123").</param>
/// <param name="Chain">Chain key ("migros", "coop", …).</param>
/// <param name="Name">Name from OSM.</param>
/// <param name="Address">Street and place, may be empty.</param>
/// <param name="OpeningHours">OSM opening_hours as written there, may be empty.</param>
/// <param name="Lat">Latitude.</param>
/// <param name="Lon">Longitude.</param>
/// <param name="DistanceM">
/// Distance from the person's (rounded) location in metres; null when the market was found
/// around a map centre, where a distance would mislead.
/// </param>
/// <param name="Hints">Own-brand lines of the chain for substitutes (hand-maintained in the ingest).</param>
/// <param name="Hours">Opening hours as weekly intervals, parsed by the ingest; null in files from before.</param>
/// <param name="HoursComplete">Whether the ingest could read every rule of <paramref name="OpeningHours"/>.</param>
/// <param name="Kind">Kind of shop from the ingest's chain list (<see cref="MarketKinds"/>); null in files from before, read with <see cref="MarketKinds.Of"/>.</param>
public sealed record Market(
    string Id,
    string Chain,
    string Name,
    string Address,
    string OpeningHours,
    double Lat,
    double Lon,
    int? DistanceM,
    IReadOnlyList<MarketHint>? Hints = null,
    IReadOnlyList<MarketHours>? Hours = null,
    bool HoursComplete = false,
    string? Kind = null);

/// <summary>An own-brand line of a chain where substitutes are found ("aha!" at Migros).</summary>
/// <param name="Line">Name of the line, a proper noun (not translated).</param>
/// <param name="Kinds">What it is free of: <see cref="Lactose"/>, <see cref="Gluten"/>.</param>
public sealed record MarketHint(string Line, IReadOnlyList<string> Kinds)
{
    /// <summary>Lactose-free products.</summary>
    public const string Lactose = "lactose";

    /// <summary>Gluten-free products.</summary>
    public const string Gluten = "gluten";

    /// <summary>Kinds the app knows (texts exist for them).</summary>
    public static readonly IReadOnlySet<string> KnownKinds = new HashSet<string>(StringComparer.Ordinal) { Lactose, Gluten };
}

/// <summary>The last loaded markets (<c>markets.json</c>, written by <c>daolicious_ingest.markets</c>).</summary>
/// <param name="LoadedAt">When they were loaded.</param>
/// <param name="RadiusM">Search radius in metres.</param>
/// <param name="Markets">Markets, nearest to the search point first.</param>
/// <param name="Origin">Where the search was centred: <see cref="FromLocation"/> or <see cref="FromMap"/>.</param>
/// <param name="Truncated">More markets were found than kept (zooming in shows the rest).</param>
public sealed record MarketSnapshot(
    DateTimeOffset? LoadedAt, int RadiusM, IReadOnlyList<Market> Markets, string? Origin = null, bool Truncated = false)
{
    /// <summary>Searched around the person's location.</summary>
    public const string FromLocation = "location";

    /// <summary>Searched around a map centre.</summary>
    public const string FromMap = "map";
}

/// <summary>
/// Reads the markets the ingest loaded and keeps the household's favourites in
/// <c>market-favourites.json</c>. Favourites are stored as full copies, so they survive
/// loading markets somewhere else (the snapshot is global). Runtime path: no network,
/// file reads only. <paramref name="gate"/> is the household's lock (ADR 0027); without one
/// the store locks on its own.
/// </summary>
public sealed class MarketStore(string marketsPath, string favouritesPath, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>Markets near the household, next to the profiles (also in the backup).</summary>
    public const string FileName = "markets.json";

    /// <summary>Favourite markets, next to the profiles (also in the backup).</summary>
    public const string FavouritesFileName = "market-favourites.json";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<Market> _favourites = new(favouritesPath, stamp);
    private DateTime _stamp = DateTime.MinValue;
    private MarketSnapshot? _snapshot;

    /// <summary>Path the ingest writes the markets to.</summary>
    public string MarketsPath { get; } = marketsPath;

    /// <summary>The loaded markets, or null when none were loaded yet (or the file is unreadable).</summary>
    public MarketSnapshot? Snapshot()
    {
        lock (_gate)
        {
            var stamp = File.Exists(MarketsPath) ? File.GetLastWriteTimeUtc(MarketsPath) : DateTime.MinValue;
            if (stamp != _stamp)
            {
                _snapshot = Read();
                _stamp = stamp;
            }

            return _snapshot;
        }
    }

    /// <summary>Ids of the favourite markets.</summary>
    public IReadOnlySet<string> FavouriteIds() => Favourites().Select(m => m.Id).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Favourite markets by name (their distances may come from different searches, so they
    /// are no common order). Markets in the loaded list come with their current data; the
    /// others with the copy taken when they were marked.
    /// </summary>
    public IReadOnlyList<Market> Favourites()
    {
        var current = Snapshot()?.Markets.ToDictionary(m => m.Id, StringComparer.Ordinal) ?? [];
        lock (_gate)
        {
            return [.. LoadFavourites()
                .Select(m => current.GetValueOrDefault(m.Id) ?? m)
                .OrderBy(m => m.Name, StringComparer.CurrentCulture)];
        }
    }

    /// <summary>
    /// Removes the mark from a favourite (also one no longer in the loaded list) or marks a
    /// loaded market as favourite. Ids that are neither are ignored.
    /// </summary>
    public void ToggleFavourite(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        var loaded = Snapshot()?.Markets.FirstOrDefault(m => m.Id == id);
        lock (_gate)
        {
            var favourites = LoadFavourites();
            if (favourites.RemoveAll(m => m.Id == id) == 0)
            {
                if (loaded is null)
                {
                    return;
                }

                // The copy keeps no distance: it would read as "from here" long after this search.
                favourites.Add(loaded with { DistanceM = null });
            }

            _favourites.Save(favourites);
        }
    }

    /// <summary>
    /// Adds a shop the household typed in (<see cref="OwnMarket"/>) as a favourite. False when
    /// the household already has <see cref="OwnMarket.MaxPerHousehold"/> own shops.
    /// </summary>
    public bool AddOwn(Market market)
    {
        ArgumentNullException.ThrowIfNull(market);
        lock (_gate)
        {
            var favourites = LoadFavourites();
            if (!OwnMarket.IsOwn(market) || favourites.Count(OwnMarket.IsOwn) >= OwnMarket.MaxPerHousehold)
            {
                return false;
            }

            favourites.Add(market with { DistanceM = null });
            _favourites.Save(favourites);
            return true;
        }
    }

    private List<Market> LoadFavourites() =>
        [.. (_favourites.Load(m => m is { Id.Length: > 0, Name.Length: > 0 }) ?? []).Select(m => Normalize(m) with { DistanceM = null })];

    /// <summary>
    /// Missing or null text fields (backup, hand edit, older ingest) become empty strings,
    /// so the page never trips over them.
    /// </summary>
    private static Market Normalize(Market m) => m with
    {
        Chain = m.Chain ?? "",
        Address = m.Address ?? "",
        OpeningHours = m.OpeningHours ?? "",
        Hours = [.. (m.Hours ?? []).Where(ValidHours)],
        // A dropped entry would silently read as "closed that day": fall back to the raw text.
        HoursComplete = m.HoursComplete && (m.Hours ?? []).All(ValidHours),
        Hints = [.. (m.Hints ?? [])
            .Where(h => h is { Line.Length: > 0 })
            .Select(h => h with { Kinds = [.. (h.Kinds ?? []).Where(MarketHint.KnownKinds.Contains)] })
            .Where(h => h.Kinds.Count > 0)],
    };

    private static bool ValidHours(MarketHours? h) => h is { Day: >= 0 and <= 6, From: not null, To: not null };

    private MarketSnapshot? Read()
    {
        try
        {
            var file = JsonSerializer.Deserialize<MarketSnapshot>(File.ReadAllText(MarketsPath), JsonOptions);
            return file is null
                ? null
                : file with
                {
                    Markets = [.. (file.Markets ?? [])
                        .Where(m => m is { Id.Length: > 0, Name.Length: > 0 })
                        .Select(Normalize)],
                };
        }
        catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException)
        {
            return null;
        }
    }
}
