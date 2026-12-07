using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>
/// Runtime path: reads recipes from SQLite via pre-computed fields.
/// No scoring, no writing, no network — deterministic.
/// Filters via the ix_recipes_verdict index (iteration-1.md §6.1, §7).
/// </summary>
public sealed partial class SqliteRecipeQuery(string connectionString) : IRecipeQuery
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // -----------------------------------------------------------------------
    // IRecipeQuery
    // -----------------------------------------------------------------------

    /// <inheritdoc />
    public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var language = filter.Language ?? ContentLanguage.Original;
        if (filter.Audience is not null)
        {
            return Localize(QueryForAudience(filter, filter.Audience), language);
        }

        using var conn = OpenConnection();

        var (sql, parameters) = BuildListQuery(filter, FlagsVersionExpression(conn), ListExtrasColumns(conn));
        using var cmd = conn.CreateCommand();
        // sql is built from enum/bool values only — no user-supplied strings
#pragma warning disable CA2100
        cmd.CommandText = sql;
#pragma warning restore CA2100
        foreach (var (name, value) in parameters)
        {
            _ = cmd.Parameters.AddWithValue(name, value);
        }

        var results = new List<RecipeListItem>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            var title = reader.GetString(1);
            var sourceUrl = reader.GetString(2);
            var verdict = (Verdict)reader.GetInt32(3);
            var hasUnfixableCore = reader.GetInt32(4) != 0;
            var flagsJson = reader.GetString(5);
            var legacy = IsLegacy(reader, 6);
            var imagePath = reader.IsDBNull(7) ? null : reader.GetString(7);
            var totalTime = ReadTotalTime(reader, 8);
            var (ingredientNames, canonicalNames) = ReadIngredientNames(reader, 11);
            var tags = ReadTags(reader, 12);
            var addedAt = reader.IsDBNull(13) ? null : reader.GetString(13);

            // flags_json holds every candidate; the stored verdict is for the default profile,
            // so the summary is filtered for the default profile too.
            var flagSummary = ExtractFlagSummary(flagsJson, language);
            results.Add(new RecipeListItem(
                id, title, sourceUrl, verdict, hasUnfixableCore, flagSummary, legacy, imagePath, totalTime, ingredientNames,
                tags, addedAt, legacy ? null : ContainedTraits(DeserializeFlags(flagsJson)), canonicalNames));
        }

        return Localize(results, language);
    }

    /// <summary>Translated titles (where stored) and the list re-sorted by them.</summary>
    private List<RecipeListItem> Localize(List<RecipeListItem> items, ContentLanguage language)
    {
        if (language.IsOriginal)
        {
            return items;
        }

        using var conn = OpenConnection();
        var titles = RecipeTranslations.ReadTitles(conn, language);
        // Search finds a recipe by its translated and its original words alike.
        var terms = RecipeTranslations.ReadSearchTerms(conn, language);
        return [.. items
            .Select(r => r with
            {
                Title = titles.GetValueOrDefault(r.Id) ?? language.Spell(r.Title),
                Ingredients = [.. r.Ingredients ?? [], r.Title, .. terms.GetValueOrDefault(r.Id)?.Titles ?? [],
                    .. terms.GetValueOrDefault(r.Id)?.Items ?? []],
                TranslatedNames = terms.GetValueOrDefault(r.Id)?.Items,
            })
            .OrderBy(r => r.Verdict)
            .ThenBy(r => r.Title, StringComparer.CurrentCulture)];
    }

    /// <inheritdoc />
    public RecipeDetail? GetById(string id, ContentLanguage? language = null)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        // FlagsVersionExpression returns a fixed column name or literal — no user input.
#pragma warning disable CA2100
        cmd.CommandText = $"""
            SELECT id, title, source_url, verdict, has_unfixable_core,
                   ingredients_json, flags_json, instructions_json,
                   prep_time_minutes, cook_time_minutes, rest_time_minutes, total_time_minutes,
                   image_path, {FlagsVersionExpression(conn)}, {ColumnOrNull(conn, "tags_json")},
                   {ColumnOrNull(conn, "origin")}, {ColumnOrNull(conn, "servings")}
            FROM   recipes
            WHERE  id = @id
            """;
