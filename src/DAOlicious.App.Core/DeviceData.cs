using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core;

/// <summary>
/// The household's data on the device: what the app's screens read and change, with or without a
/// connection. Reads answer from the device at once and already show every change made here;
/// changes wait in the outbox and go to the server in order (<see cref="SendAsync"/> after a tap,
/// <see cref="SyncAsync"/> when the app opens). One instance per app.
/// </summary>
public sealed partial class DeviceData : IDisposable
{
    private readonly DeviceStore _store;
    private readonly DeviceSync _sync;
    private volatile ParsedRecipes? _parsed;

    private sealed record ParsedRecipes(DeviceStore.RecipesStamp Stamp, IReadOnlyList<AppStoredRecipe> Recipes);

    /// <summary>Opens the device's file at <paramref name="path"/>, creating it when missing.</summary>
    /// <param name="path">The file.</param>
    /// <param name="api">The way to the server.</param>
    /// <param name="time">The device's clock, for when "today" ends and when recipes are old; the system's when left out.</param>
    public DeviceData(string path, AppApiClient api, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        ArgumentNullException.ThrowIfNull(api);
        _store = new DeviceStore(path);
        // Next to the file, so the folder's protection and "no backup" count for the pictures too.
        Photos = new DevicePhotos(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "photos"), api, _time);
        _sync = new DeviceSync(_store, Photos, api, _time);
    }

    /// <summary>Whose data this is; null before the first sync.</summary>
    public string? AccountId => _store.Read<string>(DeviceStore.Account);

    /// <summary>Whether changes made here still wait for the server.</summary>
    public bool HasWaiting => _store.LastSeq() > 0;

    /// <summary>Whether changes to one part of the household still wait for the server.</summary>
    /// <param name="lane">The part.</param>
    public bool IsWaiting(OutboxLane lane) => _store.LastSeq(lane) > 0;

    /// <summary>People and groups for "Today for" and the verdicts; null before the first sync.</summary>
    public DeviceHousehold? Household =>
        _store.Read<AppHouseholdResponse>(DeviceStore.Household) is { } household ? new DeviceHousehold(household) : null;

    /// <summary>Whether recipes this build can read have arrived since the last <see cref="ForgetAsync"/>, also when there are none.</summary>
    public bool HasRecipes => _store.HasRecipes();

    /// <summary>All recipes with their flags in the list's order, not rated for anyone (<see cref="DeviceHousehold.Rate"/>).</summary>
    public IReadOnlyList<AppStoredRecipe> Recipes()
    {
        // Read once per version: the list, its sheets and every tap in "Today for" go through all of them.
        var parsed = _parsed;
        var (stamp, read, waiting) = _store.RecipesWithWaiting(parsed?.Stamp);
        if (read is not null)
        {
            _parsed = stamp is null ? null : new ParsedRecipes(stamp, read);
        }

        return PendingChanges.On(read ?? parsed?.Recipes ?? [], waiting);
    }

    /// <summary>The recipes' pictures.</summary>
    public DevicePhotos Photos { get; }

    /// <summary>Web path of the picture that stands for a recipe, or null.</summary>
    internal static string? PhotoOf(AppStoredRecipe stored) => stored.Photo ?? stored.Recipe.ImagePath;

    /// <summary>One recipe with its flags, or null when the device does not have it.</summary>
    public RecipeDetail? Recipe(string id) => StoredRecipe(id)?.Recipe;

    /// <summary>One recipe with what the household keeps with it, changes made here included, or null when the device does not have it.</summary>
    public AppStoredRecipe? StoredRecipe(string id) =>
        _store.RecipeWithWaiting(id) is ({ } recipe, var waiting) ? PendingChanges.On([recipe], waiting)[0] : null;

    /// <summary>The shopping list with the changes made here; null before the first sync.</summary>
    public AppShoppingListResponse? ShoppingList() =>
        _store.ReadWithWaiting<AppShoppingListResponse>(DeviceStore.Shopping, OutboxLane.Shopping) is ({ } list, var waiting)
            ? PendingChanges.On(list, waiting) : null;

    /// <summary>The week plan with the changes made here; null before the first sync.</summary>
    public AppWeekPlanResponse? WeekPlan() =>
        _store.ReadWithWaiting<AppWeekPlanResponse>(DeviceStore.Plan, OutboxLane.Plan) is ({ } plan, var waiting)
            ? PendingChanges.On(plan, waiting) : null;

    /// <summary>The diaries with the changes made here; null before the first sync.</summary>
    public AppDiaryResponse? Diary() =>
        _store.ReadWithWaiting<AppDiaryResponse>(DeviceStore.Diary, OutboxLane.Diary) is ({ } diary, var waiting)
            ? PendingChanges.On(diary, waiting) : null;

    /// <summary>
    /// Changes the server did not take (a day that is full or past, a recipe that is gone, a
    /// change it cannot read), for a notice; they are not sent again.
    /// </summary>
    public IReadOnlyList<DeviceChange> Refused() => _store.Refused();

    /// <summary>The person has seen the notice about one part's <see cref="Refused"/> changes; the others stay for theirs.</summary>
    /// <param name="lane">The part.</param>
    public void ClearRefused(OutboxLane lane) => _store.ClearRefused(lane);

    /// <summary>Ticks a shopping line off or opens it again.</summary>
    public void Tick(string key, bool done) => _store.Add(new LineTicked(key, done));

    /// <summary>
    /// Adds an own shopping line; without a department the server guesses one. The name is cut
    /// here as the server cuts it, so a tick made before the first answer names the same line.
    /// </summary>
    public void AddLine(string name, string? department = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _store.Add(new LineAdded(NewId(), Data.ShoppingList.CleanName(name), department));
    }

    /// <summary>Switches "Immer im Haus" for a line.</summary>
    public void SetStaple(string name, string? department, bool on) => _store.Add(new StapleSet(name, department, on));

    /// <summary>Plans a recipe for a day, meal and party.</summary>
    public void Plan(DateOnly day, MealSlot meal, RecipeDetail recipe, string party)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        _store.Add(new MealPlanned(DeviceSync.LocalMealPrefix + NewId(), day, meal, recipe.Id, recipe.Title, party));
    }

    /// <summary>Removes a planned meal.</summary>
    public void RemoveMeal(string mealId) => _store.RemoveMeal(mealId);

    /// <summary>Moves a planned meal to another day or meal.</summary>
    public void MoveMeal(string mealId, DateOnly day, MealSlot meal) => _store.Add(new MealMoved(mealId, day, meal));

    /// <summary>Marks a planned meal as leftovers or as cooked fresh.</summary>
    public void SetLeftovers(string mealId, bool leftovers) => _store.Add(new LeftoversSet(mealId, leftovers));

    /// <summary>Logs a meal, eaten from a recipe or as free text.</summary>
    public void LogMeal(string personId, DateTimeOffset at, RecipeDetail? recipe, string? text = null, string? note = null) =>
        _store.Add(new DiaryAdded(new AppDiaryAdd(NewId(), personId, at, DiaryKind.Meal, recipe?.Id, text, Note: note), recipe?.Title));

    /// <summary>Logs complaints with their strength (1 to 3).</summary>
    public void LogComplaints(string personId, DateTimeOffset at, Complaints complaints, int strength, string? note = null) =>
        _store.Add(new DiaryAdded(new AppDiaryAdd(NewId(), personId, at, DiaryKind.Complaint, Complaints: complaints, Strength: strength, Note: note)));

    /// <summary>Logs a day without complaints.</summary>
    public void LogNoComplaints(string personId, DateTimeOffset at) =>
        _store.Add(new DiaryAdded(new AppDiaryAdd(NewId(), personId, at, DiaryKind.NoComplaints)));

    /// <summary>Removes a diary entry.</summary>
    public void RemoveDiaryEntry(string entryId) => _store.AddUndo(
        new DiaryRemoved(entryId), change => change is DiaryAdded added && added.EntryId == entryId);

    /// <summary>Marks a recipe as a favourite or takes the mark away.</summary>
    public void SetFavorite(string recipeId, bool on) => _store.Add(new FavoriteSet(recipeId, on));

    /// <summary>Corrects the portions a recipe is written for (1 to <see cref="Portions.MaxServings"/>).</summary>
    public void SetServings(string recipeId, int servings)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(servings, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(servings, Portions.MaxServings);
        _store.Add(new ServingsSet(recipeId, servings));
    }

    /// <summary>Writes the note on a recipe; empty removes it.</summary>
    public void SetNote(string recipeId, string? note) => _store.Add(new NoteWritten(recipeId, RecipeNotes.Clean(note)));

    /// <summary>Sends the waiting changes; null when all arrived, else why not (they stay and go with the next call).</summary>
    public Task<AppApiFailure?> SendAsync(CancellationToken cancel = default) => _sync.RunAsync(DeviceRefresh.None, stored: null, cancel);

    /// <summary>Sends the waiting changes, then loads what changed on the server; null when all of it worked.</summary>
    /// <param name="recipesOnlyWhenOld">Leaves the recipes out while the last answer is less than an hour old.</param>
    /// <param name="stored">Called after each part that was loaded; the recipes, which take longest, come last.</param>
    /// <param name="cancel">Ends the sync.</param>
    public Task<AppApiFailure?> SyncAsync(bool recipesOnlyWhenOld = false, Action? stored = null, CancellationToken cancel = default) =>
        _sync.RunAsync(recipesOnlyWhenOld ? DeviceRefresh.WhenOld : DeviceRefresh.Everything, stored, cancel);

    /// <summary>Deletes everything stored here (signing out, <see cref="HouseholdSync.SignOutAsync"/>).</summary>
    /// <param name="unlessWaiting">Keeps all of it while changes made here still wait for the server.</param>
    /// <param name="cancel">Ends the wait for a running sync.</param>
    public Task ForgetAsync(bool unlessWaiting = false, CancellationToken cancel = default) => _sync.ForgetAsync(unlessWaiting, cancel);

    /// <inheritdoc/>
    public void Dispose()
    {
        _sync.Dispose();
        _store.Dispose();
    }

    private static string NewId() => Guid.NewGuid().ToString("N");
}
