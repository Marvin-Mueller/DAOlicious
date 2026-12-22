using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// A dish line as shown: the menu's wording, or a likely hidden ingredient (German name), with
/// the canonical name and role ingest gave it; both null for menus kept before they were stored.
/// </summary>
public sealed record SavedDishLine(string Text, bool Likely, string? CanonicalName = null, string? Role = null);

/// <summary>
/// A rated dish: its lines, the flags exactly as the ingest wrote them (same JSON as a recipe's
/// <c>flags_json</c>) and the canonical names of the flags that are only likely.
/// </summary>
public sealed record SavedDish(string Name, IReadOnlyList<SavedDishLine> Lines, string FlagsJson, IReadOnlyList<string> Likely, int FlagsVersion);

/// <summary>
/// One kept menu: when it was read, its language and the rated dishes. No photo, no place.
/// <paramref name="Deleted"/> = removed, kept only until the next menu comes in (undo).
/// <paramref name="RestaurantId"/> = the household's restaurant it was picked for, or null.
/// </summary>
public sealed record SavedMenu(string Id, DateTimeOffset At, string Language, IReadOnlyList<SavedDish> Dishes, bool Deleted = false, string? RestaurantId = null);

/// <summary>
/// The household's menus in <c>menus.json</c> (household folder, in the backup; ADR 0033).
/// Kept until the household deletes them; the page lists the newest <see cref="ShownCount"/>.
/// Runtime path: file reads and writes only, the dishes are rated per party by <c>DishRating</c>.
/// </summary>
public sealed class MenuStore(string filePath, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>File name in the household folder.</summary>
    public const string FileName = "menus.json";

    /// <summary>Menus shown on the page.</summary>
    public const int ShownCount = 10;

    /// <summary>Most menus kept; the oldest goes when a new one comes in.</summary>
    public const int MaxKept = 50;

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<SavedMenu> _file = new(filePath, stamp);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>The newest menus first, at most <see cref="ShownCount"/>.</summary>
    public IReadOnlyList<SavedMenu> Recent()
    {
        lock (_gate)
        {
            return [.. Load().Where(m => !m.Deleted).OrderByDescending(m => m.At).Take(ShownCount)];
        }
    }

    /// <summary>One menu by id, or null.</summary>
    public SavedMenu? Find(string? id)
    {
        lock (_gate)
        {
            return id is null ? null : Load().FirstOrDefault(m => m.Id == id && !m.Deleted);
        }
    }

    /// <summary>
    /// Keeps the rated dishes of a menu draft (<c>dishes.json</c> v1 of
    /// <c>daolicious_ingest.menu_photo --rate</c>) under the draft's id; adding the same draft
    /// again changes nothing. Returns the menu, or null when the JSON holds no dishes.
    /// </summary>
    public SavedMenu? Add(string id, string language, string dishesJson, DateTimeOffset at)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var dishes = ParseDishes(dishesJson);
        if (dishes.Count == 0)
        {
            return null;
        }

        lock (_gate)
        {
            var all = Load();
            if (all.FirstOrDefault(m => m.Id == id) is { } existing)
            {
                return existing;
            }

            var menu = new SavedMenu(id, at, string.IsNullOrWhiteSpace(language) ? "de" : language.Trim(), dishes);
            _file.Save([.. all.Where(m => !m.Deleted).Append(menu).OrderByDescending(m => m.At).Take(MaxKept)]);
            return menu;
        }
    }

    /// <summary>Links a menu to one of the household's restaurants (null unlinks). False for an unknown menu.</summary>
    public bool Link(string? id, string? restaurantId)
    {
        lock (_gate)
        {
            var all = Load();
            var index = all.FindIndex(m => m.Id == id && !m.Deleted);
            if (index < 0)
            {
                return false;
            }

            all[index] = all[index] with { RestaurantId = string.IsNullOrWhiteSpace(restaurantId) ? null : restaurantId };
            _file.Save(all);
            return true;
        }
    }

    /// <summary>Removes a menu; it stays restorable until the next menu comes in. False for an unknown id.</summary>
    public bool Remove(string? id) => SetDeleted(id, deleted: true);

    /// <summary>Puts a removed menu back (undo). False when it is gone for good.</summary>
    public bool Restore(string? id) => SetDeleted(id, deleted: false);

    private bool SetDeleted(string? id, bool deleted)
    {
        lock (_gate)
        {
            var all = Load();
            var index = all.FindIndex(m => m.Id == id && m.Deleted != deleted);
            if (index < 0)
            {
                return false;
            }

            all[index] = all[index] with { Deleted = deleted };
            _file.Save(all);
            return true;
        }
    }

    /// <summary>Reads <c>dishes.json</c> v1; anything else gives no dishes.</summary>
    public static IReadOnlyList<SavedDish> ParseDishes(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            var raw = JsonSerializer.Deserialize<DishesRaw>(json);
            return raw is not { Version: 1, Dishes: { } dishes }
                ? []
                : [.. dishes
                    .Where(d => !string.IsNullOrWhiteSpace(d.Name))
                    .Select(d => new SavedDish(
                        d.Name!.Trim(),
                        [.. (d.Lines ?? []).Where(l => !string.IsNullOrWhiteSpace(l.Text)).Select(l => new SavedDishLine(l.Text!.Trim(), l.Likely, Trimmed(l.CanonicalName), Trimmed(l.Role)))],
                        d.Flags is { ValueKind: JsonValueKind.Array } flags ? flags.GetRawText() : "[]",
                        [.. (d.Likely ?? []).Where(n => !string.IsNullOrWhiteSpace(n))],
                        d.FlagsVersion))];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string? Trimmed(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private List<SavedMenu> Load() =>
        _file.Load(m => !string.IsNullOrWhiteSpace(m.Id) && m.Dishes is not null) ?? [];

    private sealed record DishesRaw(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("dishes")] List<DishRaw>? Dishes);

    private sealed record DishRaw(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("lines")] List<LineRaw>? Lines,
        [property: JsonPropertyName("flags")] JsonElement? Flags,
        [property: JsonPropertyName("likely")] List<string>? Likely,
        [property: JsonPropertyName("flags_version")] int FlagsVersion);

    private sealed record LineRaw(
        [property: JsonPropertyName("text")] string? Text,
        [property: JsonPropertyName("likely")] bool Likely,
        [property: JsonPropertyName("canonical_name")] string? CanonicalName,
        [property: JsonPropertyName("role")] string? Role);
}