#pragma warning restore CA2100
        _ = cmd.Parameters.AddWithValue("@id", id);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var recipeId = reader.GetString(0);
        var title = reader.GetString(1);
        var sourceUrl = reader.GetString(2);
        var verdict = (Verdict)reader.GetInt32(3);
        var hasUnfixableCore = reader.GetInt32(4) != 0;
        var ingredientsJson = reader.GetString(5);
        var flagsJson = reader.GetString(6);
        // instructions_json was added via migration — column may be NULL on very old rows.
        var instructionsJson = reader.IsDBNull(7) ? "[]" : reader.GetString(7);
        // Time columns are nullable (migration; older rows / sources without times).
        int? prepTime = reader.IsDBNull(8) ? null : reader.GetInt32(8);
        int? cookTime = reader.IsDBNull(9) ? null : reader.GetInt32(9);
        int? restTime = reader.IsDBNull(10) ? null : reader.GetInt32(10);
        int? totalTime = reader.IsDBNull(11) ? null : reader.GetInt32(11);
        // image_path is nullable (migration; recipes without a downloaded image).
        var imagePath = reader.IsDBNull(12) ? null : reader.GetString(12);
        var legacy = IsLegacy(reader, 13);
        var tags = ReadTags(reader, 14);
        var origin = reader.IsDBNull(15) ? null : reader.GetString(15);
        int? servings = reader.IsDBNull(16) ? null : reader.GetInt32(16);

        var ingredients = DeserializeIngredients(ingredientsJson);
        var flags = DeserializeFlags(flagsJson);
        var instructions = DeserializeInstructions(instructionsJson);

        var detail = new RecipeDetail(
            recipeId, title, sourceUrl, verdict, hasUnfixableCore, ingredients, flags, instructions,
            prepTime, cookTime, restTime, totalTime, imagePath, legacy, Tags: tags, Origin: origin, Servings: servings);
        reader.Close();

        var chosen = language ?? ContentLanguage.Original;
        return chosen.IsOriginal
            ? detail
            : RecipeTranslations.Apply(detail, RecipeTranslations.Read(conn, recipeId, chosen), chosen);
    }

    /// <summary>
    /// Per-person path: loads verdict-relevant columns of all recipes and evaluates the
    /// persisted flags with <see cref="VerdictRule"/> — a cheap comparison, no scoring.
    /// Filtering/sorting then happens in memory (the stored verdict index only fits Default).
    /// </summary>
    private List<RecipeListItem> QueryForAudience(RecipeFilter filter, IReadOnlyList<IntoleranceSettings> audience)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
#pragma warning disable CA2100 // fixed column name or literal — no user input
        cmd.CommandText = $"""
            SELECT id, title, source_url, flags_json, {FlagsVersionExpression(conn)}, image_path,
                   {ListExtrasColumns(conn)}
            FROM   recipes
            """;
