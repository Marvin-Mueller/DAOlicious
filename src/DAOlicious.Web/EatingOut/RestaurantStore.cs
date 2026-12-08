using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// What one person of the household had on a visit (docs/features/restaurant-memory.md point 1).
/// <paramref name="Tolerated"/> is the same yes/no as a recipe's "Tolerated it?", null while unanswered.
/// </summary>
public sealed record RestaurantOrder(string PersonId, string Dish, bool? Tolerated = null, string? Note = null);

/// <summary>A dated visit with the orders of the household's people.</summary>
public sealed record RestaurantVisit(string Id, DateOnly On, IReadOnlyList<RestaurantOrder> Orders, string? MenuId = null);

/// <summary>
/// A place the household eats at: a name, an optional place in words, its visits.
/// No coordinates, no rating. <paramref name="Deleted"/> = removed, kept only until the next change (undo).
/// </summary>
public sealed record Restaurant(string Id, string Name, string? Place, IReadOnlyList<RestaurantVisit> Visits, bool Deleted = false)
{
    /// <summary>The newest visit's day, or null when there was none yet.</summary>
    public DateOnly? LastVisit => Visits.Count == 0 ? null : Visits.Max(v => v.On);
}

/// <summary>
/// The household's restaurants in <c>restaurants.json</c> (household folder, in the backup; wish 46b,
/// docs/features/restaurant-memory.md). Visits live inside their restaurant, so removing a restaurant
/// removes its visits. Runtime path: file reads and writes only, under the household's gate.
/// </summary>
public sealed class RestaurantStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (listed in <c>DataFiles</c>).</summary>
    public const string FileName = "restaurants.json";

    /// <summary>Most restaurants kept.</summary>
    public const int MaxRestaurants = 200;

    /// <summary>Most visits kept per restaurant; the oldest go first.</summary>
    public const int MaxVisits = 50;

    /// <summary>Longest restaurant name.</summary>
    public const int MaxNameLength = 60;

    /// <summary>Longest place text.</summary>
    public const int MaxPlaceLength = 80;

    /// <summary>Longest dish text.</summary>
    public const int MaxDishLength = 100;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<Restaurant> _file = household.ListFile<Restaurant>(FileName);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>All restaurants, the one visited last first, never visited ones by name after them.</summary>
    public IReadOnlyList<Restaurant> All()
    {
        lock (_gate)
        {
            return [.. Load()
                .Where(r => !r.Deleted)
                .OrderByDescending(r => r.LastVisit ?? DateOnly.MinValue)
                .ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)];
        }
    }

    /// <summary>One restaurant by id, or null (also for a removed one).</summary>
    public Restaurant? Find(string? id)
    {
        lock (_gate)
        {
            return id is null ? null : Load().FirstOrDefault(r => r.Id == id && !r.Deleted);
        }
    }

    /// <summary>
    /// Adds a restaurant; the name is required. Removed restaurants go for good now (their undo
    /// ends). Null for an empty name or when <see cref="MaxRestaurants"/> are kept.
    /// </summary>
    public Restaurant? Add(string? name, string? place)
    {
        var clean = Clean(name, MaxNameLength);
        if (clean is null)
        {
            return null;
        }

        lock (_gate)
        {
            var all = Load();
            _ = all.RemoveAll(r => r.Deleted);
            if (all.Count >= MaxRestaurants)
            {
                return null;
            }

            var added = new Restaurant(StoreText.NewId(), clean, Clean(place, MaxPlaceLength), []);
            all.Add(added);
            _file.Save(all);
            return added;
        }
    }

    /// <summary>Renames a restaurant or changes its place. False for an unknown id or an empty name.</summary>
    public bool Edit(string? id, string? name, string? place)
    {
        var clean = Clean(name, MaxNameLength);
        return clean is not null && Change(id, r => r with { Name = clean, Place = Clean(place, MaxPlaceLength) });
    }

    /// <summary>Removes a restaurant with its visits; restorable until the next restaurant is added.</summary>
    public bool Remove(string? id) => SetDeleted(id, deleted: true);

    /// <summary>Puts a removed restaurant back (undo). False when it is gone for good.</summary>
    public bool Restore(string? id) => SetDeleted(id, deleted: false);

    /// <summary>
    /// Keeps a visit: one order per person with a dish (empty dish = did not order). Null when the
    /// restaurant is unknown or nobody ordered anything. Only the newest <see cref="MaxVisits"/> stay.
    /// </summary>
    public RestaurantVisit? AddVisit(string? restaurantId, DateOnly on, IEnumerable<(string PersonId, string? Dish)> orders)
    {
        ArgumentNullException.ThrowIfNull(orders);
        List<RestaurantOrder> kept = [.. orders
            .Select(o => (o.PersonId, Dish: Clean(o.Dish, MaxDishLength)))
            .Where(o => !string.IsNullOrWhiteSpace(o.PersonId) && o.Dish is not null)
            .DistinctBy(o => o.PersonId)
            .Select(o => new RestaurantOrder(o.PersonId, o.Dish!))];
        if (kept.Count == 0)
        {
            return null;
        }

        var visit = new RestaurantVisit(StoreText.NewId(), on, kept);
        return Change(restaurantId, r => r with
        {
            Visits = [.. r.Visits.Append(visit).OrderByDescending(v => v.On).Take(MaxVisits)],
        })
            ? visit
            : null;
    }

    /// <summary>
    /// Answers "Tolerated it?" for one order of a visit (null takes the answer back). False when
    /// the visit or the person's order is unknown.
    /// </summary>
    public bool Answer(string? restaurantId, string? visitId, string? personId, bool? tolerated)
    {
        var found = false;
        var changed = Change(restaurantId, r => r with
        {
            Visits = [.. r.Visits.Select(v => v.Id != visitId
                ? v
                : v with
                {
                    Orders = [.. v.Orders.Select(o =>
                    {
                        if (o.PersonId != personId)
                        {
                            return o;
                        }

                        found = true;
                        return o with { Tolerated = tolerated };
                    })],
                })],
        });
        return changed && found;
    }

    private bool Change(string? id, Func<Restaurant, Restaurant> change)
    {
        lock (_gate)
        {
            var all = Load();
            var index = all.FindIndex(r => r.Id == id && !r.Deleted);
            if (index < 0)
            {
                return false;
            }

            all[index] = change(all[index]);
            _file.Save(all);
            return true;
        }
    }

    private bool SetDeleted(string? id, bool deleted)
    {
        lock (_gate)
        {
            var all = Load();
            var index = all.FindIndex(r => r.Id == id && r.Deleted != deleted);
            if (index < 0)
            {
                return false;
            }

            all[index] = all[index] with { Deleted = deleted };
            _file.Save(all);
            return true;
        }
    }

    /// <summary>Trimmed text cut to <paramref name="max"/>, or null when empty.</summary>
    internal static string? Clean(string? text, int max)
    {
        var clean = string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length switch
        {
            0 => null,
            var length when length > max => clean[..max].TrimEnd(),
            _ => clean,
        };
    }

    private List<Restaurant> Load() =>
        [.. (_file.Load(r => !string.IsNullOrWhiteSpace(r.Id) && !string.IsNullOrWhiteSpace(r.Name)) ?? [])
            .Select(r => r with { Visits = [.. (r.Visits ?? []).Where(v => v.Orders is { Count: > 0 })] })];
}
