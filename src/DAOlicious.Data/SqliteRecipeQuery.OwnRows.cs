using DAOlicious.Domain;
using Microsoft.Data.Sqlite;
using static DAOlicious.Data.RecipeListFacts;

namespace DAOlicious.Data;

/// <summary>
/// The list with the household's own versions (docs/features/our-version.md point 4):
/// a recipe the household keeps its own text of shows our title and the verdict of our version's
/// stored flags, evaluated for the party like any row; search, tastes, diets and the week plan's
/// variety follow our lines. Only the request household's <c>own:&lt;id&gt;</c> rows are read
/// (household one without a household, as <see cref="Variants"/>). Reads stored rows only (ADR 0001).
/// </summary>
public sealed partial class SqliteRecipeQuery
{
    /// <summary><paramref name="rows"/> with our version on top where the household keeps one, re-sorted when any.</summary>
    private IReadOnlyList<ListRow> WithOwnVersions(SqliteConnection conn, IReadOnlyList<ListRow> rows)
    {
        var own = OwnVersionRows(conn, household ?? RecipeHouseholds.Home);
        if (own.Count == 0)
        {
            return rows;
        }

        // Same order as the stored rows (ORDER BY verdict, title; SQLite compares titles bytewise).
        return [.. rows
            .Select(r => own.TryGetValue(r.Id, out var mine) ? WithOwn(r, mine.Own, mine.NutritionJson) : r)
            .OrderBy(r => r.StoredVerdict)
            .ThenBy(r => r.Title, StringComparer.Ordinal)];
    }

    /// <summary>The household's own versions by recipe id, with their raw values for the scores.</summary>
    private static Dictionary<string, (StoredVariant Own, string? NutritionJson)> OwnVersionRows(SqliteConnection conn, string household)
    {
        var result = new Dictionary<string, (StoredVariant, string?)>(StringComparer.Ordinal);
        if (!VariantsTableExists(conn))
        {
            return result;
        }

        using var cmd = conn.CreateCommand();
#pragma warning disable CA2100 // fixed column names or literals — no user input
        cmd.CommandText = $"""
            SELECT {VariantColumns(conn)}, recipe_id
            FROM   {VariantsTable}
            WHERE  base = @own AND concerns = ''
            """;
#pragma warning restore CA2100
        _ = cmd.Parameters.AddWithValue("@own", StoredVariant.OwnBase(household));
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result[reader.GetString(17)] = (ReadVariant(reader), reader.IsDBNull(16) ? null : reader.GetString(16));
        }

        return result;
    }

    /// <summary>A list row with our version's title, lines, flags, times and values.</summary>
    private static ListRow WithOwn(ListRow row, StoredVariant own, string? nutritionJson)
    {
        RecipeIngredientDto[] lines = [.. own.Ingredients.Select(l => l.Line)];
        var (search, canonical) = NamesOf(lines);
        int? prepAndCook = own.PrepTimeMinutes is null && own.CookTimeMinutes is null
            ? null
            : (own.PrepTimeMinutes ?? 0) + (own.CookTimeMinutes ?? 0);
        return row with
        {
            Title = own.Title ?? row.Title,
            StoredVerdict = own.Verdict,
            StoredUnfixableCore = own.Verdict == Verdict.Red,
            Flags = own.Flags,
            Ingredients = lines,
            DefaultRelevant = RecipeEvaluation.Evaluate(own.Flags, [IntoleranceSettings.Default]).Flags,
            DefaultUncertain = own.Verdict == Verdict.Yellow && RecipeEvaluation.Evaluate(own.Flags, [IntoleranceSettings.Default]).Uncertain,
            Legacy = own.HasLegacyFlags,
            TotalTime = own.TotalTimeMinutes ?? prepAndCook ?? row.TotalTime,
            SearchNames = search,
            CanonicalNames = canonical,
            Traits = own.HasLegacyFlags ? null : ContainedTraits(own.Flags),
            MainNames = MainNames(lines),
            // Scores index the flags they were computed with: only our version's own values fit.
            Scores = RecipeScores.Parse(nutritionJson),
            Season = OwnVersions.SameLines(own, row.Ingredients.Length) ? row.Season : null,
            HasOwnTitle = own.Title is not null,
        };
    }
}
