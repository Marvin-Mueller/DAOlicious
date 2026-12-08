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
        catch (JsonException)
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

    private string? MenuFileOf(string id) => IsValidId(id) ? Path.Combine(FolderOf(id), "menu.json") : null;
}
