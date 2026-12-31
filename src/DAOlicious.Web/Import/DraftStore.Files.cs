using System.Text.Json;
using System.Text.Json.Nodes;

namespace DAOlicious.Web.Import;

/// <summary>
/// Two requests can work on one draft at the same moment: a second tap, a second device, a
/// page still loading while "Discard" arrives. So no reader sees a half-written file, and a
/// draft deleted in between is simply gone instead of an error.
/// </summary>
public sealed partial class DraftStore
{
    private JsonObject? ReadDraftJson(string id)
    {
        try
        {
            return IsValidId(id) && File.Exists(DraftFileOf(id))
                ? JsonNode.Parse(File.ReadAllText(DraftFileOf(id))) as JsonObject
                : null;
        }
        catch (Exception ex) when (ex is JsonException or FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private void WriteDraftJson(string id, JsonObject json) =>
        WriteWhole(DraftFileOf(id), json.ToJsonString(Indented));

    /// <summary>Writes beside the file and moves the result over it: readers see the old or the new text, never a part.</summary>
    private static void WriteWhole(string path, string text)
    {
        var part = $"{path}.{Guid.NewGuid():N}.part";
        try
        {
            File.WriteAllText(part, text);
            File.Move(part, path, overwrite: true);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // The draft was deleted meanwhile: nothing is left to write to.
        }
    }

    private static void DeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (DirectoryNotFoundException)
        {
            // The whole draft is gone already.
        }
    }

    private static string? ReadText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }
}
