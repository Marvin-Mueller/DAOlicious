using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Planning;

/// <summary>
/// The household's week plan in <c>meal-plan.json</c> in the household's folder, like the
/// shopping list. A missing or empty file means an empty plan. All changes are serialised
/// under the household's gate (ADR 0027). Days that lie more than <see cref="KeepDays"/> in
/// the past are dropped on the next change.
/// </summary>
public sealed class MealPlanStore(HouseholdFolder household)
{
    /// <summary>File name next to the profiles.</summary>
    public const string FileName = "meal-plan.json";

    /// <summary>
    /// How long past days stay in the file: long enough that the whole previous month is still
    /// there for the monthly review in the diary (docs/features/monthly-review.md).
    /// </summary>
    public const int KeepDays = 62;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<PlannedMeal> _file = household.ListFile<PlannedMeal>(FileName);
    private readonly UndoBin<PlannedMeal> _removed = new(e => e.Id);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>All entries in insertion order.</summary>
    public IReadOnlyList<PlannedMeal> GetAll()
    {
        lock (_gate)
        {
            return Load();
        }
    }

    /// <summary>
    /// Plans a recipe for a day and meal. The same recipe on the same meal is kept once;
    /// planning it again for another party moves it to that party (the latest choice wins).
    /// Returns false when the day is full (<see cref="MealPlan.MaxPerDay"/>) or input is missing.
    /// <paramref name="fromFreezer"/> plans it as eaten from frozen portions.
    /// </summary>
    public bool Add(DateOnly day, MealSlot meal, string recipeId, string recipeTitle, string audienceKey, DateOnly today, bool fromFreezer = false)
    {
        if (string.IsNullOrWhiteSpace(recipeId) || !Enum.IsDefined(meal))
        {
            return false;
        }

        var added = false;
        Change(today, all =>
        {
            var existing = all.FindIndex(e => e.Day == day && e.Meal == meal && e.RecipeId == recipeId);
            if (existing >= 0)
            {
                all[existing] = all[existing] with { AudienceKey = audienceKey ?? "", RecipeTitle = recipeTitle.Trim(), FromFreezer = all[existing].FromFreezer || fromFreezer };
                added = true;
                return;
            }

            if (all.Count(e => e.Day == day) >= MealPlan.MaxPerDay)
            {
                return;
            }

            all.Add(new PlannedMeal(StoreText.NewId(), day, meal, recipeId, recipeTitle.Trim(), audienceKey ?? "", FromFreezer: fromFreezer));
            added = true;
        });
        return added;
    }

    /// <summary>
    /// Marks an entry as leftovers of the same dish the day before, or as cooked fresh again
    /// (which also ends a meal-prep link).
    /// Whether the mark counts is decided when the plan is read (<see cref="CookOnce"/>).
    /// </summary>
    public void SetLeftovers(string? id, bool leftovers, DateOnly today) => Change(today, all =>
    {
        var index = all.FindIndex(e => e.Id == id);
        if (index >= 0)
        {
            all[index] = leftovers ? all[index] with { Leftovers = true } : MealPrep.CookFresh(all[index]);
        }
    });

    /// <summary>Sets the party ("Today for" key) of the given entries (guests joining a meal, docs/features/guests.md).</summary>
    public void SetParties(IReadOnlyDictionary<string, string> keys, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count == 0)
        {
            return;
        }

