using System.Text.Json.Serialization;

namespace DAOlicious.Web.Import;

/// <summary>What a reader has read while it is still reading: words from the photo, nothing rated.</summary>
/// <param name="Title">The name of the recipe, dish or product; empty when there is none (yet).</param>
/// <param name="Items">Lines, dishes or ingredients in the order they were read.</param>
public sealed record FoundSoFar(string Title, IReadOnlyList<string> Items);

/// <summary>What the scan page shows during the wait (ADR 0095).</summary>
public sealed partial class DraftStore
{
    private sealed record FoundFile(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("title")] string? Title,
        [property: JsonPropertyName("items")] IReadOnlyList<string>? Items);

    /// <summary>What was read of a draft until now, or null before the first word (<c>found_so_far.py</c>).</summary>
    public FoundSoFar? FoundSoFar(string? id) =>
        IsValidId(id) && ReadPlateFile<FoundFile>(id!, "found.json") is { Version: 1 } found
            ? new FoundSoFar(found.Title ?? string.Empty, found.Items ?? [])
            : null;

    /// <summary>The scan's first photo in a format every browser shows, or null (a PDF, gone, no scan).</summary>
    public (string Path, string ContentType)? ScanPhotoOf(string? id) =>
        IsScan(id) && ScanPhotos(id!).FirstOrDefault() is { } path && TypeOf(path) is { } type ? (Path.GetFullPath(path), type) : null;

    private static string? TypeOf(string path) => Path.GetExtension(path).ToUpperInvariant() switch
    {
        ".JPG" or ".JPEG" => "image/jpeg",
        ".PNG" => "image/png",
        ".WEBP" => "image/webp",
        _ => null,
    };
}
