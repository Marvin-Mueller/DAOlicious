using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DAOlicious.Web.Import;

/// <summary>One ingredient line of a menu draft: the menu's wording, the German food name and whether the dish is built on it.</summary>
public sealed record MenuDraftLine(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("de")] string German,
    [property: JsonPropertyName("main")] bool Main);

/// <summary>One dish of a menu draft as read from the photo (type: a dish type of hidden-ingredients.json, or null).</summary>
public sealed record MenuDraftDish(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("lines")] IReadOnlyList<MenuDraftLine> Lines);

/// <summary>
/// A menu read from a photo (<c>menu.json</c> v1 of <c>daolicious_ingest.menu_photo</c>, wish 14c).
/// The household checks it before the dishes are rated (ADR 0033); it never holds a verdict.
/// </summary>
public sealed record MenuDraft(
    [property: JsonPropertyName("v")] int Version,
    [property: JsonPropertyName("language")] string Language,
    [property: JsonPropertyName("dishes")] IReadOnlyList<MenuDraftDish> Dishes)
{
    /// <summary>Version of <c>menu.json</c> this app reads and writes.</summary>
    public const int CurrentVersion = 1;
}

/// <summary>
/// A menu draft that was read but is not among the kept menus yet: still to check, or rated
/// and waiting to be shown (<paramref name="Rated"/>). <paramref name="Dishes"/> are the first dish names.
/// </summary>
public sealed record OpenMenuDraft(string Id, string Language, IReadOnlyList<string> Dishes, bool Rated, DateTimeOffset KeptUntil);

/// <summary>Menu drafts: the same draft folders as recipes, with <c>menu.json</c> and later <c>dishes.json</c>.</summary>
public sealed partial class DraftStore
{
    private static readonly JsonSerializerOptions MenuJson = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The menu draft, or null when the folder has none (yet) or it cannot be read.</summary>
    public MenuDraft? ReadMenu(string id)
    {
        var path = MenuFileOf(id);
        if (path is null || !File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<MenuDraft>(File.ReadAllText(path), MenuJson) is { Version: MenuDraft.CurrentVersion } menu
                ? menu
                : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Writes the menu as the household corrected it; rating reads it from here.</summary>
    public void WriteMenu(string id, MenuDraft menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        var path = MenuFileOf(id) ?? throw new ArgumentException("Invalid draft id.", nameof(id));
        File.WriteAllText(path, JsonSerializer.Serialize(menu with { Version = MenuDraft.CurrentVersion }, MenuJson));
        Touch(id);
    }

    /// <summary>The rated dishes (<c>dishes.json</c>) as written by the ingest, or null before rating.</summary>
    public string? ReadDishesJson(string id)
    {
        var path = DraftStore.IsValidId(id) ? Path.Combine(FolderOf(id), "dishes.json") : null;
        return path is not null && File.Exists(path) ? File.ReadAllText(path) : null;
    }

    /// <summary>
    /// Menu drafts the household can still continue, newest first: read, not kept yet (nor kept
    /// and deleted) and not expired. Without this list a person who left the status page while
    /// the menu was read or rated would find nothing on the menu page.
    /// </summary>
    public IReadOnlyList<OpenMenuDraft> OpenMenus()
    {
        if (!Directory.Exists(Root))
        {
            return [];
        }

        var now = time.GetUtcNow();
        var open = new List<OpenMenuDraft>();
        foreach (var dir in Directory.EnumerateDirectories(Root))
        {
            var id = Path.GetFileName(dir);
            if (!IsValidId(id) || IsSaved(id) || ReadMenu(id) is not { Dishes.Count: > 0 } menu)
            {
                continue;
            }

            var keptUntil = new DateTimeOffset(Directory.GetLastWriteTimeUtc(dir), TimeSpan.Zero) + Lifetime;
            if (keptUntil > now)
            {
                open.Add(new(id, menu.Language, [.. menu.Dishes.Take(2).Select(static d => d.Name)], ReadDishesJson(id) is not null, keptUntil));
            }
        }

        return [.. open.OrderByDescending(static d => d.KeptUntil)];
    }

    private string? MenuFileOf(string id) => IsValidId(id) ? Path.Combine(FolderOf(id), "menu.json") : null;
}
