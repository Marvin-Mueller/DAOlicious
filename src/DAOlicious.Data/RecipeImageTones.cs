using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data;

/// <summary>
/// Read side of <c>recipe_image_tones</c> (data contract version 15, written only by the ingest,
/// <c>image_tones.py</c>): one calm colour per recipe photo, so the page can tint the photo's
/// place before the image is painted (docs/plans/look-and-feel.md, stage 49c).
/// </summary>
internal static partial class RecipeImageTones
{
    /// <summary>
    /// The stored colour of the photo at <paramref name="imagePath"/>; null without a photo, without
    /// the table (older file), before the ingest computed it, or when the stored value is not a
    /// plain <c>#rrggbb</c> (it ends up in a style attribute, so nothing else passes).
    /// </summary>
    public static string? Read(SqliteConnection connection, string? imagePath)
    {
        if (string.IsNullOrEmpty(imagePath))
        {
            return null;
        }

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'recipe_image_tones'";
        if (Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) == 0)
        {
            return null;
        }

        cmd.CommandText = "SELECT tone FROM recipe_image_tones WHERE image_path = @path";
        _ = cmd.Parameters.AddWithValue("@path", imagePath);
        return cmd.ExecuteScalar() is string tone && HexColour().IsMatch(tone) ? tone : null;
    }

    /// <summary>
    /// Every stored photo colour by image path (the recipe list's photo shelves, wish 49h), only
    /// plain <c>#rrggbb</c> values; empty without the table (older file).
    /// </summary>
    public static IReadOnlyDictionary<string, string> ReadAll(SqliteConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'recipe_image_tones'";
        if (Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) == 0)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        cmd.CommandText = "SELECT image_path, tone FROM recipe_image_tones WHERE tone IS NOT NULL";
        var tones = new Dictionary<string, string>(StringComparer.Ordinal);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (!reader.IsDBNull(0) && reader.GetValue(1) is string tone && HexColour().IsMatch(tone))
            {
                tones[reader.GetString(0)] = tone;
            }
        }

        return tones;
    }

    [GeneratedRegex("^#[0-9a-f]{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex HexColour();
}
