using DAOlicious.Data;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core;

/// <summary>
/// Sends the outbox and refreshes the stored answers. Every sync answers with the fresh state, so
/// a sent change needs no second call. One run at a time; a lane the server fails on keeps its
/// changes and does not hold back the others.
/// </summary>
internal sealed class DeviceSync(DeviceStore store, DevicePhotos photos, AppApiClient api, TimeProvider time) : IDisposable
{
    /// <summary>Starts the id of a meal the server does not know yet.</summary>
    public const string LocalMealPrefix = "local-";

    /// <summary>Most changes per request, below every limit of the server.</summary>
    private const int BatchSize = 100;

    /// <summary>
    /// How long loaded recipes count as fresh: the server reads and hashes every recipe for this
    /// answer, too much for each time the app comes back.
    /// </summary>
    internal static readonly TimeSpan RecipesFresh = TimeSpan.FromHours(1);

    private static readonly OutboxLane[] Lanes = Enum.GetValues<OutboxLane>();

    private readonly SemaphoreSlim _one = new(1, 1);

    /// <summary>The token whose account the file was checked against.</summary>
    private string? _checkedToken;

    /// <summary>When and for which token this app last loaded the recipes.</summary>
    private (string? Token, long At) _recipes;

    /// <inheritdoc/>
    public void Dispose() => _one.Dispose();

