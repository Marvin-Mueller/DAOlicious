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

    [GeneratedRegex("^#[0-9a-f]{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex HexColour();
}
