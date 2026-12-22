using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Web.Api;
using Microsoft.Data.Sqlite;

namespace DAOlicious.App.Core;

/// <summary>A change waiting in the outbox.</summary>
/// <param name="Seq">Its position: changes are sent in this order.</param>
/// <param name="Sent">It was sent at least once, so the server may already have it although no answer came.</param>
/// <param name="Change">The change.</param>
internal sealed record OutboxEntry(long Seq, bool Sent, DeviceChange Change);

/// <summary>
/// The app's file on the device (SQLite): the server's last answers, the recipes with their
/// flags, and the outbox. Stored as the contract's JSON, so there is no second model of a recipe
/// to keep in step. The server stays the source of truth: everything except the outbox can be
/// loaded again, so an answer an older app version stored and this one cannot read counts as
/// not stored. Every call opens its own pooled connection and may run on any thread.
/// </summary>
internal sealed class DeviceStore : IDisposable
{
    /// <summary>State names.</summary>
    public const string Account = "account", Household = "household", Shopping = "shopping", Plan = "plan", Diary = "diary", RecipesVersion = "recipes", Today = "today";

    /// <summary>Names the build of the recipe model the stored recipes were written with.</summary>
    private static readonly string Build = typeof(RecipeDetail).Module.ModuleVersionId.ToString("N");

    private readonly string _connectionString;

    /// <summary>Names one state of the stored recipes.</summary>
    /// <param name="Version">The server's version of its last answer.</param>
    /// <param name="Build">The build that stored it.</param>
    /// <param name="Edit">Set when an answer to a change made here has replaced a part since.</param>
    internal sealed record RecipesStamp(string Version, string Build, string? Edit = null);

    /// <summary>Opens the file, creating it and its tables when missing.</summary>
    public DeviceStore(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
        using var db = Open();
        _ = Run(db, """
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS state (name TEXT PRIMARY KEY, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS recipe (id TEXT PRIMARY KEY, position INTEGER NOT NULL, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS outbox (seq INTEGER PRIMARY KEY AUTOINCREMENT, lane INTEGER NOT NULL, sent INTEGER NOT NULL DEFAULT 0, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS meal_id (local TEXT PRIMARY KEY, id TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS refused (seq INTEGER PRIMARY KEY AUTOINCREMENT, json TEXT NOT NULL);
            """);
    }

    /// <summary>Lets go of the file.</summary>
    public void Dispose()
    {
        using var db = new SqliteConnection(_connectionString);
        SqliteConnection.ClearPool(db);
    }

    /// <summary>A stored answer, or null when there is none this version can read.</summary>
    public T? Read<T>(string name)
        where T : class
    {
        using var db = Open();
        return Read<T>(db, name);
    }

    /// <summary>Stores an answer.</summary>
    public void Write<T>(string name, T value)
    {
        using var db = Open();
        Write(db, name, value);
    }

    /// <summary>A stored answer together with the changes still waiting on top of it, from the same moment.</summary>
    public (T? State, IReadOnlyList<DeviceChange> Waiting) ReadWithWaiting<T>(string name, OutboxLane lane)
        where T : class
    {
        using var db = Open();
        using var transaction = db.BeginTransaction(deferred: true);
        return (Read<T>(db, name), WaitingChanges(db, lane));
    }

    /// <summary>
    /// Makes the file the account's: another account's data and unsent changes are deleted, so
    /// they are neither shown to nor sent for someone else.
    /// </summary>
    public void UseAccount(string accountId)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        if (Read<string>(db, Account) is { } stored && stored != accountId)
        {
            Clear(db);
        }

