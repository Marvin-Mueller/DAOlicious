using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>Read side of the <c>products</c> table (written only by the ingest).</summary>
public interface IProductQuery
{
    /// <summary>The stored product for a normalised barcode, or null (not fetched yet, older DB).</summary>
    ProductReadModel? Find(string barcode);
}

/// <summary>SQLite implementation of <see cref="IProductQuery"/> over <c>recipes.db</c>.</summary>
/// <param name="connectionString">The recipe DB.</param>
/// <param name="household">
/// The household whose own label photos count (<c>product_labels</c>, schema 13), or null for a
/// DB of the household's own: every label row is its. Never another household's label.
/// </param>
public sealed class SqliteProductQuery(string connectionString, string? household = null) : IProductQuery
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private const string Columns =
        "barcode, name, brand, quantity, state, lines_json, flags_json, unknown_json, traces_json, lactose_free, flags_version";

    private const string OffSql = $"SELECT {Columns}, source_modified, fetched_at FROM products WHERE barcode = $barcode";

    private const string AnyLabelSql =
        $"SELECT {Columns}, saved_at FROM product_labels WHERE barcode = $barcode ORDER BY saved_at DESC LIMIT 1";

    private const string OwnLabelSql =
        $"SELECT {Columns}, saved_at FROM product_labels WHERE barcode = $barcode AND household_id = $household";

    /// <summary>
    /// The stored product: the Open Food Facts row when it is rated from a German list, else the
    /// household's own checked label photo, else whatever Open Food Facts answered.
    /// </summary>
    public ProductReadModel? Find(string barcode)
    {
        ArgumentNullException.ThrowIfNull(barcode);
        using var conn = new SqliteConnection(connectionString);
        conn.Open();
        var fromOff = HasTable(conn, "products") ? FindOpenFoodFacts(conn, barcode) : null;
        return fromOff is { State: ProductState.Ok }
            ? fromOff
            : (HasTable(conn, "product_labels") ? FindLabel(conn, barcode) : null) ?? fromOff;
    }

    private static ProductReadModel? FindOpenFoodFacts(SqliteConnection conn, string barcode)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = OffSql;
        _ = cmd.Parameters.AddWithValue("$barcode", barcode);
        using var reader = cmd.ExecuteReader();
        return !reader.Read() ? null : Read(
            reader,
            reader.IsDBNull(11) ? null : ParseDate(reader.GetString(11)),
            ParseDate(reader.GetString(12)) ?? DateTimeOffset.MinValue,
            fromLabel: false);
    }

    private ProductReadModel? FindLabel(SqliteConnection conn, string barcode)
    {
        using var cmd = conn.CreateCommand();
        if (household is null)
        {
            cmd.CommandText = AnyLabelSql;
        }
        else
        {
            cmd.CommandText = OwnLabelSql;
            _ = cmd.Parameters.AddWithValue("$household", household);
        }

        _ = cmd.Parameters.AddWithValue("$barcode", barcode);

        using var reader = cmd.ExecuteReader();
        return !reader.Read() ? null : Read(
            reader, sourceModified: null, ParseDate(reader.GetString(11)) ?? DateTimeOffset.MinValue, fromLabel: true);
    }

    private static ProductReadModel Read(
        SqliteDataReader reader, DateTimeOffset? sourceModified, DateTimeOffset fetchedAt, bool fromLabel)
    {
        int? flagsVersion = reader.IsDBNull(10) ? null : reader.GetInt32(10);
        return new(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            ParseState(reader.GetString(4)),
            ReadLines(reader.GetString(5)),
            SqliteRecipeQuery.DeserializeFlags(reader.GetString(6), flagsVersion),
            ReadStrings(reader.GetString(7)),
            SqliteRecipeQuery.WithOpenGrain(ReadStrings(reader.GetString(8)), flagsVersion),
            reader.GetInt32(9) != 0,
            sourceModified,
            fetchedAt,
            fromLabel);
    }

    /// <summary>The contract's state words; anything unexpected counts as "no list" (never Green).</summary>
    internal static ProductState ParseState(string state) => state switch
    {
        "ok" => ProductState.Ok,
        "other-language" => ProductState.OtherLanguage,
        "not-found" => ProductState.NotFound,
        _ => ProductState.NoIngredients,
    };

    private static bool HasTable(SqliteConnection conn, string table)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = $table";
        _ = cmd.Parameters.AddWithValue("$table", table);
        return cmd.ExecuteScalar() is not null;
    }

    private static DateTimeOffset? ParseDate(string value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date) ? date : null;

    private static string[] ReadStrings(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<string[]>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static ProductLabelLine[] ReadLines(string json)
    {
        try
        {
            var raw = JsonSerializer.Deserialize<LineJson[]>(json, JsonOptions) ?? [];
            return [.. raw.Select(l => new ProductLabelLine(l.Raw ?? "", l.CanonicalName ?? "", l.Nested))];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private sealed class LineJson
    {
        [JsonPropertyName("raw")] public string? Raw { get; set; }
        [JsonPropertyName("canonical_name")] public string? CanonicalName { get; set; }
        [JsonPropertyName("nested")] public bool Nested { get; set; }
    }
}
