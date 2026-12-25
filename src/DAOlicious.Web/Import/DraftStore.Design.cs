using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Web.Planning;

namespace DAOlicious.Web.Import;

/// <summary>
/// Print designs from a description (docs/features/menu-booklet.md point 11): a draft folder marked
/// <c>kind.txt</c> = <c>design</c> with the words in <c>text.txt</c>. The ingest
/// (<c>daolicious_ingest.menu_design</c>) picks from the fixed sets and writes <c>design.json</c>.
/// </summary>
public sealed partial class DraftStore
{
    /// <summary>At most this many designs per household within a day.</summary>
    public const int MaxDesignsPerDay = 10;

    /// <summary>Longest description.</summary>
    public const int MaxDesignText = 200;

    private const string DesignLog = "designs.log";

    private sealed record DesignFile(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("palette")] string? Palette,
        [property: JsonPropertyName("ornament")] string? Ornament,
        [property: JsonPropertyName("lettering")] string? Lettering);

    /// <summary>Creates a folder with the description and returns its id, or null when today's cap is reached.</summary>
    public string? CreateDesign(string text)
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
        File.WriteAllText(Path.Combine(dir, "kind.txt"), "design");
        return id;
    }

    /// <summary>The design the ingest picked for the folder; null when there is none or it names an unknown value.</summary>
    public MenuDesign? DesignOf(string id)
    {
        var file = Path.Combine(FolderOf(id), "design.json");
        try
        {
            return File.Exists(file) && JsonSerializer.Deserialize<DesignFile>(File.ReadAllText(file)) is { Version: 1 } found
                && Enum.TryParse<MenuPalette>(found.Palette, ignoreCase: true, out var palette)
                && Enum.TryParse<MenuOrnament>(found.Ornament, ignoreCase: true, out var ornament)
                && Enum.TryParse<MenuLettering>(found.Lettering, ignoreCase: true, out var lettering)
                    ? new MenuDesign(MenuDesignStore.IdOf(id), palette, ornament, lettering, found.Name)
                    : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return null;
        }
    }
}
