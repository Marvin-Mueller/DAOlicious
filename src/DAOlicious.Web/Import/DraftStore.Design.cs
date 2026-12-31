using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Web.Planning;

namespace DAOlicious.Web.Import;

/// <summary>What a sentence wants from a cookbook, besides its look (docs/features/printed-cookbook.md, "One sentence").</summary>
/// <param name="Title">Its name; null when the sentence names none.</param>
/// <param name="Dedication">The line under the name; null for none.</param>
/// <param name="Gift">It is for somebody outside the household.</param>
/// <param name="Recipes">The recipes it asks for; empty when it does not narrow them down.</param>
/// <param name="Cover">The recipe on the cover; null without a wish.</param>
/// <param name="Offered">The recipes there were to choose from.</param>
/// <param name="Joins">A recipe that joins the ones in the book, whichever those are by now; null for none.</param>
public sealed record BookWish(
    string? Title, string? Dedication, bool Gift, IReadOnlyList<string> Recipes, string? Cover, IReadOnlyList<string> Offered,
    string? Joins = null);

/// <summary>A recipe a sentence can ask for.</summary>
/// <param name="Id">The recipe.</param>
/// <param name="Title">What it is called.</param>
/// <param name="Photo">Whether it has a photo for the cover.</param>
/// <param name="Included">Whether it is in the book now.</param>
public sealed record OfferedRecipe(
    [property: JsonPropertyName("id")] string Id, [property: JsonPropertyName("title")] string Title, [property: JsonPropertyName("photo")] bool Photo,
    [property: JsonPropertyName("in")] bool Included);

/// <summary>
/// Print designs from a description (docs/features/menu-booklet.md point 11): a draft folder marked
/// <c>kind.txt</c> = <c>design</c> with the words in <c>text.txt</c>. The ingest
/// (<c>daolicious_ingest.menu_design</c>) picks from the fixed sets and writes <c>design.json</c>. For a
/// cookbook <c>recipes.json</c> holds the recipes it can choose from. <c>now.json</c> says how it looks so
/// far, so a sentence can also ask for a change.
/// </summary>
public sealed partial class DraftStore
{
    /// <summary>At most this many designs per household within a day.</summary>
    public const int MaxDesignsPerDay = 10;

    /// <summary>Longest description.</summary>
    public const int MaxDesignText = 200;

    private const string DesignLog = "designs.log";
    private const string OfferedFile = "recipes.json";

    private sealed record DesignFile(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("palette")] string? Palette,
        [property: JsonPropertyName("ornament")] string? Ornament,
        [property: JsonPropertyName("lettering")] string? Lettering,
        [property: JsonPropertyName("title")] string? Title = null,
        [property: JsonPropertyName("dedication")] string? Dedication = null,
        [property: JsonPropertyName("gift")] bool Gift = false,
        [property: JsonPropertyName("recipes")] IReadOnlyList<string>? Recipes = null,
        [property: JsonPropertyName("cover")] string? Cover = null,
        [property: JsonPropertyName("joins")] string? Joins = null);

    private sealed record OfferedRecipes([property: JsonPropertyName("v")] int Version, [property: JsonPropertyName("recipes")] IReadOnlyList<OfferedRecipe> Recipes);

    /// <summary>Creates a folder with the description and returns its id, or null when today's cap is reached.</summary>
    /// <param name="text">The description.</param>
    /// <param name="now">The design in use, with the name on the cover.</param>
    /// <param name="dedication">The line under the name; null without one.</param>
    /// <param name="offered">For a cookbook, the recipes it can hold; null for a menu.</param>
    public string? CreateDesign(string text, MenuDesign? now = null, string? dedication = null, IReadOnlyList<OfferedRecipe>? offered = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (!CountToday(DesignLog, MaxDesignsPerDay))
        {
            return null;
        }

        RemoveExpired();
        var id = Guid.NewGuid().ToString("N");
        var dir = Directory.CreateDirectory(FolderOf(id)).FullName;
        var words = text.Trim();
        File.WriteAllText(Path.Combine(dir, "text.txt"), words.Length > MaxDesignText ? words[..MaxDesignText] : words);
        if (now is not null)
        {
            File.WriteAllText(Path.Combine(dir, "now.json"), JsonSerializer.Serialize(new DesignFile(
                1, now.Name, NameOf(now.Palette), NameOf(now.Ornament), NameOf(now.Lettering), now.Title, dedication)));
        }

        if (offered is not null)
        {
            File.WriteAllText(Path.Combine(dir, OfferedFile), JsonSerializer.Serialize(new OfferedRecipes(1, offered)));
        }

        File.WriteAllText(Path.Combine(dir, "kind.txt"), "design");
        return id;
    }

    /// <summary>Whether another sentence is possible within the day.</summary>
    public bool CanDesign() => LoggedToday(DesignLog) < MaxDesignsPerDay;

    /// <summary>The name the ingest knows a value by.</summary>
    private static string NameOf<T>(T value)
        where T : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    /// <summary>The design the ingest picked for the folder; null when there is none or it names an unknown value.</summary>
    public MenuDesign? DesignOf(string id) =>
        ReadJson<DesignFile>(id, "design.json") is { Version: 1 } found
        && Enum.TryParse<MenuPalette>(found.Palette, ignoreCase: true, out var palette)
        && Enum.TryParse<MenuOrnament>(found.Ornament, ignoreCase: true, out var ornament)
        && Enum.TryParse<MenuLettering>(found.Lettering, ignoreCase: true, out var lettering)
            ? new MenuDesign(MenuDesignStore.IdOf(id), palette, ornament, lettering, found.Name, found.Title)
            : null;

    /// <summary>What the sentence of a cookbook's folder asks for; null for a menu's, or without an answer.</summary>
    public BookWish? BookWishOf(string id)
    {
        if (ReadJson<OfferedRecipes>(id, OfferedFile) is not { } offered || ReadJson<DesignFile>(id, "design.json") is not { Version: 1 } found)
        {
            return null;
        }

        List<string> known = [.. offered.Recipes.Select(r => r.Id)];
        return new BookWish(
            found.Title, found.Dedication, found.Gift, [.. (found.Recipes ?? []).Where(known.Contains)],
            known.Find(r => r == found.Cover), known, known.Find(r => r == found.Joins));
    }

    private T? ReadJson<T>(string id, string name)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(FolderOf(id), name)));
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return null;
        }
    }
}
