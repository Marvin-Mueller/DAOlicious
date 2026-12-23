using DAOlicious.Data;

namespace DAOlicious.App.Core;

/// <summary>
/// The recipe pictures and profile photos on the device. A picture is loaded when a page first shows it and stays from
/// then on, so it also shows without a connection. Pages ask <see cref="Shown"/> first: while a
/// picture is not here and cannot come, they show what they show for a recipe without one.
/// </summary>
public sealed class DevicePhotos
{
    /// <summary>
    /// How long a picture counts as current. Fetching a recipe again replaces its picture under the
    /// same name, which nothing tells the device.
    /// </summary>
    internal static readonly TimeSpan Fresh = TimeSpan.FromDays(30);

    private const string PersonPrefix = "person-";

    private readonly string _folder;
    private readonly AppApiClient _api;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private readonly HashSet<string> _kept;
    private readonly HashSet<string> _missing = [with(StringComparer.Ordinal)];
    private bool _unreachable;

    /// <summary>Counts what <see cref="Clear"/> ended, so a picture on its way for the last account is not kept for the next.</summary>
    private int _household;

    internal DevicePhotos(string folder, AppApiClient api, TimeProvider time)
    {
        (_folder, _api, _time) = (folder, api, time);
        _ = Directory.CreateDirectory(folder);
        _kept = Directory.EnumerateFiles(folder).Select(file => Path.GetFileName(file)).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Raised on any thread when pictures that were offered turned out not to come.</summary>
    internal event EventHandler? Changed;

    /// <summary>The picture's media type by its name; null when the path is no recipe picture.</summary>
    /// <param name="path">A web path.</param>
    public static string? TypeOf(string path) =>
        RecipePhotoPaths.Parse(path) is not var (_, name) ? null : Path.GetExtension(name) switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            _ => "image/jpeg",
        };

    /// <summary>The path when the picture is here or can be loaded, else null.</summary>
    /// <param name="path">The web path the recipe names, or null.</param>
    public string? Shown(string? path)
    {
        if (FileOf(path) is not { } file)
        {
            return null;
        }

        lock (_gate)
        {
            return _kept.Contains(file) || (!_unreachable && !_missing.Contains(file)) ? path : null;
        }
    }

    /// <summary>The picture, from the device or else from the server; null when neither has it.</summary>
    /// <param name="path">Its web path.</param>
    /// <param name="cancel">Ends the loading.</param>
    public async Task<Stream?> OpenAsync(string path, CancellationToken cancel = default)
    {
        if (FileOf(path) is not { } file)
        {
            return null;
        }

        var kept = Read(file, out var current);
        if (kept is not null && (current || Unreachable))
        {
            return kept;
        }

        int household;
        lock (_gate)
        {
            household = _household;
        }

        try
        {
            if (await _api.WithFixedToken().PhotoAsync(path, cancel).ConfigureAwait(false) is { } loaded)
            {
                Keep(file, loaded, household);
                return new MemoryStream(loaded, writable: false);
            }

            Report(() => _missing.Add(file));
        }
        catch (AppApiException)
        {
            Report(() => !_unreachable && (_unreachable = true));
        }

        return kept;
    }

    /// <summary>The server answers again: what could not be loaded is offered once more.</summary>
    internal void TryAgain()
    {
        lock (_gate)
        {
            _unreachable = false;
        }
    }

    /// <summary>Deletes the pictures no recipe and no person shows any more.</summary>
    /// <param name="paths">The web paths of those still shown.</param>
    internal void KeepOnly(IEnumerable<string?> paths)
    {
        var used = paths.Select(FileOf).OfType<string>().ToHashSet(StringComparer.Ordinal);
        lock (_gate)
        {
            _missing.Clear();
            Delete([.. _kept.Where(file => !used.Contains(file))]);
        }
    }

    /// <summary>Deletes the profile photos no person has any more; recipe pictures stay.</summary>
    /// <param name="paths">The web paths of those still shown.</param>
    internal void KeepOnlyPeople(IEnumerable<string?> paths)
    {
        var used = paths.Select(FileOf).OfType<string>().ToHashSet(StringComparer.Ordinal);
        lock (_gate)
        {
            Delete([.. _kept.Where(file => file.StartsWith(PersonPrefix, StringComparison.Ordinal) && !used.Contains(file))]);
        }
    }

    /// <summary>Deletes all of them.</summary>
    internal void Clear()
    {
        lock (_gate)
        {
            _household++;
            _unreachable = false;
            _missing.Clear();
            Delete([.. _kept]);
        }
    }

    private bool Unreachable
    {
        get
        {
            lock (_gate)
            {
                return _unreachable;
            }
        }
    }

    /// <summary>Its name on the device; every kind lies in one folder. Null when the path is no picture.</summary>
    private static string? FileOf(string? path) => RecipePhotoPaths.Parse(path) switch
    {
        (RecipePhotoPaths.Own, var name) => "own-" + name,
        (RecipePhotoPaths.Person, var name) => PersonPrefix + name,
        (_, var name) => "source-" + name,
        null => null,
    };

    private MemoryStream? Read(string file, out bool current)
    {
        current = false;
        lock (_gate)
        {
            if (!_kept.Contains(file))
            {
                return null;
            }

            try
            {
                var path = Path.Combine(_folder, file);
                current = _time.GetUtcNow() - File.GetLastWriteTimeUtc(path) < Fresh;
                return new MemoryStream(File.ReadAllBytes(path), writable: false);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _ = _kept.Remove(file);
                return null;
            }
        }
    }

    private void Keep(string file, byte[] photo, int household)
    {
        lock (_gate)
        {
            if (household != _household)
            {
                return;
            }

            try
            {
                var path = Path.Combine(_folder, file);
                File.WriteAllBytes(path, photo);
                File.SetLastWriteTimeUtc(path, _time.GetUtcNow().UtcDateTime);
                _ = _kept.Add(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A full disk: the picture shows now and is loaded again next time. Half a file must not stay.
                Delete([file]);
            }
        }
    }

    private void Delete(IReadOnlyList<string> files)
    {
        foreach (var file in files)
        {
            _ = _kept.Remove(file);
            try
            {
                File.Delete(Path.Combine(_folder, file));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Found again at the next start, and deleted with the next recipes.
            }
        }
    }

    private void Report(Func<bool> change)
    {
        bool changed;
        lock (_gate)
        {
            changed = change();
        }

        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
