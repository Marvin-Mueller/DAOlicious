using System.Text.RegularExpressions;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Planning;

/// <summary>
/// The household's own print designs in <c>menu-designs.json</c>, made from a description
/// (docs/features/menu-booklet.md point 11). Only values of the fixed sets are kept, so every one
/// prints as safely as the app's own. Changes run under the household's gate.
/// </summary>
public sealed partial class MenuDesignStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (in <c>DataFiles</c>, so backup and export carry it).</summary>
    public const string FileName = "menu-designs.json";

    /// <summary>Most designs kept; a new one replaces the oldest.</summary>
    public const int MaxDesigns = 5;

    /// <summary>Longest name shown under a design.</summary>
    public const int MaxName = 24;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<MenuDesign> _file = household.ListFile<MenuDesign>(FileName);

    /// <summary>The key of the design a draft folder becomes.</summary>
    public static string IdOf(string draftId) => "own-" + draftId;

    /// <summary>Whether a key has the form of an own design's.</summary>
    public static bool IsId(string? key) => key is not null && IdPattern().IsMatch(key);

    /// <summary>All own designs, the latest first.</summary>
    public IReadOnlyList<MenuDesign> GetAll()
    {
        lock (_gate)
        {
            return [.. Load()];
        }
    }

    /// <summary>Keeps a design. False when it is not made of known values.</summary>
    public bool Add(MenuDesign design)
    {
        ArgumentNullException.ThrowIfNull(design);
        if (!IsValid(design))
        {
            return false;
        }

        lock (_gate)
        {
            _file.Save([design, .. Load().Where(d => d.Key != design.Key).Take(MaxDesigns - 1)]);
            return true;
        }
    }

    /// <summary>Deletes a design; menus that used it fall back to the one that suits them.</summary>
    public void Delete(string? key)
    {
        lock (_gate)
        {
            var all = Load();
            if (all.Exists(d => d.Key == key))
            {
                _file.Save([.. all.Where(d => d.Key != key)]);
            }
        }
    }

    private List<MenuDesign> Load() => _file.Load(IsValid) ?? [];

    /// <summary>
    /// Whether it is made of known values. The person's accent changes with a setting, so a design of one's own has to say its colour.
    /// </summary>
    public static bool IsValid(MenuDesign design) =>
        design is not null && IsId(design.Key) && design.Name is { Length: > 0 and <= MaxName }
        && Enum.IsDefined(design.Palette) && design.Palette != MenuPalette.Accent
        && Enum.IsDefined(design.Ornament) && Enum.IsDefined(design.Lettering);

    [GeneratedRegex("^own-[0-9a-f]{32}$")]
    private static partial Regex IdPattern();
}
