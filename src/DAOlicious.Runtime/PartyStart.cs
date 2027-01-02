using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>Why somebody is at the table without a tap.</summary>
public enum PartyReason
{
    /// <summary>A meal of the day is planned for them.</summary>
    Planned = 0,

    /// <summary>They usually eat along on this weekday, or did on nearly all of the latest days.</summary>
    Usual = 1,
}

/// <summary>Somebody the day brought to the table.</summary>
/// <param name="Person">Who.</param>
/// <param name="Reason">Why.</param>
public sealed record PartyJoin(PersonProfile Person, PartyReason Reason);

/// <summary>Whom a dish was really cooked for.</summary>
/// <param name="Day">Day of the cooking; the night until <see cref="PartySelection.ResetHour"/> belongs to the day before.</param>
/// <param name="RecipeId">The dish.</param>
/// <param name="Party">"Today for" key of the cooking.</param>
public sealed record CookedFor(DateOnly Day, string RecipeId, string Party);

/// <summary>
/// Who a day starts with while nobody has chosen (docs/features/today-for.md): the fixed start of
/// <see cref="PartySelection.Resolve"/> plus whoever the week plan or the habit brings along. It only ever
/// adds people: a wrong guess must never drop an intolerance. Who probably stays away is
/// named in <paramref name="Away"/> and leaves the table only by a tap.
/// </summary>
/// <param name="Party">The people the day starts with.</param>
/// <param name="Joined">Those among them the fixed start would not have.</param>
/// <param name="Away">Those among them who probably do not eat along; never all of them.</param>
public sealed record PartyStart(PartySelection Party, IReadOnlyList<PartyJoin> Joined, IReadOnlyList<PersonProfile> Away)
{
    /// <summary>How many of the latest same weekdays count, and how many of them make a habit.</summary>
    private const int Weekdays = 4, UsualWeekdays = 3;

    /// <summary>How many days before today count, and how many of them make a habit.</summary>
    private const int LatestDays = 6, UsualLatestDays = 5;

    /// <summary>Works out the start of a day from stored rows alone (ADR 0001).</summary>
    /// <param name="day">The day.</param>
    /// <param name="today">The day the kitchen is on. Only what lies before it is a habit: a plan further on is a wish.</param>
    /// <param name="ownPersonId">The signed-in person, if known.</param>
    /// <param name="people">Everyone in display order.</param>
    /// <param name="groups">The saved groups.</param>
    /// <param name="plan">The week plan with its past days.</param>
    /// <param name="cooked">Whom the latest dishes were cooked for.</param>
    public static PartyStart For(
        DateOnly day,
        DateOnly today,
        string? ownPersonId,
        IReadOnlyList<PersonProfile> people,
        IReadOnlyList<CookingGroup> groups,
        IReadOnlyList<PlannedMeal> plan,
        IReadOnlyList<CookedFor> cooked)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(cooked);

        var start = PartySelection.Resolve(null, ownPersonId, people, groups);
        if (people.Count < 2)
        {
            return new PartyStart(start, [], []);
        }

        var own = start.People.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);

        // A table none of them sits at says nothing about theirs: the meals of somebody who only shares the kitchen.
        var parties = plan.Select(m => m.AudienceKey).Concat(cooked.Select(c => c.Party)).Distinct(StringComparer.Ordinal)
            .ToDictionary(key => key, key => PartySelection.Named(key, people, groups).Select(p => p.Id).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
        bool Ours(string key)
        {
            return parties[key].Overlaps(own);
        }

        HashSet<string> Together(IEnumerable<string> keys)
        {
            return [with(StringComparer.Ordinal), .. keys.SelectMany(k => parties[k])];
        }

        var meals = plan.Where(m => m.Day == day && Ours(m.AudienceKey)).ToList();
        var planned = Together(meals.Select(m => m.AudienceKey));

        // Once the evening is planned, the plan knows better than the habit.
        var habit = meals.Any(m => m.Meal == MealSlot.Dinner) ? [] : Past(today, plan, cooked, Ours, Together);
        var sameWeekday = habit.Where(t => t.Day.DayOfWeek == day.DayOfWeek && t.Day >= today.AddDays(-7 * Weekdays)).ToList();
        var latest = habit.Where(t => t.Day >= today.AddDays(-LatestDays)).ToList();

        List<PartyJoin> joined = [.. people.Where(p => !own.Contains(p.Id)).Select(Joining).OfType<PartyJoin>()];
        var party = joined.Count == 0 ? start : WithJoined(joined);
        List<PersonProfile> away = [.. party.People.Where(StaysAway)];
        return new PartyStart(party, joined, away.Count < party.People.Count ? away : []);

        PartyJoin? Joining(PersonProfile person)
        {
            if (planned.Contains(person.Id))
            {
                return new PartyJoin(person, PartyReason.Planned);
            }

            // A guest of one meal (docs/features/guests.md) has no habit.
            var usual = person.Guest is null
                && (sameWeekday.Count(t => t.People.Contains(person.Id)) >= UsualWeekdays || latest.Count(t => t.People.Contains(person.Id)) >= UsualLatestDays);
            return usual ? new PartyJoin(person, PartyReason.Usual) : null;
        }

        bool StaysAway(PersonProfile person)
        {
            return meals.Count > 0
                ? meals.Any(m => m.Meal == MealSlot.Dinner) && !planned.Contains(person.Id)
                : own.Contains(person.Id) && sameWeekday.Count(t => !t.People.Contains(person.Id)) >= UsualWeekdays;
        }

        PartySelection WithJoined(List<PartyJoin> more)
        {
            var ids = own.Union(more.Select(j => j.Person.Id)).ToHashSet(StringComparer.Ordinal);
            // "Everyone" and groups stay what they are: a dish planned with such a key follows when somebody joins them.
            var key = ids.SetEquals(PersonProfile.Everyone(people).Select(p => p.Id)) ? PartySelection.AllKey
                : groups.OrderByDescending(g => g.IsDefault).FirstOrDefault(g => ids.SetEquals(PartySelection.Named(g.Id, people, groups).Select(p => p.Id)))?.Id
                ?? string.Join(',', people.Where(p => ids.Contains(p.Id)).Select(p => p.Id));
            return PartySelection.Resolve(key, ownPersonId, people, groups);
        }
    }

    /// <summary>Who ate on each day before today somebody of ours ate.</summary>
    private static List<(DateOnly Day, HashSet<string> People)> Past(
        DateOnly today, IReadOnlyList<PlannedMeal> plan, IReadOnlyList<CookedFor> cooked, Func<string, bool> ours, Func<IEnumerable<string>, HashSet<string>> together)
    {
        // Whom a dish was cooked for in the end counts instead of whom it was planned for.
        var done = cooked.Select(c => (c.Day, c.RecipeId)).ToHashSet();
        return [.. plan.Where(m => !done.Contains((m.Day, m.RecipeId))).Select(m => (m.Day, Key: m.AudienceKey))
            .Concat(cooked.Select(c => (c.Day, Key: c.Party)))
            .Where(t => t.Day < today && ours(t.Key))
            .GroupBy(t => t.Day)
            .Select(g => (g.Key, together(g.Select(t => t.Key))))];
    }
}
