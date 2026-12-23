using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Web.Import;

/// <summary>
/// A dish guessed from a plate photo as the ingest rated it (docs/features/plate-photo.md).
/// </summary>
/// <param name="Name">Name of the dish.</param>
/// <param name="Foods">Its foods, visible ones first.</param>
/// <param name="Main">Canonical names of the foods the dish is built on.</param>
/// <param name="FlagsJson">Stored flags, the same JSON as a recipe's <c>flags_json</c>.</param>
/// <param name="FlagsVersion">Format of the flags; 0 when the ingest wrote none.</param>
/// <param name="Typed">Words the person added, each with the canonical name of the food they mean.</param>
public sealed record PlateDish(
    string Name, IReadOnlyList<GuessedFood> Foods, IReadOnlySet<string> Main, string FlagsJson, int FlagsVersion, IReadOnlyDictionary<string, string> Typed);

/// <summary>The person's corrections of a guessed dish, kept in the plate folder until the meal is logged.</summary>
/// <param name="PersonId">Whose meal it is.</param>
/// <param name="Name">The corrected name.</param>
/// <param name="In">Canonical names of likely foods confirmed.</param>
/// <param name="Out">Canonical names of foods that were not on the plate.</param>
/// <param name="Added">Foods the person added, as typed.</param>
/// <param name="Portion">How big the serving was.</param>
/// <param name="At">The time field as typed.</param>
/// <param name="Pending">Words of the last post that were not on the page yet.</param>
public sealed record PlateReview(
    string PersonId, string Name, IReadOnlyList<string> In, IReadOnlyList<string> Out, IReadOnlyList<string> Added, PortionSize Portion, string? At,
    IReadOnlyList<string>? Pending = null)
{
    /// <summary>
    /// The corrections once <paramref name="dish"/> is rated again: a food the person just added is on
    /// the plate, also when it was ruled out before under another name. What the rating did not
    /// return stays pending, so the page can hand it back instead of losing it.
    /// </summary>
    public PlateReview Settled(PlateDish dish)
    {
        ArgumentNullException.ThrowIfNull(dish);
        var pending = Pending ?? [];
        var back = pending.Where(dish.Typed.ContainsKey).Select(p => dish.Typed[p]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return this with
        {
            Out = [.. Out.Where(o => !back.Contains(o))],
            Pending = [.. pending.Where(p => !dish.Typed.ContainsKey(p))],
        };
    }

    /// <summary>The corrections as the domain rule reads them.</summary>
    [JsonIgnore]
    public GuessAnswers Answers => new(In.ToHashSet(StringComparer.OrdinalIgnoreCase), Out.ToHashSet(StringComparer.OrdinalIgnoreCase), Portion);
}

/// <summary>The guessed dish of a plate folder: read what the ingest wrote, keep the person's corrections.</summary>
public sealed partial class DraftStore
{
    private const string PlateReviewFile = "plate-review.json";

    /// <summary>Whose photo it was, or null when the id names no plate folder that is still kept.</summary>
    public string? PlateOwner(string? id)
    {
        if (!IsValidId(id) || !File.Exists(Path.Combine(FolderOf(id!), "person.txt")))
        {
            return null;
        }

        var owner = File.ReadAllText(Path.Combine(FolderOf(id!), "person.txt")).Trim();
        return IsPlateOf(id, owner) ? owner : null;
    }

    /// <summary>The guessed dish, or null when the photo showed no food, is not read (yet), or the folder is not this person's.</summary>
    public PlateDish? PlateDishOf(string? id, string? personId) =>
        IsPlateOf(id, personId) && ReadPlateFile<DishesFile>(id!, "dish.json") is { Version: 1, Dishes: [{ Name.Length: > 0 } dish, ..] }
            ? ToDish(dish)
            : null;

    /// <summary>The corrections so far, or null before the first one.</summary>
    public PlateReview? PlateReviewOf(string id) => ReadPlateFile<PlateReview>(id, PlateReviewFile) is { In: not null, Out: not null, Added: not null } review ? review : null;

    /// <summary>Keeps the corrections; the added foods also go to the ingest, which rates them.</summary>
    public void WritePlateReview(string id, PlateReview review)
    {
        ArgumentNullException.ThrowIfNull(review);
        var dir = FolderOf(id);
        File.WriteAllText(Path.Combine(dir, "plate-added.json"), JsonSerializer.Serialize(new AddedFile(1, review.Added), MenuJson));
        File.WriteAllText(Path.Combine(dir, PlateReviewFile), JsonSerializer.Serialize(review, MenuJson));
    }

    private T? ReadPlateFile<T>(string id, string name)
        where T : class
    {
        var path = Path.Combine(FolderOf(id), name);
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path)) : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return null;
        }
    }

    private static PlateDish ToDish(DishFile dish)
    {
        var lines = (dish.Lines ?? []).Where(l => !string.IsNullOrWhiteSpace(l.Text) && !string.IsNullOrWhiteSpace(l.CanonicalName)).ToList();
        return new PlateDish(
            dish.Name!.Trim(),
            [.. lines.Select(l => new GuessedFood(
                l.Text!.Trim(),
                l.CanonicalName!,
                l.Likely,
                l.Grams is [var low, _] ? low : null,
                l.Grams is [_, var high] ? high : null,
                l.Per100g is { Count: Nutrients.Count or Nutrients.CountWithCalcium } values ? Nutrients.FromArray(values) : null,
                l.Unrated))],
            lines.Where(l => l.Role == nameof(StructuralRole.Defining)).Select(l => l.CanonicalName!).ToHashSet(StringComparer.OrdinalIgnoreCase),
            dish.Flags is { ValueKind: JsonValueKind.Array } flags ? flags.GetRawText() : "[]",
            dish.FlagsVersion,
            lines.SelectMany(l => (l.Typed ?? []).Select(t => (Word: t, Food: l.CanonicalName!)))
                .DistinctBy(t => t.Word, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(t => t.Word, t => t.Food, StringComparer.OrdinalIgnoreCase));
    }

    private sealed record AddedFile(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("lines")] IReadOnlyList<string> Lines);

    private sealed record DishesFile(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("dishes")] List<DishFile>? Dishes);

    private sealed record DishFile(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("lines")] List<DishFileLine>? Lines,
        [property: JsonPropertyName("flags")] JsonElement? Flags,
        [property: JsonPropertyName("flags_version")] int FlagsVersion);

    private sealed record DishFileLine(
        [property: JsonPropertyName("text")] string? Text,
        [property: JsonPropertyName("likely")] bool Likely,
        [property: JsonPropertyName("canonical_name")] string? CanonicalName,
        [property: JsonPropertyName("role")] string? Role,
        [property: JsonPropertyName("grams")] IReadOnlyList<decimal>? Grams,
        [property: JsonPropertyName("per_100g")] IReadOnlyList<decimal>? Per100g,
        [property: JsonPropertyName("unrated")] bool Unrated,
        [property: JsonPropertyName("typed")] IReadOnlyList<string>? Typed);
}
