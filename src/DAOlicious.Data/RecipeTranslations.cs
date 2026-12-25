using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>One translated ingredient line: the full line and what to buy.</summary>
public sealed record TranslatedLine(string Text, string Item);

/// <summary>Stored translation of a recipe's own text (table recipe_translations, written by ingest).</summary>
public sealed record RecipeTranslation(
    string Title,
    IReadOnlyList<TranslatedLine> Ingredients,
    IReadOnlyList<string> Instructions);

/// <summary>
/// Runtime side of content translation: reads what ingest stored and swaps it in.
/// Pure picking, no network, no lookups in the knowledge base.
/// </summary>
public static class RecipeTranslations
{
    private const string Table = "recipe_translations";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Translated titles by recipe id for the first language of the chain that has any.</summary>
    public static Dictionary<string, string> ReadTitles(SqliteConnection connection, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(language);

        var titles = new Dictionary<string, string>(StringComparer.Ordinal);
        if (language.Chain.Count == 0 || !TableExists(connection))
        {
            return titles;
        }

        // Later languages of the chain only fill gaps: iterate in reverse and let earlier ones win.
        foreach (var code in language.Chain.Reverse())
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT recipe_id, title FROM {Table} WHERE lang = @lang";
            _ = cmd.Parameters.AddWithValue("@lang", code);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                titles[reader.GetString(0)] = reader.GetString(1);
            }
        }

        return titles;
    }

    /// <summary>
    /// Search terms in the chosen language by recipe id: translated titles and the items of
    /// every translated ingredient line, for every language of the chain (ADR 0012). The items
    /// also serve tastes, so a dislike typed in that language is found.
    /// </summary>
    public static Dictionary<string, TranslatedTerms> ReadSearchTerms(SqliteConnection connection, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(language);

        var terms = new Dictionary<string, (List<string> Titles, List<string> Items)>(StringComparer.Ordinal);
        if (language.Chain.Count == 0 || !TableExists(connection))
        {
            return [with(StringComparer.Ordinal)];
        }

        foreach (var code in language.Chain)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT recipe_id, title, ingredients_json FROM {Table} WHERE lang = @lang";
            _ = cmd.Parameters.AddWithValue("@lang", code);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (!terms.TryGetValue(reader.GetString(0), out var found))
                {
                    found = ([], []);
                    terms[reader.GetString(0)] = found;
                }

                found.Titles.Add(reader.GetString(1));
                if (Parse(reader.GetString(1), reader.GetString(2), "[]") is { } parsed)
                {
                    found.Items.AddRange(parsed.Ingredients.Select(l => l.Item).Where(i => i.Length > 0));
                }
            }
        }

        return terms.ToDictionary(t => t.Key, t => new TranslatedTerms(t.Value.Titles, t.Value.Items), StringComparer.Ordinal);
    }

    /// <summary>The translated ingredient lines by recipe id, one list per stored language.</summary>
    public static ILookup<string, IReadOnlyList<TranslatedLine>> ReadLines(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        List<(string Id, IReadOnlyList<TranslatedLine> Lines)> found = [];
        if (TableExists(connection))
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT recipe_id, ingredients_json FROM {Table}";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (Parse("", reader.GetString(1), "[]") is { } parsed)
                {
                    found.Add((reader.GetString(0), parsed.Ingredients));
                }
            }
        }

        return found.ToLookup(f => f.Id, f => f.Lines, StringComparer.Ordinal);
    }

    /// <summary>The stored translation of one recipe along the chain, or null.</summary>
    public static RecipeTranslation? Read(SqliteConnection connection, string recipeId, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(language);

        if (language.Chain.Count == 0 || !TableExists(connection))
        {
            return null;
        }

        foreach (var code in language.Chain)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT title, ingredients_json, instructions_json FROM {Table} WHERE recipe_id = @id AND lang = @lang";
            _ = cmd.Parameters.AddWithValue("@id", recipeId);
            _ = cmd.Parameters.AddWithValue("@lang", code);
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return Parse(reader.GetString(0), reader.GetString(1), reader.GetString(2));
            }
        }

        return null;
    }

    /// <summary>
    /// The recipe in the chosen language: stored translation of title, lines and steps where
    /// it fits the original line by line, knowledge-base names from the flags, German otherwise.
    /// </summary>
    public static RecipeDetail Apply(RecipeDetail recipe, RecipeTranslation? translation, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(language);

        if (language.IsOriginal)
        {
            return recipe;
        }

        var lines = translation?.Ingredients.Count == recipe.Ingredients.Count ? translation.Ingredients : null;
        var steps = translation?.Instructions.Count == recipe.Instructions.Count ? translation.Instructions : null;

        return recipe with
        {
            Title = translation?.Title ?? language.Spell(recipe.Title),
            Ingredients = [.. recipe.Ingredients.Select((line, i) => lines is null
                ? line with { RawText = language.Spell(line.RawText) }
                : line with { RawText = lines[i].Text, Item = lines[i].Item })],
            Instructions = steps ?? [.. recipe.Instructions.Select(language.Spell)],
            Flags = [.. recipe.Flags.Select(f => Localize(f, language))],
            Finds = recipe.Finds is { } finds ? [.. finds.Select(f => Localize(f, language))] : null,
            IsTranslated = translation is not null,
        };
    }

    /// <summary>Knowledge-base names of a flag in the chosen language.</summary>
    public static FlaggedIngredientDto Localize(FlaggedIngredientDto flag, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(language);

        return language.IsOriginal
            ? flag
            : flag with
            {
                DisplayName = language.Pick(flag.DisplayName, flag.DisplayNames),
                SuggestedSubstitution = flag.SuggestedSubstitution is { } sub ? Localize(sub, language) : null,
                Alternatives = flag.Alternatives is { } all ? [.. all.Select(a => Localize(a, language))] : null,
            };
    }

    private static IngredientFind Localize(IngredientFind find, ContentLanguage language) =>
        find with
        {
            What = language.Pick(find.What, find.WhatNames),
            Where = find.Where is { } where ? language.Pick(where, find.WhereNames) : null,
            Alternatives = [.. find.Alternatives.Select(a => Localize(a, language))],
        };

    private static SubstitutionDto Localize(SubstitutionDto sub, ContentLanguage language) =>
        sub with
        {
            GermanName = sub.GermanName ?? sub.ToDisplay,
            ToDisplay = language.Pick(sub.GermanName ?? sub.ToDisplay, sub.ToDisplayNames),
            Note = language.Pick(sub.Note, sub.NoteNames),
            Product = sub.Product is { } product ? language.Pick(product, sub.ProductNames) : null,
        };

    private static RecipeTranslation? Parse(string title, string ingredientsJson, string instructionsJson)
    {
        try
        {
            var lines = JsonSerializer.Deserialize<LineJson[]>(ingredientsJson, JsonOptions) ?? [];
            var steps = JsonSerializer.Deserialize<string[]>(instructionsJson, JsonOptions) ?? [];
            return new RecipeTranslation(
                title,
                [.. lines.Select(l => new TranslatedLine(l.Text ?? "", l.Item ?? l.Text ?? ""))],
                steps);
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DAOlicious] Error deserialising translation: {ex.Message}");
            return null;
        }
    }

    private static bool TableExists(SqliteConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '{Table}'";
        return Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    private sealed class LineJson
    {
        [JsonPropertyName("text")] public string? Text { get; set; }
        [JsonPropertyName("item")] public string? Item { get; set; }
    }
}

/// <summary>Translated titles and ingredient items of one recipe, along the language chain.</summary>
public sealed record TranslatedTerms(IReadOnlyList<string> Titles, IReadOnlyList<string> Items);
