using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// The household's shopping list in <c>shopping-list.json</c> next to the DB. User state like
/// the profiles; a missing or empty file means an empty list. All changes are serialised.
/// Every change bumps <see cref="Version"/>, which the app API compares; open pages follow the
/// household's stamp instead (<see cref="Pwa.LiveEndpoints"/>). The market chosen for
/// this trip lives next to it in <c>shopping-trip.json</c>: shared like the list, and cleared
/// when the list is emptied. <paramref name="gate"/> is the household's lock (ADR 0027); without
/// one the store locks on its own.
/// </summary>
public sealed partial class ShoppingListStore(string filePath, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>File name next to the profiles (also in the backup, <see cref="Operations.DataFiles"/>).</summary>
    public const string FileName = "shopping-list.json";

    /// <summary>The market chosen for this trip, next to the list (also in the backup).</summary>
    public const string TripFileName = "shopping-trip.json";

    /// <summary>Maximum length of an own entry.</summary>
    public const int MaxNameLength = ShoppingList.MaxNameLength;

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<ShoppingEntry> _file = new(filePath, stamp);
    private readonly UndoBin<ShoppingEntry> _removed = new(e => e.Id);
    private readonly JsonListFile<ShoppingTrip> _trip = new(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(filePath))!, TripFileName), stamp);

    /// <summary>
    /// A fresh prefix per process: after a restart every app reads the list once instead of
    /// missing a change made while it was disconnected.
    /// </summary>
    private static readonly string Boot = Guid.NewGuid().ToString("N")[..8];

    private long _changes;

    /// <summary>Clock for the time of a tick (<see cref="ShoppingEntry.DoneAt"/>).</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>Changes with every write that changes something; opaque to callers, only compared for equality.</summary>
    public string Version => $"{Boot}.{Interlocked.Read(ref _changes)}";

    /// <summary>
    /// All entries to buy in insertion order; what the recipes leave out is <see cref="LeftOut"/>.
    /// Items that are probably running low join first (<see cref="RunningLow"/>).
    /// </summary>
    public IReadOnlyList<ShoppingEntry> GetAll()
    {
        lock (_gate)
        {
            AddRunningLow();
            return [.. ShoppingList.Bought(Load())];
        }
    }

    /// <summary>
    /// The entries to buy as they are stored, for work in the background: unlike <see cref="GetAll"/>
    /// it adds nothing that is running low, which only happens when somebody reads the list.
    /// </summary>
    public IReadOnlyList<ShoppingEntry> Stored()
    {
        lock (_gate)
        {
            return [.. ShoppingList.Bought(Load())];
        }
    }

    /// <summary>
    /// Puts a recipe on the list; entries it already had there are replaced (no doubles).
    /// Lines that were already ticked off stay ticked off when the same name comes back.
    /// </summary>
    public void SetRecipe(string recipeId, IReadOnlyList<ShoppingEntry> entries) => SetRecipe(recipeId, entries, null);

    /// <summary>
    /// Puts a recipe on the list for one origin (<see cref="ShoppingEntry.Batch"/>). A single
    /// recipe (null) replaces only its own earlier single entries; a week of the plan replaces
    /// the single entries and its own earlier entries, but never another week's, so shopping
    /// next week does not wipe this week's amounts of the same dish.
    /// </summary>
    public void SetRecipe(string recipeId, IReadOnlyList<ShoppingEntry> entries, string? batch) =>
        ChangeStored(all =>
        {
            bool Replaced(ShoppingEntry e)
            {
                return e.RecipeId == recipeId && (e.Batch is null || e.Batch == batch);
            }

            var done = all
                .Where(e => Replaced(e) && e.Done)
                .GroupBy(e => ShoppingList.KeyOf(e.Name), StringComparer.Ordinal)
                .ToDictionary(line => line.Key, line => line.Max(e => e.DoneAt), StringComparer.Ordinal);
            var before = ShoppingList.Bought(all).ToList();
            var putBack = PutBack(all.Where(e => e.RecipeId == recipeId), entries);
            _ = all.RemoveAll(Replaced);
            all.AddRange(WithLineMarkets(before, putBack.Select(e => e with
            {
                Batch = batch,
                Done = e.LeftOut is not true && (e.Done || done.ContainsKey(ShoppingList.KeyOf(e.Name))),
                DoneAt = e.LeftOut is not true ? done.GetValueOrDefault(ShoppingList.KeyOf(e.Name)) : null,
            })));
        });

    /// <summary>
    /// Adds an own entry (trimmed, max <see cref="MaxNameLength"/>), with the name of the account
    /// that added it, under <paramref name="department"/> (null or unknown: "other"). Returns
    /// false for empty input.
    /// </summary>
    public bool AddOwn(string? name, string? addedBy = null, string? department = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var clean = ShoppingList.CleanName(name);
        Change(all => all.AddRange(WithLineMarkets(all, [new ShoppingEntry(StoreText.NewId(), clean, null, null, null, [], false, null, null, false,
            AddedBy: addedBy, Department: KnownDepartment(department))])));
        return true;
    }

    /// <summary>Prefix of the ids of entries typed in without a connection (ADR 0017).</summary>
    public const string OfflineIdPrefix = "o-";

    /// <summary>
    /// Adds own entries typed in on a phone without a connection (ADR 0017). Each carries an id
    /// made on the device, so a sync sent twice after a flaky connection adds it only once.
    /// Ids that are not 8 to 64 letters, digits or hyphens are skipped, like empty names.
    /// <paramref name="department"/> gives the department per item, from its device id and
    /// cleaned name (null: "other"). Returns the device ids that were new, so a replay adds
    /// and returns nothing.
    /// </summary>
    public IReadOnlyList<string> AddOwnOffline(
        IReadOnlyCollection<(string Id, string Name)> items, string? addedBy = null,
        Func<(string Id, string Name), string?>? department = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        var fresh = items
            .Where(i => StoreText.IsDeviceId(i.Id) && !string.IsNullOrWhiteSpace(i.Name))
            .Select(i => (i.Id, Name: ShoppingList.CleanName(i.Name)))
            .DistinctBy(i => i.Id, StringComparer.Ordinal)
            .ToList();
        if (fresh.Count == 0)
        {
            return [];
        }

        List<string> added = [];
        Change(all =>
        {
            var known = all.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var item in fresh.Where(i => !known.Contains(OfflineIdPrefix + i.Id)))
            {
                all.AddRange(WithLineMarkets(all, [new ShoppingEntry(OfflineIdPrefix + item.Id, item.Name, null, null, null, [], false, null, null, false,
                    AddedBy: addedBy, Department: KnownDepartment(department?.Invoke(item)))]));
                added.Add(item.Id);
            }
        });
        return added;
    }

    /// <summary>A known department key; "other" and anything unknown are stored as null, like before.</summary>
    private static string? KnownDepartment(string? key) =>
        ShoppingDepartments.Normalize(key) is var known && known != ShoppingDepartments.Other ? known : null;

    /// <summary>Ticks a merged line off, or back on when all its entries are already done.</summary>
    public void Toggle(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        Change(all =>
        {
            var before = all.ToList();
            var matching = all.Where(e => ShoppingList.KeyOf(e.Name) == key).ToList();
            var done = !matching.All(e => e.Done);
            for (var i = 0; i < all.Count; i++)
            {
                if (ShoppingList.KeyOf(all[i].Name) == key)
                {
                    all[i] = all[i] with { Done = done, DoneAt = done ? all[i].DoneAt ?? Clock.GetUtcNow() : null };
                }
            }

            LearnTicks(before, all);
        });
    }

    /// <summary>
    /// Sets lines to an explicit state (ticked off or open again), as sent by a phone that
    /// ticked them off without a connection (ADR 0017), with how long <paramref name="ago"/> a line
    /// was ticked where the phone said so. Unlike <see cref="Toggle"/> this is
    /// safe to replay: the last word per line wins, lines removed meanwhile are skipped.
    /// </summary>
    public void SetDone(IReadOnlyCollection<(string Key, bool Done)> changes, IReadOnlyDictionary<string, TimeSpan>? ago = null)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var wanted = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var (key, done) in changes)
        {
            if (!string.IsNullOrEmpty(key))
            {
                wanted[key] = done;
            }
        }

        if (wanted.Count == 0)
        {
            return;
        }

        Change(all =>
        {
            var before = all.ToList();
            for (var i = 0; i < all.Count; i++)
            {
                if (wanted.TryGetValue(ShoppingList.KeyOf(all[i].Name), out var done) && all[i].Done != done)
                {
                    all[i] = all[i] with { Done = done, DoneAt = done ? all[i].DoneAt ?? Clock.GetUtcNow() : null };
                }
            }

            LearnTicks(before, all, ago);
        });
    }

    /// <summary>
    /// Moves a merged line to another store department (another aisle): every entry of the line
    /// gets it, so the line sits under that heading and in the walking order. Unknown departments
    /// and keys change nothing. Returns whether the list has a line with <paramref name="key"/>
    /// (moved, or already in that department).
    /// </summary>
    public bool Move(string? key, string? department)
    {
        if (string.IsNullOrEmpty(key) || department is null || !ShoppingDepartments.Order.Contains(department, StringComparer.Ordinal))
        {
            return false;
        }

        var stored = KnownDepartment(department);
        var matched = false;
        Change(all =>
        {
            for (var i = 0; i < all.Count; i++)
            {
                if (ShoppingList.KeyOf(all[i].Name) != key)
                {
                    continue;
                }

                matched = true;
                if (all[i].Department != stored)
                {
                    all[i] = all[i] with { Department = stored };
                }
            }
        });
        return matched;
    }

    /// <summary>
    /// A planned dish moved to another day: its open lines to buy fresh on the cooking day
    /// (<see cref="ShoppingEntry.FreshOn"/>) follow it.
    /// </summary>
    public void MoveFreshDay(string? recipeId, DateOnly from, DateOnly to) => ChangeStored(all =>
    {
        for (var i = 0; i < all.Count; i++)
        {
            if (all[i] is { Done: false } e && e.RecipeId == recipeId && e.FreshOn == from)
            {
                all[i] = e with { FreshOn = to };
            }
        }
    });

    /// <summary>Whether any line belongs to the recipe.</summary>
    public bool HasRecipe(string recipeId)
    {
        lock (_gate)
        {
            return Load().Exists(e => e.RecipeId == recipeId);
        }
    }

    /// <summary>Removes every entry of one recipe.</summary>
    public void RemoveRecipe(string? recipeId) => Change(all => all.RemoveAll(e => e.RecipeId == recipeId));

    /// <summary>Removes an own line; what recipes need under the same name stays.</summary>
    public void RemoveOwn(string? key) =>
        Change(all =>
        {
            var before = all.ToList();
            _removed.Remove(all, key ?? "", e => e.RecipeId is null && ShoppingList.KeyOf(e.Name) == key);
            LearnDeclined(before.Except(all), offeredCounts: true);
        });

    /// <summary>Takes a <see cref="RemoveOwn"/> back. True when the line is on the list afterwards.</summary>
    public bool RestoreOwn(string? key)
    {
        var there = false;
        Change(all =>
        {
            var before = all.ToList();
            if (_removed.Restore(all, key ?? ""))
            {
                Habits?.Undecline(key ?? "", all.Except(before).Any(e => e.Batch == Restock.Batch));
            }

            there = all.Exists(e => ShoppingList.KeyOf(e.Name) == key);
        });
        return there;
    }

    /// <summary>Removes all ticked-off entries.</summary>
    public void RemoveDone() => _ = TakeDone();

    /// <summary>Removes all ticked-off entries and returns them (to put them away, docs/features/pantry.md).</summary>
    public IReadOnlyList<ShoppingEntry> TakeDone() => TakeDone(_ => true);

    private List<ShoppingEntry> TakeDone(Func<ShoppingEntry, bool> which)
    {
        List<ShoppingEntry> taken = [];
        Change(all =>
        {
            taken = [.. all.Where(e => e.Done && which(e))];
            _ = all.RemoveAll(taken.Contains);
        });
        return taken;
    }

    /// <summary>Removes these entries, as long as they are still ticked off, and returns them (<see cref="TripPutAway"/>).</summary>
    public IReadOnlyList<ShoppingEntry> Take(IReadOnlyCollection<ShoppingEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var ids = entries.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        return TakeDone(e => ids.Contains(e.Id));
    }

    /// <summary>Empties the list and ends the trip: the next shop starts without a chosen market.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            Change(all =>
            {
                LearnDeclined(all, offeredCounts: false);
                all.Clear();
            });
            _ = EndTogetherLocked();
            if (TripMarketId() is { } ended)
            {
                _trip.Save([new ShoppingTrip("", LastMarketId: ended)]);
                Bump();
            }
        }
    }

    /// <summary>Id of the current market of this trip (its first stop), or null when none is chosen.</summary>
    public string? TripMarketId()
    {
        lock (_gate)
        {
            // An ended trip keeps only the last market (LastTripMarketId) and an empty id.
            return _trip.Load(t => t is not null)?.FirstOrDefault()?.MarketId is { Length: > 0 } id ? id : null;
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
    /// "Hier einkaufen": the market replaces the current stop of this trip, the later stops stay
    /// (48b, docs/features/multi-market-trip.md point 3; "Auch hier" adds a stop instead). The current market
    /// again leaves it ("Ohne Markt": the next stop becomes current, or the trip ends);
    /// an empty id or null ends the whole trip. Whether the id is one of the household's markets
    /// is the caller's check (the page only offers favourites).
    /// </summary>
    public void ChooseTrip(string? marketId)
    {
        lock (_gate)
        {
            var stops = TripMarketIds();
            var current = FirstOf(stops);
            var id = marketId?.Trim();
            List<string> next = [];
            if (id == current)
            {
                next = [.. stops.Skip(1)];
            }
            else if (!string.IsNullOrEmpty(id))
            {
                next = [id, .. stops.Skip(1).Where(s => s != id)];
            }

            SaveTripLocked(next, current);
        }
    }

    /// <summary>Changes the entries to buy; the left-out ones only go when their recipe does.</summary>
    private void Change(Action<List<ShoppingEntry>> change) => ChangeStored(stored =>
    {
        var leftOut = stored.Where(e => e.LeftOut is true).ToList();
        _ = stored.RemoveAll(e => e.LeftOut is true);
        change(stored);
        var recipes = stored.Select(e => e.RecipeId).ToHashSet(StringComparer.Ordinal);
        stored.AddRange(leftOut.Where(e => recipes.Contains(e.RecipeId)));
    });

    /// <summary>Changes everything stored; left-out entries end up behind the ones to buy.</summary>
    private void ChangeStored(Action<List<ShoppingEntry>> change)
    {
        lock (_gate)
        {
            var before = Load();
            var all = before.ToList();
            change(all);
            all = [.. all.OrderBy(e => e.LeftOut is true)];
            // Entries are records replaced via `with`, so a change always leaves a new instance or
            // a different count. Nothing changed: no write, no version bump, no needless re-render.
            if (all.Count == before.Count && all.Zip(before).All(p => ReferenceEquals(p.First, p.Second)))
            {
                return;
            }

            _file.Save(all);
            Bump();
        }
    }

    private void Bump() => _ = Interlocked.Increment(ref _changes);

    private List<ShoppingEntry> Load() =>
        _file.Load(e => !string.IsNullOrWhiteSpace(e.Id) && !string.IsNullOrWhiteSpace(e.Name))
            ?.Select(e => e with { ForPeople = e.ForPeople ?? [] })
            .ToList()
        ?? [];
}

/// <summary>The markets the household shops at on this trip (<c>shopping-trip.json</c>).</summary>
/// <param name="MarketId">OSM id of the current market ("node/123"); empty once the trip ended.</param>
/// <param name="LastMarketId">The market of the last trip, remembered when it ended.</param>
/// <param name="Next">The stops after the current one, in order (48b); null in files written before.</param>
public sealed record ShoppingTrip(string MarketId, string? LastMarketId = null, IReadOnlyList<string>? Next = null);
