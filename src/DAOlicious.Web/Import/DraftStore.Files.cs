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
    private const string GoneSuffix = ".gone";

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

    private bool WriteDraftJson(string id, JsonObject json) =>
        WriteWhole(DraftFileOf(id), json.ToJsonString(Indented));

    /// <summary>
    /// Writes beside the file and moves the result over it: readers see the old or the new text,
    /// never a part. False when the draft was deleted meanwhile and there is nothing to write to.
    /// </summary>
    private static bool WriteWhole(string path, string text) => WriteWhole(path, part => File.WriteAllText(part, text));

    private static bool WriteWhole(string path, Action<string> write)
    {
        var part = $"{path}.{Guid.NewGuid():N}.part";
        try
        {
            write(part);
            File.Move(part, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
        finally
        {
            // Still there only when the write failed, for example on a full volume.
            DeleteFile(part);
        }
    }

    /// <summary>
    /// Moves the folder away before deleting it: a file another request writes at this moment
    /// would keep the folder from being removed, and the draft has to be gone at once.
    /// <see cref="RemoveExpired"/> takes what a crash leaves behind.
    /// </summary>
    private static void DeleteFolder(string folder)
    {
        try
        {
            if (!folder.EndsWith(GoneSuffix, StringComparison.Ordinal))
            {
                var gone = $"{folder}.{Guid.NewGuid():N}{GoneSuffix}";
                Directory.Move(folder, gone);
                folder = gone;
            }

            Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // Another request was faster.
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