        Write(db, Account, accountId);
        transaction.Commit();
    }

    /// <summary>Deletes everything (signing out).</summary>
    /// <param name="unlessWaiting">Deletes nothing while the outbox holds changes.</param>
    public void Clear(bool unlessWaiting = false)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        if (unlessWaiting && LastSeq(db) > 0)
        {
            return;
        }

        Clear(db);
        transaction.Commit();
    }

    /// <summary>
    /// All stored recipes in the list's order as the server sent them, and the changes waiting on
    /// top of them, from the same moment.
    /// </summary>
    /// <param name="known">The state the caller still has; its recipes are not read again (null in the answer).</param>
    public (RecipesStamp? Stamp, IReadOnlyList<AppStoredRecipe>? Recipes, IReadOnlyList<DeviceChange> Waiting) RecipesWithWaiting(RecipesStamp? known)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction(deferred: true);
        var stamp = Read<RecipesStamp>(db, RecipesVersion);
        return (stamp, stamp is not null && stamp == known ? null : Recipes(db), WaitingChanges(db, OutboxLane.Recipes));
    }

    /// <summary>One stored recipe, or null, and the changes waiting on top of it.</summary>
    public (AppStoredRecipe? Recipe, IReadOnlyList<DeviceChange> Waiting) RecipeWithWaiting(string id)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction(deferred: true);
        return (Recipe(db, id), WaitingChanges(db, OutboxLane.Recipes));
    }

    private static List<AppStoredRecipe> Recipes(SqliteConnection db) =>
        [.. Rows(db, "SELECT json FROM recipe ORDER BY position", r => Parse<AppStoredRecipe>(r.GetString(0))).OfType<AppStoredRecipe>()];

    private static AppStoredRecipe? Recipe(SqliteConnection db, string id) =>
        Rows(db, "SELECT json FROM recipe WHERE id = $id", r => Parse<AppStoredRecipe>(r.GetString(0)), ("$id", id)).FirstOrDefault();

    /// <summary>Replaces the stored recipes with the server's.</summary>
    public void WriteRecipes(string version, IReadOnlyList<AppStoredRecipe> recipes)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        _ = Run(db, "DELETE FROM recipe");
        for (var i = 0; i < recipes.Count; i++)
        {
            _ = Run(db, "INSERT INTO recipe (id, position, json) VALUES ($id, $position, $json)",
                ("$id", recipes[i].Recipe.Id), ("$position", i), ("$json", Json(recipes[i])));
        }

        Write(db, RecipesVersion, new RecipesStamp(version, Build));
        transaction.Commit();
    }

    /// <summary>
    /// The version of the stored recipes. Null after an app update: the recipes were stored with
    /// the fields the old app knew, so a flag detail that is new in this one is missing in them
    /// although nothing changed on the server, and all of them are loaded again. Null too when
    /// none of them can be read, and after <see cref="CompleteRecipes"/>: what is stored is then no
    /// longer the answer this version names.
    /// </summary>
    public string? KnownRecipes() =>
        Read<RecipesStamp>(RecipesVersion) is { Edit: null } stamp && stamp.Build == Build && HasRecipes() ? stamp.Version : null;

    /// <summary>Whether the server's recipes were ever stored, by any build, in a form this one can read; also when there are none.</summary>
    public bool HasRecipes()
    {
        using var db = Open();
        // The first row answers for all in the usual case; reading every one costs too much here.
        return Read<RecipesStamp>(db, RecipesVersion) is not null
            && (Rows(db, "SELECT json FROM recipe ORDER BY position LIMIT 1", r => Parse<AppStoredRecipe>(r.GetString(0))) is not [null] || Recipes(db).Count > 0);
    }

    /// <summary>The server's recipes did not change, only their version.</summary>
    public void KeepRecipes(string version) => Write(RecipesVersion, new RecipesStamp(version, Build));

    /// <summary>Puts a change at the end of the outbox.</summary>
    public void Add(DeviceChange change)
    {
        using var db = Open();
        Add(db, change);
    }

    /// <summary>
    /// Adds a change that takes back <paramref name="undone"/>. When that was never sent, both
    /// just disappear; otherwise the server may have it, so the change waits in line.
    /// </summary>
    public void AddUndo(DeviceChange change, Func<DeviceChange, bool> undone)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        if (Waiting(db, change.Lane).FirstOrDefault(e => undone(e.Change)) is { Sent: false } unsent)
        {
            Delete(db, unsent.Seq);
        }
        else
        {
            Add(db, change);
        }

        transaction.Commit();
    }

    /// <summary>Takes a planned meal off the plan (<see cref="MealUndo"/>).</summary>
    public void RemoveMeal(string mealId)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        var id = MealIds(db).GetValueOrDefault(mealId, mealId);
        var waiting = Waiting(db, OutboxLane.Plan);
        // After a move a dish is no longer where it was planned, so its plan cannot be found by day and
        // meal: everything goes out in order then, the removal last.
        var undo = waiting.Exists(e => e.Change is MealMoved)
            ? new MealUndo([], new MealRemoved(id))
            : MealUndo.Of(id, Read<AppWeekPlanResponse>(db, Plan)?.Meals ?? [], waiting);
        foreach (var entry in undo.Dropped)
        {
            Delete(db, entry.Seq);
        }

        if (undo.Removal is { } removal)
        {
            Add(db, removal);
        }

        transaction.Commit();
    }

    /// <summary>The position of the newest waiting change, 0 when none waits; every later change gets a higher one.</summary>
    public long LastSeq()
    {
        using var db = Open();
        return LastSeq(db);
    }

    /// <summary>The position of the lane's newest waiting change, 0 when none waits.</summary>
    public long LastSeq(OutboxLane lane)
    {
        using var db = Open();
        return Rows(db, "SELECT IFNULL(MAX(seq), 0) FROM outbox WHERE lane = $lane", r => r.GetInt64(0), ("$lane", (int)lane)).Single();
    }

    private static long LastSeq(SqliteConnection db) =>
        Rows(db, "SELECT IFNULL(MAX(seq), 0) FROM outbox", r => r.GetInt64(0)).Single();

    /// <summary>The lane's next changes to send as <paramref name="choose"/> picks them, marked as sent.</summary>
    public IReadOnlyList<OutboxEntry> Take(OutboxLane lane, Func<IReadOnlyList<OutboxEntry>, IReadOnlyList<OutboxEntry>> choose)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        var batch = choose(Waiting(db, lane));
        foreach (var entry in batch)
        {
            _ = Run(db, "UPDATE outbox SET sent = 1 WHERE seq = $seq", ("$seq", entry.Seq));
        }

        transaction.Commit();
        return batch;
    }

    /// <summary>
    /// Takes over the server's answer to a batch in one step: the changes leave the outbox, the
    /// answer becomes the stored state, refused changes are kept for a notice, and meals planned
    /// on the device get the server's ids.
    /// </summary>
    public void Complete<T>(string name, T state, IReadOnlyList<OutboxEntry> batch, IEnumerable<DeviceChange> refused, IReadOnlyDictionary<string, string> mealIds)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        Drop(db, batch, refused);
        foreach (var (local, id) in mealIds)
        {
            _ = Run(db, "INSERT OR REPLACE INTO meal_id (local, id) VALUES ($local, $id)", ("$local", local), ("$id", id));
        }

        Write(db, name, state);
        transaction.Commit();
    }

    /// <summary>
    /// Takes over the server's answer to changes of recipes in one step: they leave the outbox, and
    /// the recipes they were about keep what the server has now.
    /// </summary>
    public void CompleteRecipes(IReadOnlyList<AppRecipeKept> kept, IReadOnlyList<OutboxEntry> batch, IEnumerable<DeviceChange> refused)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        Drop(db, batch, refused);
        var changed = false;
        foreach (var (id, extras) in kept)
        {
            if (Recipe(db, id) is { } stored && stored.Extras != extras)
            {
                _ = Run(db, "UPDATE recipe SET json = $json WHERE id = $id", ("$id", id), ("$json", Json(stored with { Extras = extras })));
                changed = true;
            }
        }

        if (changed && Read<RecipesStamp>(db, RecipesVersion) is { } stamp)
        {
            Write(db, RecipesVersion, stamp with { Edit = Guid.NewGuid().ToString("N") });
        }

        transaction.Commit();
    }

    /// <summary>Takes a change the server refuses to read out of the outbox and keeps it for a notice.</summary>
    public void Refuse(OutboxEntry entry)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        Drop(db, [entry], [entry.Change]);
        transaction.Commit();
    }

    /// <summary>Changes the server did not take, oldest first.</summary>
    public IReadOnlyList<DeviceChange> Refused()
    {
        using var db = Open();
        return [.. Rows(db, "SELECT json FROM refused ORDER BY seq", r => Parse<DeviceChange>(r.GetString(0))).OfType<DeviceChange>()];
    }

    /// <summary>Forgets the lane's refused changes once the person has seen them.</summary>
    public void ClearRefused(OutboxLane lane)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        foreach (var (seq, change) in Rows(db, "SELECT seq, json FROM refused", r => (r.GetInt64(0), Parse<DeviceChange>(r.GetString(1)))))
        {
            if (change?.Lane == lane)
            {
                _ = Run(db, "DELETE FROM refused WHERE seq = $seq", ("$seq", seq));
            }
        }

        transaction.Commit();
    }

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(_connectionString);
        db.Open();
        return db;
    }

    private static void Add(SqliteConnection db, DeviceChange change) =>
        _ = Run(db, "INSERT INTO outbox (lane, json) VALUES ($lane, $json)", ("$lane", (int)change.Lane), ("$json", Json(change)));

    private static void Drop(SqliteConnection db, IReadOnlyList<OutboxEntry> batch, IEnumerable<DeviceChange> refused)
    {
        foreach (var entry in batch)
        {
            Delete(db, entry.Seq);
        }

        foreach (var change in refused)
        {
            _ = Run(db, "INSERT INTO refused (json) VALUES ($json)", ("$json", Json(change)));
        }
    }

    private static void Delete(SqliteConnection db, long seq) => _ = Run(db, "DELETE FROM outbox WHERE seq = $seq", ("$seq", seq));

    private static void Clear(SqliteConnection db) =>
        _ = Run(db, "DELETE FROM state; DELETE FROM recipe; DELETE FROM outbox; DELETE FROM meal_id; DELETE FROM refused;");

    /// <summary>The server's ids of the meals planned on this device.</summary>
    private static Dictionary<string, string> MealIds(SqliteConnection db) =>
        Rows(db, "SELECT local, id FROM meal_id", r => (Local: r.GetString(0), Id: r.GetString(1))).ToDictionary(m => m.Local, m => m.Id, StringComparer.Ordinal);

    /// <summary>
    /// The lane's changes in order, meals named by the server's id where it is known. A row this
    /// version cannot read (written by a newer one before going back) stays for the version that can.
    /// </summary>
    private static List<OutboxEntry> Waiting(SqliteConnection db, OutboxLane lane)
    {
        var ids = lane == OutboxLane.Plan ? MealIds(db) : [];
        return [.. Rows(db, "SELECT seq, sent, json FROM outbox WHERE lane = $lane ORDER BY seq",
                r => (Seq: r.GetInt64(0), Sent: r.GetBoolean(1), Change: Parse<DeviceChange>(r.GetString(2))), ("$lane", (int)lane))
            .Where(e => e.Change is not null)
            .Select(e => new OutboxEntry(e.Seq, e.Sent, e.Change switch
            {
                MealRemoved removed => removed with { MealId = ids.GetValueOrDefault(removed.MealId, removed.MealId) },
                LeftoversSet set => set with { MealId = ids.GetValueOrDefault(set.MealId, set.MealId) },
                MealMoved moved => moved with { MealId = ids.GetValueOrDefault(moved.MealId, moved.MealId) },
                _ => e.Change!,
            }))];
    }

    private static IReadOnlyList<DeviceChange> WaitingChanges(SqliteConnection db, OutboxLane lane) => [.. Waiting(db, lane).Select(e => e.Change)];

    private static T? Read<T>(SqliteConnection db, string name)
        where T : class =>
        Rows(db, "SELECT json FROM state WHERE name = $name", r => Parse<T>(r.GetString(0)), ("$name", name)).FirstOrDefault();

    private static void Write<T>(SqliteConnection db, string name, T value) =>
        _ = Run(db, "INSERT OR REPLACE INTO state (name, json) VALUES ($name, $json)", ("$name", name), ("$json", Json(value)));

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, AppApiContract.JsonOptions);

    private static T? Parse<T>(string json)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, AppApiContract.JsonOptions);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    private static int Run(SqliteConnection db, string sql, params ReadOnlySpan<(string Name, object Value)> values)
    {
        using var command = Command(db, sql, values);
        return command.ExecuteNonQuery();
    }

    private static List<T> Rows<T>(SqliteConnection db, string sql, Func<SqliteDataReader, T> read, params ReadOnlySpan<(string Name, object Value)> values)
    {
        using var command = Command(db, sql, values);
        using var reader = command.ExecuteReader();
        List<T> rows = [];
        while (reader.Read())
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    private static SqliteCommand Command(SqliteConnection db, string sql, ReadOnlySpan<(string Name, object Value)> values)
    {
        var command = db.CreateCommand();
#pragma warning disable CA2100 // Every caller passes a literal; values are parameters.
        command.CommandText = sql;
#pragma warning restore CA2100
        foreach (var (name, value) in values)
        {
            _ = command.Parameters.AddWithValue(name, value);
        }

        return command;
    }
}
