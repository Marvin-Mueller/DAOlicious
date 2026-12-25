using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Profiles;

/// <summary>
/// A small JSON array file with a write-time cache, atomic writes and a backup of
/// unreadable content. Shared by the user-configuration stores (people, groups).
/// Not thread-safe on its own: callers serialise access with their own lock. A save that
/// changes the content raises <paramref name="stamp"/>, the household's change signal.
/// </summary>
internal sealed class JsonListFile<T>(string filePath, HouseholdStamp? stamp = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        // Enums by name ("Vegetarian", "Gluten, Egg"): readable and stable when values are added.
        // Numbers from older files are still read.
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Cache keyed by the file's last write time (avoids re-parsing on every render).</summary>
    private DateTime _cachedStamp = DateTime.MinValue;
    private List<T>? _cached;
    private bool _loaded;

    /// <summary>Path of the JSON file.</summary>
    public string FilePath { get; } = filePath;

    /// <summary>
    /// Reads the list, keeping only items accepted by <paramref name="isValid"/>.
    /// Returns null when the file is missing, empty or unreadable (unreadable files are
    /// kept as <c>.defekt</c> so a later save cannot silently destroy edited data).
    /// </summary>
    public List<T>? Load(Func<T, bool> isValid)
    {
        var stamp = File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath) : DateTime.MinValue;
        if (!_loaded || stamp != _cachedStamp)
        {
            _cached = Read(isValid);
            _cachedStamp = stamp;
            _loaded = true;
        }

        return _cached;
    }

    /// <summary>Writes the list atomically (write-then-move) and updates the cache.</summary>
    /// <param name="items">The new content.</param>
    /// <param name="quiet">True for a note that changes nothing on any open page: no change signal.</param>
    public void Save(List<T> items, bool quiet = false)
    {
        var dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir))
        {
            _ = Directory.CreateDirectory(dir);
        }

        var text = JsonSerializer.Serialize(items, JsonOptions);
        // A save of the same content must not make every open page refresh.
        var changed = !quiet && stamp is not null && !(File.Exists(FilePath) && File.ReadAllText(FilePath) == text);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, text);
        File.Move(tmp, FilePath, overwrite: true);
        _cached = items;
        _loaded = true;
        _cachedStamp = File.GetLastWriteTimeUtc(FilePath);
        if (changed)
        {
            stamp!.Bump();
        }
    }

    private List<T>? Read(Func<T, bool> isValid)
    {
        if (!File.Exists(FilePath))
        {
            return null;
        }

        try
        {
            var loaded = JsonSerializer.Deserialize<List<T>>(File.ReadAllText(FilePath), JsonOptions);
            var valid = loaded?.Where(item => item is not null && isValid(item)).ToList();
            return valid is { Count: > 0 } ? valid : null;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or IOException)
        {
            System.Diagnostics.Debug.WriteLine($"[DAOlicious] {Path.GetFileName(FilePath)} unreadable: {ex.Message}");
            TryBackup();
            return null;
        }
    }

    private void TryBackup()
    {
        try
        {
            File.Copy(FilePath, FilePath + ".defekt", overwrite: false);
        }
        catch (IOException)
        {
            // Backup already exists or file vanished — nothing else to do.
        }
    }
}