        Change(today, all =>
        {
            for (var i = 0; i < all.Count; i++)
            {
                if (keys.TryGetValue(all[i].Id, out var key))
                {
                    all[i] = all[i] with { AudienceKey = key };
                }
            }
        });
    }

    /// <summary>
    /// Saves the meal-prep sheet of one meal: the ticked days eat from it, the others cook fresh,
    /// plus extra freezer portions (<see cref="MealPrep.Save"/>).
    /// </summary>
    public void SaveBatch(string? id, IEnumerable<DateOnly> days, int freezerPortions, DateOnly today) => Change(today, all =>
    {
        // A copy first: Save may hand back the very list it got, and Clear would empty both.
        var saved = MealPrep.Save(all, id, days, freezerPortions, today, today.AddDays(MealPlanEndpoints.DaysAhead), StoreText.NewId).ToList();
        all.Clear();
        all.AddRange(saved);
    });

    /// <summary>
    /// Marks the freezer step of one meal as done when <paramref name="allowed"/> says it is due
    /// (<see cref="Freezer.CanPutIn"/>, <see cref="Freezer.CanTakeOut"/>). Returns the meal as it
    /// was, or null when nothing changed, so the caller moves the portions exactly once.
    /// </summary>
    public PlannedMeal? MarkFreezerDone(string? id, Func<PlannedMeal, bool> allowed, DateOnly today)
    {
        PlannedMeal? done = null;
        Change(today, all =>
        {
            var meal = all.FirstOrDefault(e => e.Id == id);
            if (meal is not null && allowed(meal))
            {
                var marked = Freezer.MarkDone(all, id);
                all.Clear();
                all.AddRange(marked);
                done = meal;
            }
        });
        return done;
    }

    /// <summary>
    /// Plans what was left of a cooking for the next day (<see cref="CookedLeftovers.Plan"/>).
    /// Null when that day has no free meal: then the plan stays as it is.
    /// </summary>
    public PlannedLeftovers? PlanLeftovers(PlannedMeal cooked, DateOnly today, Func<MealSlot, bool>? isOver = null)
    {
        PlannedLeftovers? planned = null;
        Change(today, all =>
        {
            planned = CookedLeftovers.Plan(all, cooked, StoreText.NewId, isOver);
            all.AddRange(planned?.Added ?? []);
            if (planned?.CookedId is { } id)
            {
                var index = all.FindIndex(e => e.Id == id);
                all[index] = all[index] with { Cooked = true };
            }
        });
        return planned;
    }

    /// <summary>Marks a planned dish as cooked, so nothing is bought for it any more; false when it is gone or was marked before.</summary>
    public bool MarkCooked(string id, DateOnly today)
    {
        var marked = false;
        Change(today, all =>
        {
            var index = all.FindIndex(e => e.Id == id && !e.Cooked);
            if (index >= 0)
            {
                all[index] = all[index] with { Cooked = true };
                marked = true;
            }
        });
        return marked;
    }

    /// <summary>Takes <see cref="PlanLeftovers"/> and a freezer mark back (<see cref="CookedLeftovers.TakeBack"/>): the rest leaves the plan also when it was moved since.</summary>
    public void TakeBackLeftovers(IReadOnlyCollection<string> added, string? frozenId, string? cookedId, DateOnly today) => Change(today, all =>
    {
        var kept = CookedLeftovers.TakeBack(all, added, frozenId, cookedId);
        all.Clear();
        all.AddRange(kept);
    });

    /// <summary>Moves one entry to another day and meal (<see cref="MealPlan.Move"/>).</summary>
    public PlanMove Move(string? id, DateOnly day, MealSlot meal, DateOnly today)
    {
        PlanMove move = null!;
        Change(today, all =>
        {
            move = MealPlan.Move(all, id, day, meal);
            // Unchanged plans come back as the same list: clearing it first would empty the plan.
            if (!ReferenceEquals(move.Entries, all))
            {
                all.Clear();
                all.AddRange(move.Entries);
            }
        });
        return move;
    }

    /// <summary>
    /// Puts another dish in the place of a planned one: same day, meal and party, cooked fresh.
    /// False when the entry is gone or the meal has that dish already.
    /// </summary>
    /// <param name="id">The planned meal.</param>
    /// <param name="recipeId">The dish it gets.</param>
    /// <param name="recipeTitle">Its title.</param>
    /// <param name="today">Household's today.</param>
    /// <param name="swappedAway">
    /// The dish that goes was not wanted (<see cref="PlannedMeal.SwappedAway"/>); false when an exchange is
    /// taken back. The dish that comes is wanted again either way.
    /// </param>
    public bool Replace(string? id, string recipeId, string recipeTitle, DateOnly today, bool swappedAway = false)
    {
        ArgumentNullException.ThrowIfNull(recipeTitle);
        var replaced = false;
        Change(today, all =>
        {
            var index = all.FindIndex(e => e.Id == id);
            if (index < 0 || all.Exists(e => e.Day == all[index].Day && e.Meal == all[index].Meal && e.RecipeId == recipeId))
            {
                return;
            }

            var before = all[index];
            var shown = before.SwappedAway ?? [];

            // A dish that comes although it was exchanged before means that every dish had its turn: a new round begins.
            List<string> away = swappedAway
                ? [.. shown.Contains(recipeId) ? [] : shown.Where(r => r != before.RecipeId), before.RecipeId]
                : [.. shown.Where(r => r != recipeId)];
            all[index] = MealPrep.CookFresh(before) with
            {
                RecipeId = recipeId,
                RecipeTitle = recipeTitle.Trim(),
                SwappedAway = away.Count > 0 ? away : null,
            };
            replaced = true;
        });
        return replaced;
    }

    /// <summary>Removes one entry.</summary>
    public void Remove(string? id, DateOnly today) => Change(today, all => _removed.Remove(all, id ?? "", e => e.Id == id));

    /// <summary>
    /// Takes a <see cref="Remove"/> back: the dish with its party, leftovers mark and portions. True
    /// when it is in the plan afterwards. A day filled up meanwhile takes it too, since it was there first.
    /// </summary>
    public bool Restore(string? id, DateOnly today)
    {
        var there = false;
        Change(today, all => there = _removed.Restore(all, id ?? "") || all.Exists(e => e.Id == id));
        return there;
    }

    /// <summary>
    /// The planned dishes as rows of the history (docs/features/history.md), noted only by a write
    /// that asks for the plan. A dish whose party changed since is still the same dish: guests who
    /// answered must not keep an undo from taking it back. A cooked one stays.
    /// </summary>
    internal History.IHistoryRows HistoryRows => new History.HistoryRows<PlannedMeal>(
        "plan", _gate, Load, e => e.Id, rows => _file.Save([.. rows]),
        same: (a, b) => a.RecipeId == b.RecipeId && a.Day == b.Day && a.Meal == b.Meal && a.Cooked == b.Cooked && a.CookedIn == b.CookedIn);

    private void Change(DateOnly today, Action<List<PlannedMeal>> change)
    {
        lock (_gate)
        {
            var all = Load().ToList();
            change(all);
            _ = all.RemoveAll(e => e.Day < today.AddDays(-KeepDays));
            _file.Save(all);
        }
    }

    private List<PlannedMeal> Load() =>
        _file.Load(e => !string.IsNullOrWhiteSpace(e.Id) && !string.IsNullOrWhiteSpace(e.RecipeId))
            ?.Select(e => e with { RecipeTitle = e.RecipeTitle ?? "", AudienceKey = e.AudienceKey ?? "" })
            .ToList()
        ?? [];
}