#pragma warning restore CA2100

        var results = new List<RecipeListItem>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var flags = DeserializeFlags(reader.GetString(3));
            var ingredients = reader.IsDBNull(9) ? [] : DeserializeIngredients(reader.GetString(9));
            var (verdict, unfixable, relevant) = RecipeEvaluation.Evaluate(flags, ingredients, audience);

            if ((filter.HideRed && verdict == Verdict.Red)
                || (filter.OnlyVerdict.HasValue && verdict != filter.OnlyVerdict.Value)
                || (filter.OnlyWithoutUnfixableCore == true && unfixable))
            {
                continue;
            }

            var summary = relevant
                .Where(f => !string.IsNullOrWhiteSpace(f.DisplayName))
                .Select(f => RecipeTranslations.Localize(f, filter.Language ?? ContentLanguage.Original).DisplayName)
                .ToList();
            var (ingredientNames, canonicalNames) = IngredientNames(ingredients);
            results.Add(new RecipeListItem(
                reader.GetString(0), reader.GetString(1), reader.GetString(2), verdict, unfixable, summary,
                IsLegacy(reader, 4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                ReadTotalTime(reader, 6),
                ingredientNames,
                ReadTags(reader, 10),
                reader.IsDBNull(11) ? null : reader.GetString(11),
                IsLegacy(reader, 4) ? null : ContainedTraits(flags),
                canonicalNames));
        }

        return [.. results
            .OrderBy(r => r.Verdict)
            .ThenBy(r => r.Title, StringComparer.Ordinal)];
    }

    // -----------------------------------------------------------------------
    // Helpers — query building
    // -----------------------------------------------------------------------

    /// <summary>Everything the recipe contains as written, before any substitution (diet filter).</summary>
    private static FoodTraits ContainedTraits(IEnumerable<FlaggedIngredientDto> flags) =>
        flags.Aggregate(FoodTraits.None, (all, f) => all | RecipeEvaluation.ParseTraits(f.Contains));

    /// <summary>Current flags format written by ingest (see RecipeOutputDto.CurrentFlagsVersion).</summary>
    private const int CurrentFlagsVersion = 4;

    /// <summary>
    /// "flags_version" when the column exists, otherwise "NULL" (DB not yet migrated by ingest).
    /// </summary>
    private static string FlagsVersionExpression(SqliteConnection conn) => ColumnOrNull(conn, "flags_version");

    /// <summary>The column name when ingest has migrated the table already, otherwise "NULL".</summary>
    private static string ColumnOrNull(SqliteConnection conn, string column) =>
        HasColumn(conn, column) ? column : "NULL";

    private static bool HasColumn(SqliteConnection conn, string column)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('recipes') WHERE name = @name";
        _ = cmd.Parameters.AddWithValue("@name", column);
        return Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    /// <summary>
    /// Columns the list needs for search, filters and sorting (fixed order, see readers below):
    /// total, prep, cook time, ingredients, tags, first ingest time (fallback: last ingest).
    /// </summary>
    private static string ListExtrasColumns(SqliteConnection conn) =>
        "total_time_minutes, prep_time_minutes, cook_time_minutes, ingredients_json, "
        + ColumnOrNull(conn, "tags_json") + ", "
        + (HasColumn(conn, "first_ingested_at") ? "COALESCE(first_ingested_at, ingested_at)" : "ingested_at");

    /// <summary>Stored total time, else preparation + cooking when either is known (3 columns from <paramref name="ordinal"/>).</summary>
    private static int? ReadTotalTime(SqliteDataReader reader, int ordinal)
    {
        if (!reader.IsDBNull(ordinal))
        {
            return reader.GetInt32(ordinal);
        }

        int? prep = reader.IsDBNull(ordinal + 1) ? null : reader.GetInt32(ordinal + 1);
        int? cook = reader.IsDBNull(ordinal + 2) ? null : reader.GetInt32(ordinal + 2);
        return prep is null && cook is null ? null : (prep ?? 0) + (cook ?? 0);
    }

    /// <summary>
    /// Ingredient names for search (canonical name, else the raw line) and the canonical names
    /// alone, for tastes.
    /// </summary>
    private static (string[] Search, string[] Canonical) ReadIngredientNames(SqliteDataReader reader, int ordinal) =>
        IngredientNames(reader.IsDBNull(ordinal) ? [] : DeserializeIngredients(reader.GetString(ordinal)));

    private static (string[] Search, string[] Canonical) IngredientNames(RecipeIngredientDto[] ingredients) => (
        [.. ingredients
            .Select(i => string.IsNullOrWhiteSpace(i.CanonicalName) ? i.RawText : i.CanonicalName)
            .Where(n => !string.IsNullOrWhiteSpace(n))],
        [.. ingredients.Select(i => i.CanonicalName ?? "").Where(n => !string.IsNullOrWhiteSpace(n))]);

    private static bool IsLegacy(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) || reader.GetInt32(ordinal) < CurrentFlagsVersion;

    private static (string Sql, List<(string Name, object Value)> Params) BuildListQuery(
        RecipeFilter filter,
        string flagsVersionExpression,
        string extrasColumns)
    {
        var conditions = new List<string>();
        var parameters = new List<(string, object)>();

        if (filter.HideRed)
        {
            // verdict < 2 uses the ix_recipes_verdict index
            conditions.Add("verdict < 2");
        }

        if (filter.OnlyVerdict.HasValue)
        {
            conditions.Add("verdict = @verdict");
            parameters.Add(("@verdict", (int)filter.OnlyVerdict.Value));
        }

        if (filter.OnlyWithoutUnfixableCore == true)
        {
            conditions.Add("has_unfixable_core = 0");
        }

        var where = conditions.Count > 0
            ? "WHERE " + string.Join(" AND ", conditions)
            : string.Empty;

        var sql = $"""
            SELECT id, title, source_url, verdict, has_unfixable_core, flags_json, {flagsVersionExpression}, image_path,
                   {extrasColumns}
            FROM   recipes
            {where}
            ORDER  BY verdict, title
            """;

        return (sql, parameters);
    }

    private SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(connectionString);
        conn.Open();
        return conn;
    }
}
