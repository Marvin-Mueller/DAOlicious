using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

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

    /// <summary>Notes purchases with the day they were made.</summary>
    public void Buy(IEnumerable<(string Key, string Name, string? Department, bool Own, DateOnly Day)> items) =>
        Change(all => items.Aggregate(all, (known, i) =>
            BuyingHabits.Buy(known, i.Key, i.Name, ShoppingDepartments.Normalize(i.Department ?? ""), i.Own, i.Day)));

    /// <summary>The line is open again: today's purchase did not happen.</summary>
    public void TakeBack(string key) => Change(all => BuyingHabits.TakeBack(all, key, Today));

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
