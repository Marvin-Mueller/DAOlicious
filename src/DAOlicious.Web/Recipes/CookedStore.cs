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
public sealed record CookedLeft(
    int Portions, DateOnly? Eaten, MealSlot? Meal, IReadOnlyList<string> Added, string? FrozenId = null, bool Histamine = false,
    string? CookedId = null, DateOnly? FullDay = null, bool AdviceOnly = false, IReadOnlyList<WaitingPortions>? Waiting = null)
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
    string? Party = null)
{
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
/// The dishes cooked in the last hours (docs/features/after-cooking.md). Older ones stay in the file for as
/// long as a tap may wait on an offline phone, so a late second one still finds its cooking.
/// </summary>
public sealed class CookedStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder.</summary>
    public const string FileName = "cooked.json";

    /// <summary>The same recipe finished again within this time is the same cooking (a second phone, a second tap).</summary>
    public static readonly TimeSpan Lifetime = CookTogetherStore.Lifetime;

    private static readonly TimeSpan Kept = Pwa.InstantReplayMiddleware.MaxAge + Lifetime;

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

    /// <summary>The cooking of this recipe that still counts, or null.</summary>
    public CookedDish? Of(string recipeId, DateTimeOffset now) => Recent(now).FirstOrDefault(d => d.RecipeId == recipeId && now - d.At < Lifetime);

    /// <summary>
    /// What other dishes changed in the pantry after this one did: by when they arrived here, not by when
    /// they were cooked, because a tap that waited offline takes out late.
    /// </summary>
    public IReadOnlyList<PantryTake> Since(CookedDish dish)
    {
        ArgumentNullException.ThrowIfNull(dish);
        lock (_gate)
        {
            return [.. Load(dish.Stored).Where(d => d.Id != dish.Id && (d.Emptied ?? d.Stored) > dish.Stored).SelectMany(d => d.Takes)];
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
            var all = Load(now);
            var before = all.Find(d => d.RecipeId == recipeId && (at - d.At).Duration() < Lifetime);
            var dish = run(before);
            _file.Save([.. all.Where(d => d != before), dish]);
            return dish;
        }
    }

    /// <summary>Changes a cooking that still counts, under the household's lock.</summary>
    public void Update(string id, DateTimeOffset now, Func<CookedDish, CookedDish> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        lock (_gate)
        {
            var all = Load(now);
            if (all.Find(d => d.Id == id) is { } dish)
            {
                _file.Save([.. all.Where(d => d != dish), change(dish)]);
            }
        }
    }

    /// <summary>Forgets a cooking and gives it to <paramref name="revert"/>, once.</summary>
    public CookedDish? Undo(string id, DateTimeOffset now, Action<CookedDish> revert)
    {
        ArgumentNullException.ThrowIfNull(revert);
        lock (_gate)
        {
            var all = Load(now);
            if (all.Find(d => d.Id == id) is not { } dish)
            {
                return null;
            }

            revert(dish);
            _file.Save([.. all.Where(d => d != dish).Select(d => d.Stored > dish.Stored ? OpenedInstead(d, dish) : d)]);
            return dish;
        }
    }

    /// <summary>A pack the undone dish had opened was opened by the next one that used it, so undoing that one too closes it.</summary>
    private static CookedDish OpenedInstead(CookedDish later, CookedDish undone)
    {
        var opened = undone.Takes.Where(t => !t.Gone && t.Before.Opened is null).Select(t => t.Before.Key).ToHashSet(StringComparer.Ordinal);
        return later with { Takes = [.. later.Takes.Select(t => opened.Contains(t.Before.Key) ? t with { Before = t.Before with { Opened = null } } : t)] };
    }

    private List<CookedDish> Load(DateTimeOffset now) =>
        [.. (_file.Load(d => d is { Id: not null, RecipeId: not null, Title: not null, Takes: not null, Restocked: not null, Answers: not null, Swaps: not null, Left: null or { Added: not null } }) ?? [])
            .Where(d => now - d.Stored < Kept)];
}
