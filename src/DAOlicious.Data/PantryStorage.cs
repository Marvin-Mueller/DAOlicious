using System.Text.Json;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>
/// How long an opened, refrigerated food keeps (docs/features/pantry.md point 5, wish 20d), as the ingest
/// exported it from the knowledge base (<c>storage_rules</c>, data contract version 8).
/// </summary>
/// <param name="Id">Rule id ("milk").</param>
/// <param name="Words">German food names the rule is for, matched like dislikes ("milch" also matches "Vollmilch").</param>
/// <param name="Unless">Names that are ruled out although they end like a word ("Kokosmilch").</param>
/// <param name="OpenedDays">Days it keeps once opened (the lower end of the source's range).</param>
/// <param name="Source">Where the value comes from, shown next to the hint.</param>
/// <param name="SourceUrl">Link to the source.</param>
public sealed record StorageRule(
    string Id, IReadOnlyList<string> Words, IReadOnlyList<string> Unless, int OpenedDays, string Source, string SourceUrl);

/// <summary>The opened hint of one pantry item: its rule and how long it has been open.</summary>
/// <param name="Rule">The matching rule.</param>
/// <param name="DaysOpen">Whole days since it was opened (0 on the day it was opened).</param>
public sealed record OpenedHint(StorageRule Rule, int DaysOpen)
{
    /// <summary>Open longer than the rule's days.</summary>
    public bool TooLong => DaysOpen > Rule.OpenedDays;

    /// <summary>Its last day by the rule, or the day before: time to use it up.</summary>
    public bool Soon => !TooLong && Rule.OpenedDays - DaysOpen <= 1;
}

/// <summary>Pure rule for the opened hint (no I/O; today comes in as input).</summary>
public static class PantryStorage
{
    /// <summary>
    /// The first rule whose word matches the item's name (and no <see cref="StorageRule.Unless"/>
    /// word does), with the days the item has been open; null when it is not opened, is a frozen
    /// dish or no rule fits. A frozen item keeps by other rules, so it gets none.
    /// </summary>
    public static OpenedHint? For(PantryItem item, IReadOnlyList<StorageRule> rules, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(rules);
        return item.Opened is { } opened && !Freezer.IsDish(item) && RuleFor(item.Name, rules) is { } rule
            ? new OpenedHint(rule, Math.Max(0, today.DayNumber - opened.DayNumber))
            : null;
    }

    /// <summary>
    /// Opened items past their rule's days, longest over first (then by name): what the today card names
    /// ("Opened too long", docs/features/pantry.md point 5). Items on their last days ("soon") stay on the
    /// pantry row only, so the card speaks up once a guide value has passed.
    /// </summary>
    public static IReadOnlyList<PantryItem> OpenTooLong(IEnumerable<PantryItem> items, IReadOnlyList<StorageRule> rules, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(rules);
        return rules.Count == 0 ? [] : [.. items
            .Select(item => (Item: item, Hint: For(item, rules, today)))
            .Where(x => x.Hint is { TooLong: true })
            .OrderByDescending(x => x.Hint!.DaysOpen - x.Hint.Rule.OpenedDays)
            .ThenBy(x => x.Item.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => x.Item)];
    }

    /// <summary>The first rule for <paramref name="name"/>: a word matches and no unless word does; null when none fits.</summary>
    public static StorageRule? RuleFor(string? name, IReadOnlyList<StorageRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return string.IsNullOrWhiteSpace(name) ? null : rules.FirstOrDefault(r =>
            r.Words.Any(w => TasteRule.Matches(w, name)) && !r.Unless.Any(u => TasteRule.Matches(u, name)));
    }
}

/// <summary>Read side of the <c>storage_rules</c> and <c>freezer_rules</c> tables (written only by the ingest).</summary>
public interface IStorageRules
{
    /// <summary>Every rule in match order; empty for a file without the table (older DB).</summary>
    IReadOnlyList<StorageRule> All();

    /// <summary>Every freezer rule in match order; empty for a file without the table (older DB).</summary>
    IReadOnlyList<FreezerRule> Freezer();
}

/// <summary>SQLite implementation of <see cref="IStorageRules"/> over <c>recipes.db</c>.</summary>
public sealed class SqliteStorageRules(string connectionString) : IStorageRules
{
    /// <inheritdoc />
    public IReadOnlyList<StorageRule> All() => Read(
        "storage_rules",
        "SELECT id, words_json, unless_json, opened_days, source, source_url FROM storage_rules ORDER BY position",
        (id, words, unless, days, source, url) =>
        new StorageRule(id, words, unless, days, source, url));

    /// <inheritdoc />
    public IReadOnlyList<FreezerRule> Freezer() => Read(
        "freezer_rules",
        "SELECT id, words_json, unless_json, frozen_months, source, source_url FROM freezer_rules ORDER BY position",
        (id, words, unless, months, source, url) =>
        new FreezerRule(id, words, unless, months, source, url));

    /// <summary>Both tables share their shape (id, words, unless, one number, source); empty without the table (older DB).</summary>
    private List<T> Read<T>(string table, string query, Func<string, string[], string[], int, string, string, T> create)
    {
        using var conn = new SqliteConnection(connectionString);
        conn.Open();
        using var exists = conn.CreateCommand();
        exists.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = $table";
        _ = exists.Parameters.AddWithValue("$table", table);
        if (exists.ExecuteScalar() is null)
        {
            return [];
        }

        using var cmd = conn.CreateCommand();
#pragma warning disable CA2100 // one of the two constant queries above, no user input
        cmd.CommandText = query;
#pragma warning restore CA2100
        using var reader = cmd.ExecuteReader();
        List<T> rules = [];
        while (reader.Read())
        {
            rules.Add(create(
                reader.GetString(0), Words(reader.GetString(1)), Words(reader.GetString(2)),
                reader.GetInt32(3), reader.GetString(4), reader.GetString(5)));
        }

        return rules;
    }

    private static string[] Words(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<string[]>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
