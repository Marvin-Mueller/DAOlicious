using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>
/// Runtime path: reads recipes from SQLite via pre-computed fields.
/// No scoring, no writing, no network — deterministic.
/// The list reads and parses all rows once and keeps them until the file changes (Rows.cs).
/// With a <paramref name="household"/>, only the recipes that household has show (memberships,
/// <see cref="RecipeHouseholds"/>); without one, every row (a household's own DB, tools, tests).
/// </summary>
/// <param name="connectionString">The recipe DB.</param>
/// <param name="household">The household whose recipes to read, or null for all rows.</param>
public sealed partial class SqliteRecipeQuery(string connectionString, string? household = null) : IRecipeQuery
{
    /// <summary>The database file, for the change stamp of the cached list rows; null in memory.</summary>
    private readonly string? _databaseFile = DatabaseFile(connectionString);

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

        // Rows come sorted by stored verdict and title, so filtering keeps the order.
        List<RecipeListItem> results = [.. HouseholdRows()
            .Where(r => Matches(filter, r.StoredVerdict, r.StoredUnfixableCore))
            .Select(r => Item(r, r.StoredVerdict, r.StoredUnfixableCore, r.DefaultRelevant, language, r.Scores?.Default,
                Unchecked(r.DefaultUncertain, r.Flags, [IntoleranceSettings.Default], language)))];
        return Localize(results, language);
    }

    /// <summary>The traffic-light filters of the list (hide red, one colour, no unfixable core).</summary>
    private static bool Matches(RecipeFilter filter, Verdict verdict, bool unfixable) =>
        !(filter.HideRed && verdict == Verdict.Red)
        && (!filter.OnlyVerdict.HasValue || verdict == filter.OnlyVerdict.Value)
        && !(filter.OnlyWithoutUnfixableCore == true && unfixable);

    private static RecipeListItem Item(
        ListRow r, Verdict verdict, bool unfixable, IReadOnlyList<FlaggedIngredientDto> relevant, ContentLanguage language, RecipeScore? score,
        IReadOnlyList<string>? uncheckedNames) => new(
        r.Id, r.Title, r.SourceUrl, verdict, unfixable, Summary(relevant, language), r.Legacy, r.ImagePath, r.TotalTime, r.SearchNames,
        r.Tags, r.AddedAt, r.Traits, r.CanonicalNames, MainIngredients: r.MainNames, Score: score, Season: r.Season,
        Swaps: Swaps(relevant), Unchecked: uncheckedNames, Hot: r.Ingredients.Any(i => i.Hot));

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
        // Our version's own title is shown as the household wrote it (no translation).
        var ownTitles = HouseholdRows().Where(r => r.HasOwnTitle).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        return [.. items
            .Select(r => r with
            {
                Title = ownTitles.Contains(r.Id) ? r.Title : titles.GetValueOrDefault(r.Id) ?? language.Spell(r.Title),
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
        if (household is not null && !RecipeHouseholds.Sees(conn, household, id))
        {
            return null;
        }

        using var cmd = conn.CreateCommand();
        // FlagsVersionExpression returns a fixed column name or literal — no user input.
#pragma warning disable CA2100
        cmd.CommandText = $"""
            SELECT id, title, source_url, verdict, has_unfixable_core,
                   ingredients_json, flags_json, instructions_json,
                   prep_time_minutes, cook_time_minutes, rest_time_minutes, total_time_minutes,
                   image_path, {FlagsVersionExpression(conn)}, {ColumnOrNull(conn, "tags_json")},
                   {ColumnOrNull(conn, "origin")}, {ColumnOrNull(conn, "servings")},
                   {ColumnOrNull(conn, "nutrition_json")}, {ColumnOrNull(conn, "season_json")},
                   {ColumnOrNull(conn, "techniques_json")}, {ColumnOrNull(conn, "step_media_json")},
                   {ColumnOrNull(conn, "step_tags_json")}, {ColumnOrNull(conn, "source_hash")},
                   {ColumnOrNull(conn, "finds_json")}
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
        var nutrition = reader.IsDBNull(17) ? null : DeserializeNutrition(reader.GetString(17));
        var season = RecipeSeason.Parse(reader.IsDBNull(18) ? null : reader.GetString(18));
        var techniques = StepTechnique.Parse(reader.IsDBNull(19) ? null : reader.GetString(19));
        var stepTags = StepTags.Parse(reader.IsDBNull(21) ? null : reader.GetString(21));
        var sourceHash = reader.IsDBNull(22) ? null : reader.GetString(22);
        var finds = DeserializeFinds(reader.IsDBNull(23) ? null : reader.GetString(23));

        var ingredients = DeserializeIngredients(ingredientsJson);
        var flags = DeserializeFlags(flagsJson);
        var instructions = DeserializeInstructions(instructionsJson);
        var stepMedia = StepMedia.Parse(reader.IsDBNull(20) ? null : reader.GetString(20), instructions.Length);

        var detail = new RecipeDetail(
            recipeId, title, sourceUrl, verdict, hasUnfixableCore, ingredients, flags, instructions,
            prepTime, cookTime, restTime, totalTime, imagePath, legacy, Tags: tags, Origin: origin, Servings: servings,
            Nutrition: nutrition, Season: season, Techniques: techniques, StepMedia: stepMedia, StepTags: stepTags,
            SourceHash: sourceHash, Finds: finds);
        reader.Close();
        detail = WithHomemade(conn, detail) with { ImageTone = RecipeImageTones.Read(conn, imagePath) };

        var chosen = language ?? ContentLanguage.Original;
        return chosen.IsOriginal
            ? detail
            : RecipeTranslations.Apply(detail, RecipeTranslations.Read(conn, recipeId, chosen), chosen);
    }

    /// <summary>
    /// Per-person path: evaluates the persisted flags of every (cached, parsed) row with
    /// <see cref="VerdictRule"/> — a cheap comparison, no scoring. Filtering/sorting happens in
    /// memory (the stored verdict only fits Default).
    /// </summary>
    private List<RecipeListItem> QueryForAudience(RecipeFilter filter, IReadOnlyList<IntoleranceSettings> audience)
    {
        var language = filter.Language ?? ContentLanguage.Original;
        var results = new List<RecipeListItem>();
        foreach (var row in HouseholdRows())
        {
            var (verdict, unfixable, relevant, uncertain) = RecipeEvaluation.Evaluate(row.Flags, row.Ingredients, audience);
            if (Matches(filter, verdict, unfixable))
            {
                results.Add(Item(row, verdict, unfixable, relevant, language, row.Scores?.For(row.Flags, audience),
                    Unchecked(uncertain, row.Flags, audience, language)));
            }
        }

        return [.. results
            .OrderBy(r => r.Verdict)
            .ThenBy(r => r.Title, StringComparer.Ordinal)];
    }

    /// <summary>
    /// The cached rows the household has (all of them without a household), each with the
    /// household's own version on top where it keeps one (title, verdict and flags from
    /// our version, OwnRows.cs). The membership and variant tables live in the same file, so the
    /// result is kept as long as the cached rows are the same instance (unchanged file stamp,
    /// Rows.cs) and is read again with them.
    /// </summary>
    private IReadOnlyList<ListRow> HouseholdRows()
    {
        var rows = ListRows();
        if (Volatile.Read(ref _householdRows) is { } cached && ReferenceEquals(cached.All, rows))
        {
            return cached.Visible;
        }

        using var conn = OpenConnection();
        IReadOnlyList<ListRow> mine = rows;
        if (household is not null)
        {
            var visible = RecipeHouseholds.Visibility(conn, household);
            mine = [.. rows.Where(r => visible(r.Id))];
        }

        // Our version's text wins over the shared row's overlay (docs/features/our-version.md).
        mine = WithOwnVersions(conn, WithHomemade(conn, mine));
        Volatile.Write(ref _householdRows, new HouseholdSnapshot(rows, mine));
        return mine;
    }

    private HouseholdSnapshot? _householdRows;

    /// <summary>The household's rows, filtered from exactly the cached list <paramref name="All"/>.</summary>
    private sealed record HouseholdSnapshot(IReadOnlyList<ListRow> All, IReadOnlyList<ListRow> Visible);

    // -----------------------------------------------------------------------
    // Helpers — query building
    // -----------------------------------------------------------------------

    /// <summary>Everything the recipe contains as written, before any substitution (diet filter).</summary>
    private static FoodTraits ContainedTraits(IEnumerable<FlaggedIngredientDto> flags) =>
        flags.Aggregate(FoodTraits.None, (all, f) => all | RecipeEvaluation.ParseTraits(f.Contains));

    /// <summary>Current flags format written by ingest (contract, <see cref="RecipeDbSchema.FlagsVersion"/>).</summary>
    private const int CurrentFlagsVersion = RecipeDbSchema.FlagsVersion;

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
    private static (string[] Search, string[] Canonical) IngredientNames(RecipeIngredientDto[] ingredients) => (
        [.. ingredients
            .Select(i => string.IsNullOrWhiteSpace(i.CanonicalName) ? i.RawText : i.CanonicalName)
            .Where(n => !string.IsNullOrWhiteSpace(n))],
        [.. ingredients.Select(i => i.CanonicalName ?? "").Where(n => !string.IsNullOrWhiteSpace(n))]);

    private static bool IsLegacy(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) || reader.GetInt32(ordinal) < CurrentFlagsVersion;

    private SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(connectionString);
        conn.Open();
        return conn;
    }
}
