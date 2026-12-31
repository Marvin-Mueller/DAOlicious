using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Several markets on one trip and a market per line (48b, docs/features/multi-market-trip.md):
/// the trip is an ordered list of stops (current first), and each line may carry the market
/// it is bought at (<see cref="ShoppingEntry.MarketId"/>, null = anywhere).
/// </summary>
public sealed partial class ShoppingListStore
{
    /// <summary>The trip's markets in order, the current one first; empty when no trip runs.</summary>
    public IReadOnlyList<string> TripMarketIds()
    {
        lock (_gate)
        {
            var trip = _trip.Load(t => t is not null)?.FirstOrDefault();
            if (trip?.MarketId is not { Length: > 0 } current)
            {
                return [];
            }

            // Files written before 48b hold one market and no further stops.
            return [current, .. (trip.Next ?? []).Where(id => !string.IsNullOrWhiteSpace(id) && id != current).Distinct(StringComparer.Ordinal)];
        }
    }

    /// <summary>When the running trip got its first market; null without a trip, or when that is not known.</summary>
    public DateTimeOffset? TripStartedAt()
    {
        lock (_gate)
        {
            return _trip.Load(t => t is not null)?.FirstOrDefault() is { MarketId.Length: > 0 } trip ? trip.StartedAt : null;
        }
    }

    /// <summary>
    /// The market of the current trip, else the one of the last trip (remembered when the
    /// trip ended), so the next shop can suggest it first; null when there was none.
    /// </summary>
    public string? LastTripMarketId()
    {
        lock (_gate)
        {
            var trip = _trip.Load(t => t is not null)?.FirstOrDefault();
            return trip?.MarketId is { Length: > 0 } current ? current : trip?.LastMarketId;
        }
    }

    /// <summary>
    /// "Auch hier": adds the market as the last stop of the trip; without a running trip it
    /// becomes the current one. A market already on the trip stays where it is.
    /// </summary>
    public void AddTripStop(string? marketId)
    {
        if (string.IsNullOrWhiteSpace(marketId))
        {
            return;
        }

        lock (_gate)
        {
            var stops = TripMarketIds();
            var id = marketId.Trim();
            if (!stops.Contains(id, StringComparer.Ordinal))
            {
                SaveTripLocked([.. stops, id], FirstOf(stops));
            }
        }
    }

    /// <summary>Clock for the time of a tick (<see cref="ShoppingEntry.DoneAt"/>) and the start and end of a trip.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>The market of the trip that ended last, and when; null while a trip runs or when no time is known.</summary>
    public (string MarketId, DateTimeOffset At)? EndedTrip()
    {
        lock (_gate)
        {
            return _trip.Load(t => t is not null)?.FirstOrDefault() is { MarketId: null or "", LastMarketId: { } last, EndedAt: { } at } ? (last, at) : null;
        }
    }

    /// <summary>
    /// Takes the market off the trip. The current market is followed by the next stop, the
    /// last one ends the trip (remembered for the next shop, as <see cref="ChooseTrip"/>).
    /// </summary>
    public void RemoveTripStop(string? marketId)
    {
        lock (_gate)
        {
            var stops = TripMarketIds();
            SaveTripLocked([.. stops.Where(s => s != marketId?.Trim())], FirstOf(stops));
        }
    }

    /// <summary>
    /// "Jetzt hier": the market becomes the current stop; the market you were at goes to the end
    /// of the trip, so the lines bought anywhere move on with you (plan point 4).
    /// </summary>
    public void MakeTripStopCurrent(string? marketId)
    {
        lock (_gate)
        {
            var stops = TripMarketIds();
            var id = marketId?.Trim();
            if (id is null || stops.Count < 2 || stops[0] == id || !stops.Contains(id, StringComparer.Ordinal))
            {
                return;
            }

            SaveTripLocked([id, .. stops.Skip(1).Where(s => s != id), stops[0]], stops[0]);
        }
    }

    /// <summary>
    /// Somebody opened the app at this market (docs/features/in-store.md): a stop of the trip becomes
    /// the current one, any other market takes the current one's place. Unlike
    /// <see cref="ChooseTrip"/>, being there twice does not end the trip.
    /// </summary>
    public void ArriveAt(string marketId)
    {
        lock (_gate)
        {
            var stops = TripMarketIds();
            if (stops.Contains(marketId, StringComparer.Ordinal))
            {
                MakeTripStopCurrent(marketId);
            }
            else
            {
                ChooseTrip(marketId);
            }
        }
    }

    /// <summary>
    /// Puts the trip's stops in <paramref name="order"/> (48d, "Nach Öffnungszeiten ordnen"); the
    /// first becomes the current one. Ignored unless it holds at least two of the trip's stops and
    /// nothing else; stops it leaves out (e.g. a market that is no favourite any more) follow
    /// in their current order.
    /// </summary>
    public void ReorderTrip(IReadOnlyList<string> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        lock (_gate)
        {
            var stops = TripMarketIds();
            if (order.Count < 2 || order.Distinct(StringComparer.Ordinal).Count() != order.Count || !order.All(stops.Contains))
            {
                return;
            }

            SaveTripLocked([.. order, .. stops.Where(id => !order.Contains(id, StringComparer.Ordinal))], stops[0]);
        }
    }

