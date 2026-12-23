using System.Text.Json;

namespace DAOlicious.Web.Operations;

/// <summary>
/// A small JSON file of monitoring numbers on the data volume. Reading and writing never
/// throw: monitoring must not take the app down, and lost numbers only start again.
/// </summary>
internal static class OpsJsonFile
{
    /// <summary>The stored value, or null when the file is missing, broken or not readable.</summary>
    public static T? Read<T>(string filePath, JsonSerializerOptions options)
        where T : class
    {
        try
        {
            return File.Exists(filePath) ? JsonSerializer.Deserialize<T>(File.ReadAllText(filePath), options) : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Replaces the file in one step; false when the disk is full or read-only.</summary>
    public static bool Write<T>(string filePath, T value, JsonSerializerOptions options)
    {
        try
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
            var temp = filePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(value, options));
            File.Move(temp, filePath, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
