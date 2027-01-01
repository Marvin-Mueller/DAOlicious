using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>An item somebody bought.</summary>
/// <param name="Key">Merge key of the name (<see cref="ShoppingList.KeyOf"/>).</param>
/// <param name="Name">Name on the list.</param>
/// <param name="Department">Store department, if known.</param>
/// <param name="Own">It was on the list for its own sake, not only for a recipe.</param>
/// <param name="Day">The day.</param>
/// <param name="Added">Once noted: the day was new. False when a tick had already noted that trip.</param>
/// <param name="Packs">How many usual purchases it stands for.</param>
public sealed record BoughtItem(string Key, string Name, string? Department, bool Own, DateOnly Day, bool Added = false, int Packs = 1);

/// <summary>
/// What the household bought when, in <c>purchases.json</c> in the household folder (ADR 0027; in
/// the backup and the export): the memory behind restock lines that come by themselves
/// (docs/features/restock.md point 7). The rules are pure (<see cref="BuyingHabits"/>). Changes
/// run under the household's gate.
/// </summary>
/// <param name="household">The household's folder.</param>
/// <param name="dayBefore">The household's day that long ago; zero is today.</param>
public sealed class BuyingHabitStore(HouseholdFolder household, Func<TimeSpan, DateOnly> dayBefore)
{
    /// <summary>File name in the household folder.</summary>
    public const string FileName = "purchases.json";

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<BuyingHabit> _file = household.ListFile<BuyingHabit>(FileName);

    private DateOnly Today => dayBefore(TimeSpan.Zero);

    /// <summary>Everything noted, the item bought last at the end.</summary>
    public IReadOnlyList<BuyingHabit> All()
    {
        lock (_gate)
        {
            return Load();
        }
    }

    /// <summary>Items that are probably running low today (<see cref="BuyingHabits.Due"/>).</summary>
    public IReadOnlyList<Staple> Due(IReadOnlyList<PantryItem> pantry, IReadOnlyList<Staple> staples) =>
        BuyingHabits.Due(All(), pantry, staples, Today);

    /// <summary>The staples and what is bought regularly (<see cref="BuyingHabits.WithStaples"/>).</summary>
    public IReadOnlyList<Staple> WithStaples(IReadOnlyList<Staple> staples) => BuyingHabits.WithStaples(All(), staples, Today);

    /// <summary>These items just came onto the list by themselves (<see cref="BuyingHabits.Offered"/>).</summary>
    public void Offered(IReadOnlyCollection<string> keys, IReadOnlyList<PantryItem> pantry) =>
        Change(all => BuyingHabits.Offered(all, keys, pantry, Today));

    /// <summary>The household's day that long ago.</summary>
    public DateOnly DayBefore(TimeSpan ago) => dayBefore(ago);

    /// <summary>Notes purchases with the day they were made; returns them with <see cref="BoughtItem.Added"/> set.</summary>
    public IReadOnlyList<BoughtItem> Buy(IEnumerable<BoughtItem> items)
    {
        List<BoughtItem> noted = [];
        Change(all => items.Aggregate(all, (known, i) =>
        {
            var after = BuyingHabits.Buy(known, i.Key, i.Name, ShoppingDepartments.Normalize(i.Department ?? ""), i.Own, i.Day, i.Packs);
            noted.Add(i with { Added = !Has(known, i) && Has(after, i) });
            return after;
        }));
        return noted;
    }

    private static bool Has(IReadOnlyList<BuyingHabit> habits, BoughtItem item) =>
        habits.FirstOrDefault(h => h.Key == item.Key)?.Bought.Any(p => p.Day == item.Day) == true;

    /// <summary>The line is open again: today's purchase did not happen.</summary>
    public void TakeBack(string key) => Change(all => BuyingHabits.TakeBack(all, key, Today));

    /// <summary>This purchase did not happen; the others stay, also later ones.</summary>
    public void TakeBack(BoughtItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        Change(all => item.Added ? BuyingHabits.Forget(all, item.Key, item.Day) : BuyingHabits.TakeBack(all, item.Key, item.Day));
    }

    /// <summary>The household took the line off without buying it.</summary>
    public void Decline(string key, bool offered) => Change(all => BuyingHabits.Decline(all, key, offered, Today));

    /// <summary>Undoes <see cref="Decline"/>.</summary>
    public void Undecline(string key, bool offered) => Change(all => BuyingHabits.Undecline(all, key, offered));

    /// <summary>The household switched "Immer im Haus" off: nothing comes by itself any more.</summary>
    public void Stop(string key) => Change(all => BuyingHabits.Stop(all, key));

    private void Change(Func<IReadOnlyList<BuyingHabit>, IReadOnlyList<BuyingHabit>> change)
    {
        lock (_gate)
        {
            var before = Load();
            var after = change(before);
            if (!ReferenceEquals(after, before))
            {
                _file.Save([.. after]);
            }
        }
    }

    /// <summary>Filters again after Save: JsonListFile returns the saved items from its cache unfiltered.</summary>
    private List<BuyingHabit> Load() =>
        [.. (_file.Load(IsValid) ?? []).Where(IsValid)];

    private static bool IsValid(BuyingHabit h) =>
        h is { Key.Length: > 0, Name.Length: > 0, Department: not null, Bought: not null };
}
