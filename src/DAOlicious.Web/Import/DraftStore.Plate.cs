using System.Text.Json;
using System.Text.Json.Serialization;

namespace DAOlicious.Web.Import;

/// <summary>One recipe a plate photo may match: id, title and a few main ingredient names (docs/features/plate-photo.md).</summary>
public sealed record PlateRecipe(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("ingredients")] IReadOnlyList<string> Ingredients);

/// <summary>
/// Plate photos (docs/features/plate-photo.md): the same draft folders as the recipe import, marked
/// <c>kind.txt</c> = <c>plate</c>, with the person whose diary asked (<c>person.txt</c>) and the
/// recipes the photo may match (<c>plate-candidates.json</c>). The ingest
/// (<c>daolicious_ingest.plate_photo</c>) deletes the photo and writes the ids it found to
/// <c>candidates.json</c> and the dish it guessed to <c>dish.json</c>; the folder goes when the meal is logged or after <see cref="PlateLifetime"/>.
/// </summary>
public sealed partial class DraftStore
{
    private const string PlateKind = "plate";

    /// <summary>How long a matched plate stays offered in the meal sheet.</summary>
    public static readonly TimeSpan PlateLifetime = TimeSpan.FromHours(24);

    private sealed record PlateFile(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("language")] string Language,
        [property: JsonPropertyName("recipes")] IReadOnlyList<PlateRecipe> Recipes);

    private sealed record PlateFound(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("recipes")] IReadOnlyList<string>? Recipes);

    /// <summary>
    /// Creates a plate folder for <paramref name="personId"/> with one photo and the recipes it may match (none
    /// for a dish in a restaurant). A guessed dish names its foods in <paramref name="language"/> (de, en, es).
    /// </summary>
    public async Task<string> CreatePlateAsync(DraftFile photo, string personId, IReadOnlyList<PlateRecipe> recipes, string language, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(photo);
        ArgumentException.ThrowIfNullOrWhiteSpace(personId);
        ArgumentNullException.ThrowIfNull(recipes);
        var id = await CreateAsync([photo], text: null, url: null, ct).ConfigureAwait(false);
        var dir = FolderOf(id);
        await File.WriteAllTextAsync(Path.Combine(dir, "person.txt"), personId, ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(dir, "plate-candidates.json"), JsonSerializer.Serialize(new PlateFile(1, language, recipes)), ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(dir, "kind.txt"), PlateKind, ct).ConfigureAwait(false);
        return id;
    }

    /// <summary>True when the id names a plate folder of this person that is not older than <see cref="PlateLifetime"/>.</summary>
    public bool IsPlateOf(string? id, string? personId)
    {
        if (!IsValidId(id) || string.IsNullOrEmpty(personId))
        {
            return false;
        }

        var dir = FolderOf(id!);
        return File.Exists(Path.Combine(dir, "kind.txt"))
            && File.ReadAllText(Path.Combine(dir, "kind.txt")).Trim() == PlateKind
            && File.Exists(Path.Combine(dir, "person.txt"))
            && File.ReadAllText(Path.Combine(dir, "person.txt")).Trim() == personId
            && Directory.GetLastWriteTimeUtc(dir) >= time.GetUtcNow().UtcDateTime - PlateLifetime;
    }

    /// <summary>
    /// The recipe ids the photo matched, best first (may be empty), or null while it is not
    /// matched (yet), or when the folder is not this person's plate.
    /// </summary>
    public IReadOnlyList<string>? PlateMatchOf(string? id, string? personId)
    {
        if (!IsPlateOf(id, personId))
        {
            return null;
        }

        var file = Path.Combine(FolderOf(id!), "candidates.json");
        try
        {
            return File.Exists(file) && JsonSerializer.Deserialize<PlateFound>(File.ReadAllText(file)) is { Version: 1 } found
                ? found.Recipes ?? []
                : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return null;
        }
    }

    /// <summary>Deletes a plate folder of this person (after the meal is logged); other drafts are left alone.</summary>
    public void DeletePlate(string? id, string? personId)
    {
        if (IsPlateOf(id, personId))
        {
            Delete(id!);
        }
    }
}
