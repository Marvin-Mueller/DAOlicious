using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>What one person's answer after cooking stored; null = nothing.</summary>
/// <param name="PersonId">The person.</param>
/// <param name="Tolerated">The answer to "Tolerated it?".</param>
/// <param name="Stars">The stars.</param>
/// <param name="Replaced">The "all good" of an earlier cooking this took the place of.</param>
public sealed record CookedAnswer(string PersonId, bool? Tolerated, int? Stars, TriedEntry? Replaced = null);

/// <summary>Portions left for a later meal that was planned to eat from this cooking all along.</summary>
/// <param name="Portions">Portions it eats.</param>
/// <param name="Day">Its day.</param>
/// <param name="Meal">Its meal.</param>
/// <param name="Histamine">Somebody who eats it is histamine-sensitive.</param>
public sealed record WaitingPortions(int Portions, DateOnly Day, MealSlot Meal, bool Histamine);

/// <summary>Where the portions left of a cooking went.</summary>
/// <param name="Portions">Portions the app found a place for; those in <paramref name="Waiting"/> come on top.</param>
/// <param name="Eaten">The day they are planned for; null = into the freezer.</param>
/// <param name="Meal">The meal of that day.</param>
/// <param name="Added">Ids of the entries this put into the week plan.</param>
/// <param name="FrozenId">Planned meal whose freezer portions these are.</param>
/// <param name="Histamine">Somebody who eats it is histamine-sensitive.</param>
/// <param name="CookedId">The planned dish this marked as cooked.</param>
/// <param name="FullDay">The day that had no free meal for them, when that is why they are frozen.</param>
/// <param name="AdviceOnly">Only advised to freeze: the household keeps no list of its freezer.</param>
/// <param name="Waiting">Portions that had their place in the week plan before; null = none.</param>
/// <param name="Put">What the freezer held before they went in; null when they did not.</param>
public sealed record CookedLeft(
    int Portions, DateOnly? Eaten, MealSlot? Meal, IReadOnlyList<string> Added, string? FrozenId = null, bool Histamine = false,
    string? CookedId = null, DateOnly? FullDay = null, bool AdviceOnly = false, IReadOnlyList<WaitingPortions>? Waiting = null,
    FreezerPut? Put = null)
{
    /// <summary>Whether they go into the freezer.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Frozen => Eaten is null && Portions > 0;

    /// <summary>All portions left, as somebody said it.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int Total => Portions + (Waiting?.Sum(w => w.Portions) ?? 0);
}

/// <summary>
/// A dish that was just cooked (<c>cooked.json</c>, docs/features/after-cooking.md): what left the
/// pantry and which answers were stored, so a second tap takes nothing twice and "Undo" puts
/// back exactly this.
/// </summary>
/// <param name="Id">Id for the undo.</param>
/// <param name="RecipeId">The recipe.</param>
/// <param name="Title">Its title as cooked.</param>
/// <param name="At">When it was finished.</param>
/// <param name="Stored">When that arrived here: later than <paramref name="At"/> for a tap that waited offline.</param>
/// <param name="Takes">What cooking changed in the pantry.</param>
/// <param name="Restocked">Staples that got a line on the shopping list by it.</param>
/// <param name="Answers">What was stored per person.</param>
/// <param name="Swaps">The answers stored for substitutes.</param>
/// <param name="Left">What was left of it, once somebody said so.</param>
/// <param name="Emptied">When a later tap said that something it had left is empty; null when none did.</param>
/// <param name="Party">"Today for" key of the people it was cooked for; null in entries from before it was kept.</param>
/// <param name="Undone">When it was undone; it then only waits for being put back. Null while it counts.</param>
/// <param name="Redone">When it was put back: from then on it counts as the later one of two dishes.</param>
public sealed record CookedDish(
    string Id,
    string RecipeId,
    string Title,
    DateTimeOffset At,
    DateTimeOffset Stored,
    IReadOnlyList<PantryTake> Takes,
    IReadOnlyList<Staple> Restocked,
    IReadOnlyList<CookedAnswer> Answers,
    IReadOnlyList<SubstituteAnswer> Swaps,
    CookedLeft? Left = null,
    DateTimeOffset? Emptied = null,
    string? Party = null,
    DateTimeOffset? Undone = null,
    DateTimeOffset? Redone = null)
{
    /// <summary>When it took from the pantry, which is what puts two dishes in order.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public DateTimeOffset Took => Redone ?? Stored;

    /// <summary>What left the pantry in an amount to name, or completely.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<PantryTake> TakenOut => [.. Takes.Where(t => t.Gone || t.Taken.Count > 0)];

    /// <summary>Packs that count as open since: used in an amount nobody knows.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<PantryTake> Opened => [.. Takes.Where(t => !t.Gone && t.Taken.Count == 0 && t.Before.Opened is null)];

    /// <summary>Whether the pantry changed.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool ChangedPantry => TakenOut.Count + Opened.Count > 0;

    /// <summary>Nothing to say and nothing to undo.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsQuiet => !ChangedPantry && Answers.Count == 0 && Swaps.Count == 0 && Left is null;
}

