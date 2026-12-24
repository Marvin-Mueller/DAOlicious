using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Web.Api;
using Microsoft.Data.Sqlite;

namespace DAOlicious.App.Core;

/// <summary>Opening the database, and reading and writing its rows inside an open connection.</summary>
internal sealed partial class DeviceStore
{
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
