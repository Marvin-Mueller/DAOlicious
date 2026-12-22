using System.Globalization;
using System.Text;

namespace DAOlicious.Web.Planning;

/// <summary>Colours of a printed menu; each value has its readable set in <c>css/pages/menu-designs.css</c>.</summary>
public enum MenuPalette
{
    /// <summary>The person's own accent colour.</summary>
    Accent = 0,

    /// <summary>Dark gold.</summary>
    Gold = 1,

    /// <summary>Fir green.</summary>
    Fir = 2,

    /// <summary>Petrol.</summary>
    Party = 3,

    /// <summary>Leaf green.</summary>
    Lemon = 4,
}

/// <summary>The drawing that grows out of the corner of a sheet; each value is a file in <c>img/menu/</c>.</summary>
public enum MenuOrnament
{
    /// <summary>None: type only.</summary>
    None = 0,

    /// <summary>Golden twigs.</summary>
    Gilded = 1,

    /// <summary>Fir, eucalyptus and berries.</summary>
    Fir = 2,

    /// <summary>Balloons and confetti.</summary>
    Balloons = 3,

    /// <summary>A lemon tree in blossom.</summary>
    Lemon = 4,
}

/// <summary>The face of the menu's name.</summary>
public enum MenuLettering
{
    /// <summary>Upright.</summary>
    Upright = 0,

    /// <summary>Italic.</summary>
    Italic = 1,
}

/// <summary>
/// The look of a printed menu (docs/features/menu-booklet.md point 8): values from fixed sets only. The
/// sheets keep their layout and every combination stays readable, so a new design is one more line of data.
/// </summary>
/// <param name="Key">Its name in the address.</param>
/// <param name="Palette">The colours.</param>
/// <param name="Ornament">The drawing.</param>
/// <param name="Lettering">The face of the menu's name.</param>
public sealed record MenuDesign(string Key, MenuPalette Palette, MenuOrnament Ornament, MenuLettering Lettering = MenuLettering.Upright)
{
    /// <summary>As the app itself looks.</summary>
    public static readonly MenuDesign Plain = new("plain", MenuPalette.Accent, MenuOrnament.None);

    /// <summary>For any occasion.</summary>
    public static readonly MenuDesign Festive = new("festive", MenuPalette.Gold, MenuOrnament.Gilded, MenuLettering.Italic);

    /// <summary>For Christmas.</summary>
    public static readonly MenuDesign Christmas = new("christmas", MenuPalette.Fir, MenuOrnament.Fir);

    /// <summary>For birthdays.</summary>
    public static readonly MenuDesign Birthday = new("birthday", MenuPalette.Party, MenuOrnament.Balloons);

    /// <summary>For summer evenings.</summary>
    public static readonly MenuDesign Summer = new("summer", MenuPalette.Lemon, MenuOrnament.Lemon);

    /// <summary>All designs in the order of the picker.</summary>
    public static readonly IReadOnlyList<MenuDesign> All = [Plain, Festive, Christmas, Birthday, Summer];

    /// <summary>What households call these meals, in the app's languages, without accents.</summary>
    private static readonly (string Word, MenuDesign Design)[] Words =
    [
        ("weihnacht", Christmas), ("wiehnacht", Christmas), ("wienacht", Christmas), ("heiligabend", Christmas), ("heiliger abend", Christmas),
        ("christmas", Christmas), ("xmas", Christmas), ("navidad", Christmas), ("nochebuena", Christmas),
        ("geburtstag", Birthday), ("geburi", Birthday), ("birthday", Birthday), ("cumple", Birthday),
        ("sommer", Summer), ("summer", Summer), ("verano", Summer), ("picknick", Summer), ("picnic", Summer),
    ];

    /// <summary>Classes that put the design on the sheets.</summary>
    public string Css => string.Join(' ', new[]
    {
        Palette switch
        {
            MenuPalette.Gold => "menu-look--gold",
            MenuPalette.Fir => "menu-look--fir",
            MenuPalette.Party => "menu-look--party",
            MenuPalette.Lemon => "menu-look--lemon",
            MenuPalette.Accent => null,
            _ => null,
        },
        Lettering == MenuLettering.Italic ? "menu-lettering--italic" : null,
    }.OfType<string>());

    /// <summary>Its drawing under <c>wwwroot</c>; null for type only.</summary>
    public string? Art => Ornament switch
    {
        MenuOrnament.Gilded => "img/menu/festive.svg",
        MenuOrnament.Fir => "img/menu/christmas.svg",
        MenuOrnament.Balloons => "img/menu/birthday.svg",
        MenuOrnament.Lemon => "img/menu/summer.svg",
        MenuOrnament.None => null,
        _ => null,
    };

    /// <summary>The design of an address; null when it names none.</summary>
    public static MenuDesign? Find(string? key) => All.FirstOrDefault(d => d.Key == key);

    /// <summary>
    /// The design that suits a menu when nobody chose one: by its name, then by the occasion's
    /// day, else festive for an occasion and plain for ordinary days.
    /// </summary>
    /// <param name="title">The menu's name.</param>
    /// <param name="occasion">Day of the occasion it is for; null without one.</param>
    public static MenuDesign Suggest(string? title, DateOnly? occasion)
    {
        var name = Fold(title ?? "");
        return Words.FirstOrDefault(w => name.Contains(w.Word, StringComparison.OrdinalIgnoreCase)).Design ?? occasion switch
        {
            null => Plain,
            { Month: 12, Day: >= 24 and <= 26 } => Christmas,
            _ => Festive,
        };
    }

    private static string Fold(string text) =>
        string.Concat(text.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
}