/// <summary>
/// The dishes cooked lately (docs/features/after-cooking.md). They stay for as long as the history offers
/// their undo, which is also long enough for a late second tap from an offline phone.
/// </summary>
public sealed class CookedStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder.</summary>
    public const string FileName = "cooked.json";

    /// <summary>The same recipe finished again within this time is the same cooking (a second phone, a second tap).</summary>
    public static readonly TimeSpan Lifetime = CookTogetherStore.Lifetime;

    private static readonly TimeSpan Kept = TimeSpan.FromDays(History.HistoryStore.KeepDays);

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<CookedDish> _file = household.ListFile<CookedDish>(FileName);

    /// <summary>The dishes that arrived lately and can still be undone, newest first.</summary>
    public IReadOnlyList<CookedDish> Recent(DateTimeOffset now)
    {
        lock (_gate)
        {
            return [.. Load(now).Where(d => now - d.Stored < Lifetime).OrderByDescending(d => d.At)];
        }
    }

    /// <summary>Every cooking that still counts.</summary>
    public IReadOnlyList<CookedDish> All(DateTimeOffset now)
    {
        lock (_gate)
        {
            return Load(now);
        }
    }

    /// <summary>The cooking with this id, or null once it is undone or too old.</summary>
    public CookedDish? Find(string? id, DateTimeOffset now)
    {
        lock (_gate)
        {
            return Load(now).Find(d => d.Id == id);
        }
    }

    /// <summary>The cooking with this id while it is undone and waits for being put back, or null.</summary>
    public CookedDish? Undone(string? id, DateTimeOffset now)
    {
        lock (_gate)
        {
            return Stored(now).Find(d => d.Id == id && d.Undone is not null);
        }
    }

    /// <summary>
    /// Whether an undone cooking may count again: not when the same recipe was finished anew meanwhile,
    /// because one cooking would then take its food out twice.
    /// </summary>
    public bool CanRedo(string? id, DateTimeOffset now)
    {
        lock (_gate)
        {
            return Stored(now).Find(d => d.Id == id) is not { Undone: not null } dish || !Load(now).Exists(d => IsSame(d, dish.RecipeId, dish.At));
        }
    }

    /// <summary>The cooking of this recipe that still counts, or null.</summary>
    public CookedDish? Of(string recipeId, DateTimeOffset now) => Recent(now).FirstOrDefault(d => d.RecipeId == recipeId && now - d.At < Lifetime);

    /// <summary>
    /// What other dishes changed in the pantry after this one did: by when they arrived here, not by when
    /// they were cooked, because a tap that waited offline takes out late. In that order. A dish that took
    /// earlier belongs to them where it found a pack opened on this dish's day: this dish was put back since
    /// and took the day over, so its undo hands the day on to that one too.
    /// </summary>
    public IReadOnlyList<LaterTake> Since(CookedDish dish, Func<CookedDish, DateOnly> dayOf)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(dayOf);
        lock (_gate)
        {
            var day = dayOf(dish);
            return [.. Load(dish.Stored).Where(d => d.Id != dish.Id).OrderBy(d => d.Took).SelectMany(d => (d.Emptied ?? d.Took) > dish.Took
                ? d.Takes.Select(t => new LaterTake(t, dayOf(d)))
                : d.Takes.Where(t => !t.Gone && t.Before.Opened == day).Select(t => new LaterTake(t, dayOf(d))))];
        }
    }

    /// <summary>The days of the other cookings that count and used this pantry row without using it up.</summary>
    public IReadOnlySet<DateOnly> DaysOfOthers(CookedDish dish, string key, Func<CookedDish, DateOnly> dayOf)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(dayOf);
        lock (_gate)
        {
            return Load(dish.Stored).Where(d => d.Id != dish.Id && d.Takes.Any(t => !t.Gone && t.Before.Key == key)).Select(dayOf).ToHashSet();
        }
    }

    /// <summary>
    /// Finishes a cooking under the household's lock, so two phones at once take the pantry's
    /// amounts out only once. <paramref name="run"/> gets the cooking that is already stored.
    /// </summary>
    public CookedDish Finish(string recipeId, DateTimeOffset at, DateTimeOffset now, Func<CookedDish?, CookedDish> run)
    {
        ArgumentNullException.ThrowIfNull(run);
        lock (_gate)
        {
            var all = Stored(now);
            var before = all.Find(d => d.Undone is null && IsSame(d, recipeId, at));
            var dish = run(before);
            _file.Save([.. all.Where(d => d.Id != before?.Id), dish]);
            return dish;
        }
    }

    /// <summary>Changes a cooking that still counts, under the household's lock; null when there is none.</summary>
    public CookedDish? Update(string? id, DateTimeOffset now, Func<CookedDish, CookedDish> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        lock (_gate)
        {
            if (Find(id, now) is not { } dish)
            {
                return null;
            }

            var changed = change(dish);
            _file.Save([.. Stored(now).Select(d => d.Id == id ? changed : d)]);
            return changed;
        }
    }

    /// <summary>
    /// Gives a cooking to <paramref name="revert"/>, once. It stays in the file without its answers and without what was left, so that
    /// <see cref="Redo"/> can let it count again.
    /// </summary>
    public CookedDish? Undo(string id, DateTimeOffset now, Func<CookedDish, DateOnly> dayOf, Action<CookedDish> revert)
    {
        ArgumentNullException.ThrowIfNull(dayOf);
        ArgumentNullException.ThrowIfNull(revert);
        lock (_gate)
        {
            var all = Load(now);
            if (all.Find(d => d.Id == id) is not { } dish)
            {
                return null;
            }

            revert(dish);
            var later = OpenedInstead([.. all.Where(d => d.Id != dish.Id).OrderBy(d => d.Took)], dish, dayOf);
            _file.Save([.. Stored(now).Select(d => d.Id == id
                ? d with { Answers = [], Swaps = [], Left = null, Undone = now }
                : later.Find(l => l.Id == d.Id) ?? d)]);
            return dish;
        }
    }

    /// <summary>
    /// Lets an undone cooking count again: the same cooking, but what it took it took now.
    /// Without this a second tap would take the food out again, and the undo of an earlier dish would not
    /// know who had used up the rest.
    /// </summary>
    /// <param name="id">The cooking.</param>
    /// <param name="now">Now.</param>
    /// <param name="before">The pantry before it took again.</param>
    /// <param name="after">The pantry since. A row that did not change is not its own any more, so a later undo leaves it alone.</param>
    public void Redo(string? id, DateTimeOffset now, IReadOnlyList<PantryItem> before, IReadOnlyList<PantryItem> after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        lock (_gate)
        {
            _file.Save([.. Stored(now).Select(d => d.Id == id
                ? d with { Undone = null, Redone = now, Emptied = null, Takes = Pantry.TakesAgain(before, after, d.Takes) }
                : d)]);
        }
    }

    /// <summary>Forgets what a deleted person answered; what left the pantry stays.</summary>
    public void RemovePerson(string? id, DateTimeOffset now)
    {
        lock (_gate)
        {
            var all = Stored(now);
            if (all.Exists(d => d.Answers.Any(a => a.PersonId == id)))
            {
                _file.Save([.. all.Select(d => d with { Answers = [.. d.Answers.Where(a => a.PersonId != id)] })]);
            }
        }
    }

    private static bool IsSame(CookedDish dish, string recipeId, DateTimeOffset at) => dish.RecipeId == recipeId && (at - dish.At).Duration() < Lifetime;

    /// <summary>
    /// A pack the undone dish had opened was opened by the earliest of the dishes that found it on that day, so
    /// undoing that one too closes it, and the others found it opened on that one's day. By the day cooked, not by
    /// who took first: a dish that was put back took late. A dish that had found the pack open already hands on
    /// the day it found, to that earliest dish only when it is the earlier of the two days. A day somebody set
    /// is not the dish's.
    /// </summary>
    private static List<CookedDish> OpenedInstead(IReadOnlyList<CookedDish> others, CookedDish undone, Func<CookedDish, DateOnly> dayOf)
    {
        var cookedOn = dayOf(undone);
        var found = undone.Takes.Where(t => !t.Gone).ToDictionary(t => t.Before.Key, t => t.Before.Opened, StringComparer.Ordinal);
        var heirs = others
            .SelectMany(d => d.Takes.Where(t => t.Before.Opened == cookedOn && found.ContainsKey(t.Before.Key)).Select(t => (t.Before.Key, Dish: d)))
            .GroupBy(h => h.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(h => h.Dish).MinBy(dayOf)!, StringComparer.Ordinal);
        return [.. others.Select(d => d with { Takes = [.. d.Takes.Select(t => HandedOver(d, t))] })];

        PantryTake HandedOver(CookedDish dish, PantryTake take)
        {
            var key = take.Before.Key;
            if (take.Before.Opened != cookedOn || !found.TryGetValue(key, out var before))
            {
                return take;
            }

            var heir = heirs[key];
            var next = dayOf(heir);
            var opened = before switch
            {
                { } day when day <= next => day,
                _ when heir.Id == dish.Id => before,
                _ => next,
            };
            return take with { Before = take.Before with { Opened = opened } };
        }
    }

    /// <summary>The cookings that count.</summary>
    private List<CookedDish> Load(DateTimeOffset now) => [.. Stored(now).Where(d => d.Undone is null)];

    private List<CookedDish> Stored(DateTimeOffset now) =>
        [.. (_file.Load(d => d is { Id: not null, RecipeId: not null, Title: not null, Takes: not null, Restocked: not null, Answers: not null, Swaps: not null, Left: null or { Added: not null } }) ?? [])
            .Where(d => now - d.Stored < Kept)];
}
