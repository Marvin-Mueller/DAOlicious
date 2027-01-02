using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Planning;

/// <summary>
/// A named meal slot (docs/features/occasions.md point 1): "Weihnachten" at 18:30 on a day's dinner. The dishes
/// stay ordinary <see cref="PlannedMeal"/>s of that day and slot; guests of docs/features/guests.md attach to
/// the same slot, so a birthday with invited guests is one thing.
/// </summary>
/// <param name="Id">Stable id.</param>
/// <param name="Day">Day of the meal.</param>
/// <param name="Meal">The slot.</param>
/// <param name="Name">What the household calls it (free text).</param>
/// <param name="ServeAt">When the first course is on the table.</param>
/// <param name="MainGap">Minutes from the first course to the main dish.</param>
/// <param name="DessertGap">Minutes from the main dish to the dessert.</param>
/// <param name="Expected">
/// Guests the household expects (docs/plans/evening.md); 0 = not said. Until they answer the
/// invitation they count for the amounts like guests without a profile.
/// </param>
/// <param name="Chosen">
/// Ids of the planned dishes the app chose for this meal itself. Only these may be exchanged when a
/// guest's answer turns one Red; a dish the household planned is never touched. Null when there are none.
/// </param>
public sealed record Occasion(
    string Id,
    DateOnly Day,
    MealSlot Meal,
    string Name,
    TimeOnly ServeAt,
    int MainGap = Occasion.DefaultMainGap,
    int DessertGap = Occasion.DefaultDessertGap,
    int Expected = 0,
    IReadOnlyList<string>? Chosen = null)
{
    /// <summary>Minutes from the starter to the main dish when nothing else is set.</summary>
    public const int DefaultMainGap = 30;

    /// <summary>Minutes from the main dish to the dessert when nothing else is set.</summary>
    public const int DefaultDessertGap = 45;

    /// <summary>Longest name kept.</summary>
    public const int MaxName = 60;
}

/// <summary>
/// The household's occasions in <c>plan-occasions.json</c> (docs/features/occasions.md point 1), next to the week
/// plan: name, serving time and gaps belong to the slot, not to each dish. One occasion per day
/// and slot; past ones are dropped on the next write. Changes run under the household's gate.
/// </summary>
public sealed class OccasionStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (in <c>DataFiles</c>, so backup and export carry it).</summary>
    public const string FileName = "plan-occasions.json";

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<Occasion> _file = household.ListFile<Occasion>(FileName);

    /// <summary>All occasions, by day and slot.</summary>
    public IReadOnlyList<Occasion> GetAll()
    {
        lock (_gate)
        {
            return [.. Load().OrderBy(o => o.Day).ThenBy(o => o.Meal)];
        }
    }

    /// <summary>The occasion of one day and slot, if any.</summary>
    public Occasion? Find(DateOnly day, MealSlot meal) => GetAll().FirstOrDefault(o => o.Day == day && o.Meal == meal);

    /// <summary>
    /// Names the slot (or renames it, keeping its id and gaps). The name is trimmed and cut to
    /// <see cref="Occasion.MaxName"/>; an empty name or a past day changes nothing (null).
    /// The gaps only count for a slot that has no name yet.
    /// </summary>
    public Occasion? Set(DateOnly day, MealSlot meal, string? name, TimeOnly serveAt, DateOnly today,
        int mainGap = Occasion.DefaultMainGap, int dessertGap = Occasion.DefaultDessertGap)
    {
        var clean = (name ?? "").Trim();
        if (clean.Length == 0 || day < today || !Enum.IsDefined(meal))
        {
            return null;
        }

        clean = clean.Length > Occasion.MaxName ? clean[..Occasion.MaxName].TrimEnd() : clean;
        lock (_gate)
        {
            var all = Load();
            _ = all.RemoveAll(o => o.Day < today);
            var index = all.FindIndex(o => o.Day == day && o.Meal == meal);
            var saved = index >= 0
                ? all[index] with { Name = clean, ServeAt = serveAt }
                : new Occasion(StoreText.NewId(), day, meal, clean, serveAt, mainGap, dessertGap);
            if (index >= 0)
            {
                all[index] = saved;
            }
            else
            {
                all.Add(saved);
            }

            _file.Save(all);
            return saved;
        }
    }

    /// <summary>Notes how many guests are expected at an occasion (0 to <see cref="Portions.MaxGuests"/>).</summary>
    public void Expect(string id, int guests)
    {
        lock (_gate)
        {
            var all = Load();
            var index = all.FindIndex(o => o.Id == id);
            if (index >= 0)
            {
                all[index] = all[index] with { Expected = Math.Clamp(guests, 0, Portions.MaxGuests) };
                _file.Save(all);
            }
        }
    }

    /// <summary>Notes dishes the app chose itself for an occasion (<see cref="Occasion.Chosen"/>), next to those noted before.</summary>
    public void Choose(string id, IEnumerable<string> plannedIds)
    {
        lock (_gate)
        {
            var all = Load();
            var index = all.FindIndex(o => o.Id == id);
            List<string> chosen = index >= 0 ? [.. (all[index].Chosen ?? []).Union(plannedIds, StringComparer.Ordinal)] : [];
            if (chosen.Count > (index >= 0 ? all[index].Chosen?.Count ?? 0 : 0))
            {
                all[index] = all[index] with { Chosen = chosen };
                _file.Save(all);
            }
        }
    }

    /// <summary>The occasions as rows of the history (docs/features/history.md), noted only by a write that asks for the plan.</summary>
    internal History.IHistoryRows HistoryRows => new History.HistoryRows<Occasion>("occasions", _gate, Load, o => o.Id, rows => _file.Save([.. rows]));

    /// <summary>Removes one occasion; its dishes stay planned.</summary>
    public void Remove(string? id, DateOnly today)
    {
        lock (_gate)
        {
            var all = Load();
            _ = all.RemoveAll(o => o.Id == id || o.Day < today);
            _file.Save(all);
        }
    }

    private List<Occasion> Load() =>
        _file.Load(o => !string.IsNullOrWhiteSpace(o.Id) && !string.IsNullOrWhiteSpace(o.Name) && Enum.IsDefined(o.Meal))
            ?.Select(o => o with
            {
                MainGap = o.MainGap is > 0 and <= 600 ? o.MainGap : Occasion.DefaultMainGap,
                DessertGap = o.DessertGap is > 0 and <= 600 ? o.DessertGap : Occasion.DefaultDessertGap,
                Expected = Math.Clamp(o.Expected, 0, Portions.MaxGuests),
            })
            .ToList()
        ?? [];
}
