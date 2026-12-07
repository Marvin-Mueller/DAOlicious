using System.Text.RegularExpressions;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The household's own photos of a recipe (ADR 0012): files in <c>recipe-photos/</c> next to
/// the DB, named by a random id, referenced from <see cref="RecipeExtras.Photos"/>. The browser
/// shrinks photos before upload; the server only checks type (by content), size and limits,
/// so the volume (1 GB, Fly cost cap) cannot fill up.
/// </summary>
public sealed partial class RecipePhotoStore(string folder)
{
    /// <summary>Folder name next to the DB (also in the backup).</summary>
    public const string FolderName = "recipe-photos";

    /// <summary>Largest accepted photo (the browser sends about 0.3–1 MB).</summary>
    public const long MaxFileBytes = 4 * 1024 * 1024;

    /// <summary>Most photos per recipe.</summary>
    public const int MaxPerRecipe = 12;

    /// <summary>Most bytes all photos together may use on the volume.</summary>
    public const long MaxTotalBytes = 300L * 1024 * 1024;

    private readonly Lock _gate = new();

    /// <summary>Folder holding the photo files.</summary>
    public string Folder { get; } = folder;

    /// <summary>Result of <see cref="Save"/>.</summary>
    public enum SaveResult
    {
        /// <summary>Stored.</summary>
        Saved = 0,

        /// <summary>Not a JPEG, PNG or WebP image.</summary>
        WrongType = 1,

        /// <summary>Larger than <see cref="MaxFileBytes"/>.</summary>
        TooLarge = 2,

        /// <summary>All photos together would exceed <see cref="MaxTotalBytes"/>.</summary>
        StoreFull = 3,
    }

    /// <summary>Stores one photo and returns its file name (null unless <see cref="SaveResult.Saved"/>).</summary>
    public (SaveResult Result, string? Name) Save(Stream content, long length)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (length > MaxFileBytes)
        {
            return (SaveResult.TooLarge, null);
        }

        using var buffer = new MemoryStream();
        content.CopyTo(buffer);
        if (buffer.Length > MaxFileBytes)
        {
            return (SaveResult.TooLarge, null);
        }

        var bytes = buffer.ToArray();
        if (Extension(bytes) is not { } extension)
        {
            return (SaveResult.WrongType, null);
        }

        lock (_gate)
        {
            if (TotalBytes() + bytes.Length > MaxTotalBytes)
            {
                return (SaveResult.StoreFull, null);
            }

            _ = Directory.CreateDirectory(Folder);
            var name = $"{Guid.NewGuid():N}.{extension}";
            File.WriteAllBytes(Path.Combine(Folder, name), bytes);
            return (SaveResult.Saved, name);
        }
    }

    /// <summary>Full path and content type of a stored photo; null for unknown or invalid names.</summary>
    public (string Path, string ContentType)? Find(string? name)
    {
        if (name is null || !NamePattern().IsMatch(name))
        {
            return null;
        }

        var path = Path.Combine(Folder, name);
        return File.Exists(path) ? (path, ContentType(name)) : null;
    }

    /// <summary>Deletes a stored photo; invalid names are ignored.</summary>
    public void Delete(string? name)
    {
        if (Find(name) is { } photo)
        {
            File.Delete(photo.Path);
        }
    }

    /// <summary>true for names this store hands out (<c>&lt;32 hex&gt;.jpg|png|webp</c>).</summary>
    public static bool IsValidName(string? name) => name is not null && NamePattern().IsMatch(name);

    private long TotalBytes() =>
        Directory.Exists(Folder)
            ? Directory.EnumerateFiles(Folder).Sum(f => new FileInfo(f).Length)
            : 0;

    /// <summary>Type from the first bytes, never from the file name or the browser's claim.</summary>
    private static string? Extension(byte[] b) => b switch
    {
        [0xFF, 0xD8, 0xFF, ..] => "jpg",
        [0x89, 0x50, 0x4E, 0x47, ..] => "png",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => "webp",
        _ => null,
    };

    private static string ContentType(string name) => Path.GetExtension(name) switch
    {
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "image/jpeg",
    };

    [GeneratedRegex("^[0-9a-f]{32}\\.(jpg|png|webp)$", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
}