    /// <summary>
    /// Sets the market every entry of the line <paramref name="key"/> is bought at (null or empty:
    /// anywhere). Returns false when no entry has that key. Whether the market is one of the
    /// household's favourites is the caller's check.
    /// </summary>
    public bool SetLineMarket(string key, string? marketId)
    {
        ArgumentNullException.ThrowIfNull(key);
        return SetLineMarkets([(key, marketId)]) > 0;
    }

    /// <summary>
    /// Sets the market of several lines at once (explicit states from the offline sync, plan
    /// point 7): the last word per line wins, keys no entry has are skipped, so a replay changes
    /// nothing. Returns how many of the keys were found. Favourites are the caller's check.
    /// </summary>
    public int SetLineMarkets(IReadOnlyCollection<(string Key, string? MarketId)> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var wanted = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var (key, marketId) in changes)
        {
            if (!string.IsNullOrEmpty(key))
            {
                wanted[key] = string.IsNullOrWhiteSpace(marketId) ? null : marketId.Trim();
            }
        }

        if (wanted.Count == 0)
        {
            return 0;
        }

        var found = new HashSet<string>(StringComparer.Ordinal);
        Change(all =>
        {
            for (var i = 0; i < all.Count; i++)
            {
                var key = ShoppingList.KeyOf(all[i].Name);
                if (!wanted.TryGetValue(key, out var market))
                {
                    continue;
                }

                _ = found.Add(key);
                if (all[i].MarketId != market)
                {
                    all[i] = all[i] with { MarketId = market };
                }
            }
        });
        return found.Count;
    }

    /// <summary>
    /// The market an item is usually bought at (the household's product memory, 11c), by merge
    /// key; null when none is remembered or that market is no longer a favourite. Set by
    /// <see cref="Household.HouseholdStores"/>; without it new lines start at "anywhere".
    /// </summary>
    public Func<string, string?>? UsualMarket { get; init; }

    /// <summary>
    /// New entries join the market of the line they merge into (plan point 1), so a line never
    /// splits between two markets; a new line takes the item's usual market (plan point 2).
    /// Entries that already carry a market keep it.
    /// </summary>
    private IEnumerable<ShoppingEntry> WithLineMarkets(IReadOnlyList<ShoppingEntry> existing, IEnumerable<ShoppingEntry> added)
    {
        var onList = existing.Select(e => ShoppingList.KeyOf(e.Name)).ToHashSet(StringComparer.Ordinal);
        var markets = existing
            .Where(e => !string.IsNullOrWhiteSpace(e.MarketId))
            .GroupBy(e => ShoppingList.KeyOf(e.Name), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().MarketId, StringComparer.Ordinal);
        return added.Select(e =>
        {
            if (e.MarketId is not null)
            {
                return e;
            }

            var key = ShoppingList.KeyOf(e.Name);
            if (markets.TryGetValue(key, out var line))
            {
                return e with { MarketId = line };
            }

            // "Egal wo" chosen for a line on the list stays; only a new line asks the memory.
            var usual = onList.Contains(key) ? null : UsualMarket?.Invoke(key);
            return usual is null ? e : e with { MarketId = usual };
        });
    }

    /// <summary>
    /// The entry ticked off now, with the market it was bought at (its own, else the trip's current one),
    /// or open again. The trip may move on, what lies in the cart stays from there. A tick made offline keeps
    /// its own time; one whose age says no day (<see cref="ShoppingWalks.MaxAge"/>) counts from now.
    /// </summary>
    private ShoppingEntry Ticked(ShoppingEntry entry, bool done, TimeSpan ago = default) =>
        entry with { Done = done, DoneAt = done ? Clock.GetUtcNow() - (ago > TimeSpan.Zero && ago <= ShoppingWalks.MaxAge ? ago : TimeSpan.Zero) : null, BoughtAt = done ? entry.MarketId ?? FirstOf(TripMarketIds()) : null };

    private static string? FirstOf(IReadOnlyList<string> stops) => stops.Count > 0 ? stops[0] : null;

    /// <summary>
    /// Writes the trip's stops (call inside the lock). An empty list ends the trip and remembers
    /// <paramref name="current"/> for the next one. A split for shopping together by department
    /// belongs to the market it was made for, so it ends when the current market changes; a split
    /// by market ends only with the trip (docs/features/shopping-together.md).
    /// </summary>
    private void SaveTripLocked(List<string> stops, string? current)
    {
        if (stops.SequenceEqual(TripMarketIds()))
        {
            return;
        }

        if (FirstOf(stops) != current && TogetherEndsWithMarket(tripEnds: stops.Count == 0))
        {
            _ = EndTogetherLocked();
        }

        _trip.Save([stops.Count == 0
            ? new ShoppingTrip("", LastMarketId: current, EndedAt: Clock.GetUtcNow())
            : new ShoppingTrip(stops[0], Next: stops.Count > 1 ? [.. stops.Skip(1)] : null, StartedAt: current is null ? Clock.GetUtcNow() : TripStartedAt())]);
        Bump();
    }
}