    /// <summary>Sends what waits and, unless <paramref name="refresh"/> is <see cref="DeviceRefresh.None"/>, loads the rest; the first failure or null.</summary>
    /// <param name="refresh">What to load after sending.</param>
    /// <param name="stored">Called after each part that was loaded, so a page need not wait for the recipes.</param>
    /// <param name="cancel">Ends the run.</param>
    public async Task<AppApiFailure?> RunAsync(DeviceRefresh refresh, Action? stored, CancellationToken cancel)
    {
        await _one.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            // First of all whose token this is: changes of one account are never sent for another.
            // The whole run keeps that token, a sign-in meanwhile counts from the next run on. A
            // change does not say whose it is, so the run sends only what waited before it read
            // the token (in this order): anything later may already be the next account's.
            var last = store.LastSeq();
            var account = api.WithFixedToken();
            if (refresh != DeviceRefresh.None || _checkedToken is null || _checkedToken != account.Token)
            {
                await CheckAccountAsync(account, cancel).ConfigureAwait(false);
            }

            AppApiFailure? first = null;
            foreach (var lane in Lanes)
            {
                first = await TryAsync(() => LaneAsync(account, lane, last, refresh != DeviceRefresh.None, cancel)).ConfigureAwait(false) ?? first;
                if (refresh != DeviceRefresh.None)
                {
                    stored?.Invoke();
                }
            }

            return RecipesDue(refresh, account.Token)
                ? await TryAsync(() => RecipesAsync(account, cancel)).ConfigureAwait(false) ?? first
                : first;
        }
        catch (AppApiException e)
        {
            return e.Failure;
        }
        finally
        {
            _ = _one.Release();
        }
    }

    /// <summary>Deletes the file's content once a running sync is through, so its answer is not written afterwards.</summary>
    /// <param name="unlessWaiting">Leaves the file as it is while the outbox holds changes.</param>
    /// <param name="cancel">Ends the wait.</param>
    public async Task ForgetAsync(bool unlessWaiting, CancellationToken cancel)
    {
        await _one.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            _checkedToken = null;
            _recipes = default;
            if (store.Clear(unlessWaiting))
            {
                photos.Clear();
            }
        }
        finally
        {
            _ = _one.Release();
        }
    }

    /// <summary>A server error stays with its own part; anything else (offline, signed out) ends the run.</summary>
    private static async Task<AppApiFailure?> TryAsync(Func<Task> part)
    {
        try
        {
            await part().ConfigureAwait(false);
            return null;
        }
        catch (AppApiException e) when (e.Failure is AppApiFailure.ServerError or AppApiFailure.NotFound or AppApiFailure.Rejected)
        {
            return e.Failure;
        }
    }

    private async Task CheckAccountAsync(AppApiClient account, CancellationToken cancel)
    {
        var household = await account.HouseholdAsync(cancel).ConfigureAwait(false);
        if (store.UseAccount(household.Me.Id))
        {
            photos.Clear();
        }

        store.Write(DeviceStore.Household, household);
        photos.KeepOnlyPeople(household.People.Select(p => RecipePhotoPaths.OfPerson(p.Photo)));
        _checkedToken = account.Token;
    }

    private bool RecipesDue(DeviceRefresh refresh, string? token) =>
        refresh == DeviceRefresh.Everything
        || (refresh == DeviceRefresh.WhenOld && (_recipes.Token != token || time.GetElapsedTime(_recipes.At) >= RecipesFresh));

    private async Task RecipesAsync(AppApiClient account, CancellationToken cancel)
    {
        var answer = await account.StoredRecipesAsync(store.KnownRecipes(), cancel).ConfigureAwait(false);
        if (answer.Recipes is { } recipes)
        {
            store.WriteRecipes(answer.Version, recipes);
            photos.KeepOnly([
                .. recipes.Select(DeviceData.PhotoOf),
                .. (store.Read<AppHouseholdResponse>(DeviceStore.Household)?.People ?? []).Select(p => RecipePhotoPaths.OfPerson(p.Photo)),
            ]);
        }
        else
        {
            store.KeepRecipes(answer.Version);
        }

        _recipes = (account.Token, time.GetTimestamp());
    }

    private async Task LaneAsync(AppApiClient account, OutboxLane lane, long last, bool refresh, CancellationToken cancel)
    {
        var size = BatchSize;
        var sent = false;
        while (store.Take(lane, waiting => Batch([.. waiting.Where(e => e.Seq <= last)], size)) is { Count: > 0 } batch)
        {
            try
            {
                await SendAsync(account, lane, batch, cancel).ConfigureAwait(false);
                sent = true;
            }
            catch (AppApiException e) when (e.Failure == AppApiFailure.Rejected)
            {
                // One change the server cannot read makes it refuse the whole request: halve the
                // batch until that change is alone, drop it, and the others get through.
                if (batch.Count == 1)
                {
                    store.Refuse(batch[0]);
                    size = BatchSize;
                }
                else
                {
                    size = batch.Count / 2;
                }
            }
        }

        if (refresh && !sent)
        {
            await LoadAsync(account, lane, cancel).ConfigureAwait(false);
        }
    }

    private async Task LoadAsync(AppApiClient account, OutboxLane lane, CancellationToken cancel)
    {
        switch (lane)
        {
            case OutboxLane.Shopping:
                store.Write(DeviceStore.Shopping, await account.ShoppingListAsync(cancel).ConfigureAwait(false));
                break;
            case OutboxLane.Plan:
                store.Write(DeviceStore.Plan, await account.WeekPlanAsync(cancel).ConfigureAwait(false));
                break;
            case OutboxLane.Diary:
                store.Write(DeviceStore.Diary, await account.DiaryAsync(cancel).ConfigureAwait(false));
                break;
            case OutboxLane.Recipes:
                // Part of the recipes, which come last and only when due (RecipesAsync).
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(lane), lane, null);
        }
    }

    /// <summary>
    /// The next changes that may go in one request, in order. A request does not keep the order
    /// between everything in it, so a batch ends before a change that needs the one before it done:
    /// an own line whose name was just ticked off (the server adds lines first, the tick would
    /// close the new one too), and a meal the server has yet to give an id. A dish also does not leave
    /// its meal in the request that plans it there: sent again after a lost answer, the plan would
    /// find the meal empty and bring the dish back. A move goes alone: sent again after what follows it,
    /// it would take the dish back from there or onto another one.
    /// </summary>
    internal static IReadOnlyList<OutboxEntry> Batch(IReadOnlyList<OutboxEntry> waiting, int size)
    {
        HashSet<string> ticked = [with(StringComparer.Ordinal)];
        List<OutboxEntry> batch = [];
        foreach (var entry in waiting.Take(size))
        {
            var fits = entry.Change switch
            {
                LineAdded own => !ticked.Contains(ShoppingList.KeyOf(own.Name)),
                MealRemoved removed => HasServerId(removed.MealId, batch) && !batch.Exists(e => e.Change is MealPlanned),
                MealMoved => batch.Count == 0,
                LeftoversSet set => HasServerId(set.MealId, batch),
                _ => true,
            };
            if (!fits || batch is [{ Change: MealMoved }])
            {
                break;
            }

            if (entry.Change is LineTicked tick)
            {
                _ = ticked.Add(tick.Key);
            }

            batch.Add(entry);
        }

        return batch;
    }

    /// <summary>A local id at the head of the queue has no plan change left that could name it: the server refused the meal, so the change goes out alone and is a no-op there.</summary>
    private static bool HasServerId(string mealId, List<OutboxEntry> batch) =>
        batch.Count == 0 || !mealId.StartsWith(LocalMealPrefix, StringComparison.Ordinal);

    private async Task SendAsync(AppApiClient account, OutboxLane lane, IReadOnlyList<OutboxEntry> batch, CancellationToken cancel)
    {
        DeviceChange[] changes = [.. batch.Select(e => e.Change)];
        Dictionary<string, string> mealIds = [with(StringComparer.Ordinal)];
        switch (lane)
        {
            case OutboxLane.Shopping:
                var list = await account.SyncShoppingListAsync(
                    new AppShoppingSyncRequest(
                        [.. changes.OfType<LineTicked>().Select(t => new AppShoppingTick(t.Key, t.Done))],
                        [.. changes.OfType<LineAdded>().Select(l => new AppShoppingOwn(l.Id, l.Name, l.Department))],
                        [.. changes.OfType<StapleSet>().Select(s => new AppShoppingStaple(s.Name, s.Department, s.On))]),
                    cancel).ConfigureAwait(false);
                store.Complete(DeviceStore.Shopping, list, batch, [], mealIds);
                break;
            case OutboxLane.Plan:
                var plan = await account.SyncWeekPlanAsync(new AppPlanSyncRequest([.. changes.Select(ToPlanChange)]), cancel).ConfigureAwait(false);
                foreach (var planned in changes.OfType<MealPlanned>())
                {
                    if (plan.Plan.Meals.FirstOrDefault(planned.IsSameDish) is { } meal)
                    {
                        mealIds[planned.LocalId] = meal.Id;
                    }
                }

                store.Complete(DeviceStore.Plan, plan.Plan, batch, plan.Rejected.Where(i => i >= 0 && i < changes.Length).Select(i => changes[i]), mealIds);
                break;
            case OutboxLane.Diary:
                var diary = await account.SyncDiaryAsync(
                    new AppDiarySyncRequest(
                        [.. changes.OfType<DiaryAdded>().Select(a => a.Entry)], [.. changes.OfType<DiaryRemoved>().Select(r => r.EntryId)]),
                    cancel).ConfigureAwait(false);
                // The diary's answer does not name what it refused, but a stored entry is in it.
                var stored = diary.Entries.Select(e => e.Id).Concat(changes.OfType<DiaryRemoved>().Select(r => r.EntryId)).ToHashSet(StringComparer.Ordinal);
                store.Complete(DeviceStore.Diary, diary, batch, changes.OfType<DiaryAdded>().Where(a => !stored.Contains(a.EntryId)), mealIds);
                break;
            case OutboxLane.Recipes:
                var kept = await account.SyncRecipesAsync(new AppRecipeSyncRequest([.. changes.Select(ToRecipeChange)]), cancel).ConfigureAwait(false);
                store.CompleteRecipes(kept.Recipes, batch, kept.Rejected.Where(i => i >= 0 && i < changes.Length).Select(i => changes[i]));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(lane), lane, null);
        }
    }

    private static AppRecipeChange ToRecipeChange(DeviceChange change) => change switch
    {
        FavoriteSet f => new AppRecipeChange(AppRecipeChangeKind.Favorite, f.RecipeId, Favorite: f.On),
        ServingsSet s => new AppRecipeChange(AppRecipeChangeKind.Servings, s.RecipeId, Servings: s.Servings),
        NoteWritten n => new AppRecipeChange(AppRecipeChangeKind.Note, n.RecipeId, Note: n.Note),
        _ => throw new ArgumentException($"Not a change to a recipe: {change.GetType().Name}", nameof(change)),
    };

    private static AppPlanChange ToPlanChange(DeviceChange change) => change switch
    {
        MealPlanned p => new AppPlanChange(AppPlanChangeKind.Plan, Day: p.Day, Meal: p.Meal, RecipeId: p.RecipeId, Party: p.Party),
        MealRemoved r => new AppPlanChange(AppPlanChangeKind.Remove, r.MealId),
        MealMoved m => new AppPlanChange(AppPlanChangeKind.Move, m.MealId, m.Day, m.Meal),
        LeftoversSet l => new AppPlanChange(AppPlanChangeKind.Leftovers, l.MealId, Leftovers: l.Leftovers),
        _ => throw new ArgumentException($"Not a plan change: {change.GetType().Name}", nameof(change)),
    };
}

/// <summary>What a run loads after sending.</summary>
internal enum DeviceRefresh
{
    /// <summary>Nothing: only send.</summary>
    None = 0,

    /// <summary>The household, list, plan and diary, and the recipes when they are no longer fresh.</summary>
    WhenOld = 1,

    /// <summary>All of it.</summary>
    Everything = 2,
}
