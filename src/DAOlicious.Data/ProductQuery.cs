using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>One stored product (ADR 0032): what the ingest read and rated from its label.</summary>
/// <param name="Barcode">GTIN, normalised to 13 or 14 digits.</param>
/// <param name="Name">Product name as Open Food Facts has it.</param>
/// <param name="Brand">Brand(s).</param>
/// <param name="Quantity">Package size as printed ("500 g").</param>
/// <param name="State">What the ingest could read.</param>
/// <param name="Lines">The label's lines in label order.</param>
/// <param name="Flags">Flags of the potentially problematic lines.</param>
/// <param name="Unknown">Canonical names the knowledge base does not know.</param>
/// <param name="Traces">Trait names of the "may contain" list.</param>
/// <param name="LactoseFree">True when a lactose-free claim was recognised.</param>
/// <param name="SourceModified">Last change at Open Food Facts; null when unknown.</param>
/// <param name="FetchedAt">When the ingest fetched it (for a label photo: when the checked list was saved).</param>
/// <param name="FromLabel">
/// True when the list comes from the household's own label photo, checked by a person, instead of
/// Open Food Facts (schema 13, ADR 0032 addendum 2026-12-09).
/// </param>
public sealed record ProductReadModel(
    string Barcode,
    string Name,
    string Brand,
    string Quantity,
    ProductState State,
    IReadOnlyList<ProductLabelLine> Lines,
    IReadOnlyList<FlaggedIngredientDto> Flags,
    IReadOnlyList<string> Unknown,
    IReadOnlyList<string> Traces,
    bool LactoseFree,
    DateTimeOffset? SourceModified,
    DateTimeOffset FetchedAt,
    bool FromLabel = false)
{
    /// <summary>The domain facts the answer is computed from.</summary>
    public ProductFacts Facts => new(
        State,
        Lines,
        [.. Flags.Select(RecipeEvaluation.ToDomain)],
        Unknown,
        RecipeEvaluation.ParseTraits(Traces));

    /// <summary>The date the shown data is from: the product's last change, else the fetch or save.</summary>
    public DateTimeOffset DataDate => FromLabel ? FetchedAt : SourceModified ?? FetchedAt;
}

/// <summary>Read side of the <c>products</c> table (written only by the ingest).</summary>
public interface IProductQuery
{
    /// <summary>The stored product for a normalised barcode, or null (not fetched yet, older DB).</summary>
    ProductReadModel? Find(string barcode);
}

/// <summary>Answer and "why" rows of a product for an audience: the pure rule plus the stored flags.</summary>
public static class ProductEvaluation
{
    /// <summary>The answer and the stored flags behind its problems, or behind a Yellow from small amounts (label order).</summary>
    public static (ProductAnswer Answer, IReadOnlyList<FlaggedIngredientDto> Reasons) Evaluate(
        ProductReadModel product, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentNullException.ThrowIfNull(audience);
        var answer = ProductAnswer.For(product.Facts, audience);
        IReadOnlyList<FlaggedIngredientDto> reasons = answer switch
        {
            { Problems.Count: > 0 } =>
                [.. product.Flags.Where(f => VerdictRule.IsProblematicForAny(RecipeEvaluation.ToDomain(f), audience))],
            { Lifted.Count: > 0 } =>
                [.. product.Flags.Where(f => VerdictRule.IsLiftedBySmallAmount(RecipeEvaluation.ToDomain(f), audience))],
            _ => [],
        };
        return (answer, reasons);
    }
}

/// <summary>SQLite implementation of <see cref="IProductQuery"/> over <c>recipes.db</c>.</summary>
public sealed class SqliteProductQuery(string connectionString) : IProductQuery
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <inheritdoc />
    public ProductReadModel? Find(string barcode)
    {
        ArgumentNullException.ThrowIfNull(barcode);
        using var conn = new SqliteConnection(connectionString);
        conn.Open();
        if (!HasProductsTable(conn))
        {
            return null;
        }

        using var cmd = conn.CreateCommand();
        // A file from before schema 13 has no source column: every row is from Open Food Facts.
        var source = HasSourceColumn(conn) ? "source" : "'off'";
        cmd.CommandText = $"""
            SELECT barcode, name, brand, quantity, state, lines_json, flags_json, unknown_json,
                   traces_json, lactose_free, source_modified, fetched_at, {source}
            FROM products WHERE barcode = $barcode
            """;
        _ = cmd.Parameters.AddWithValue("$barcode", barcode);
        using var reader = cmd.ExecuteReader();
        return !reader.Read() ? null : new ProductReadModel(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            ParseState(reader.GetString(4)),
            ReadLines(reader.GetString(5)),
            SqliteRecipeQuery.DeserializeFlags(reader.GetString(6)),
            ReadStrings(reader.GetString(7)),
            ReadStrings(reader.GetString(8)),
            reader.GetInt32(9) != 0,
            reader.IsDBNull(10) ? null : ParseDate(reader.GetString(10)),
            ParseDate(reader.GetString(11)) ?? DateTimeOffset.MinValue,
            !reader.IsDBNull(12) && reader.GetString(12) == LabelSource);
    }

    /// <summary>The <c>source</c> value of a row from the household's own label photo.</summary>
    internal const string LabelSource = "label";

    /// <summary>The contract's state words; anything unexpected counts as "no list" (never Green).</summary>
    internal static ProductState ParseState(string state) => state switch
    {
        "ok" => ProductState.Ok,
        "other-language" => ProductState.OtherLanguage,
        "not-found" => ProductState.NotFound,
        _ => ProductState.NoIngredients,
    };

    private static bool HasProductsTable(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'products'";
        return cmd.ExecuteScalar() is not null;
    }

    private static bool HasSourceColumn(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM pragma_table_info('products') WHERE name = 'source'";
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
