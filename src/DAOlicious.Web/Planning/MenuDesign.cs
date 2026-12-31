using System.Diagnostics.CodeAnalysis;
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
    Petrol = 3,

    /// <summary>Leaf green.</summary>
    Leaf = 4,

    /// <summary>Lavender.</summary>
    Lavender = 5,

    /// <summary>Deep rose.</summary>
    Rose = 6,

    /// <summary>Rust red.</summary>
    Rust = 7,

    /// <summary>Night blue.</summary>
    Night = 8,

    /// <summary>Red wine.</summary>
    Wine = 9,

    /// <summary>Slate grey, the quietest.</summary>
    Slate = 10,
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

    /// <summary>Paper fans and bunting.</summary>
    Garland = 3,

    /// <summary>A lemon tree in blossom.</summary>
    Lemon = 4,

    /// <summary>Lavender.</summary>
    Lavender = 5,

    /// <summary>Cherry blossom.</summary>
    Blossom = 6,

    /// <summary>Eucalyptus.</summary>
    Eucalyptus = 7,

    /// <summary>Maple leaves and berries.</summary>
    Autumn = 8,

    /// <summary>Fireworks and stars.</summary>
    Stars = 9,

    /// <summary>Vine leaves and grapes.</summary>
    Vine = 10,

    /// <summary>Coloured arcs, modern.</summary>
    Arcs = 11,
}

/// <summary>The face of the menu's name.</summary>
public enum MenuLettering
{
    /// <summary>Upright.</summary>
    Upright = 0,

    /// <summary>Italic.</summary>
    Italic = 1,

    /// <summary>Without serifs.</summary>
    Modern = 2,
}

/// <summary>
/// The look of a printed menu (docs/features/menu-booklet.md point 8): values from fixed sets only. The
/// sheets keep their layout and every combination stays readable, so a new design is one more line of data.
/// </summary>
/// <param name="Key">Its name in the address.</param>
/// <param name="Palette">The colours.</param>
/// <param name="Ornament">The drawing.</param>
/// <param name="Lettering">The face of the menu's name.</param>
/// <param name="Name">What the household's own design is called; null for the app's designs.</param>
/// <param name="Title">The menu's name out of the sentence the design was made from; null when it named none.</param>
public sealed record MenuDesign(
    string Key, MenuPalette Palette, MenuOrnament Ornament, MenuLettering Lettering = MenuLettering.Upright, string? Name = null, string? Title = null)
{
    /// <summary>As the app itself looks.</summary>
    public static readonly MenuDesign Plain = new("plain", MenuPalette.Accent, MenuOrnament.None);

    /// <summary>For any occasion.</summary>
    public static readonly MenuDesign Festive = new("festive", MenuPalette.Gold, MenuOrnament.Gilded, MenuLettering.Italic);

    /// <summary>For Christmas.</summary>
    public static readonly MenuDesign Christmas = new("christmas", MenuPalette.Fir, MenuOrnament.Fir);

    /// <summary>For birthdays.</summary>
    public static readonly MenuDesign Birthday = new("birthday", MenuPalette.Petrol, MenuOrnament.Garland);

    /// <summary>For summer evenings.</summary>
    public static readonly MenuDesign Summer = new("summer", MenuPalette.Leaf, MenuOrnament.Lemon);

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
            MenuPalette.Petrol => "menu-look--petrol",
            MenuPalette.Leaf => "menu-look--leaf",
            MenuPalette.Lavender => "menu-look--lavender",
            MenuPalette.Rose => "menu-look--rose",
            MenuPalette.Rust => "menu-look--rust",
            MenuPalette.Night => "menu-look--night",
            MenuPalette.Wine => "menu-look--wine",
            MenuPalette.Slate => "menu-look--slate",
            MenuPalette.Accent => null,
            _ => null,
        },
        Lettering switch
        {
            MenuLettering.Italic => "menu-lettering--italic",
            MenuLettering.Modern => "menu-lettering--modern",
            MenuLettering.Upright => null,
            _ => null,
        },
    }.OfType<string>());

    /// <summary>Its drawing under <c>wwwroot</c>; null for type only.</summary>
    public string? Art => Ornament switch
    {
        MenuOrnament.Gilded => "img/menu/festive.svg",
        MenuOrnament.Fir => "img/menu/christmas.svg",
        MenuOrnament.Garland => "img/menu/birthday.svg",
        MenuOrnament.Lemon => "img/menu/summer.svg",
        MenuOrnament.Lavender => "img/menu/lavender.svg",
        MenuOrnament.Blossom => "img/menu/blossom.svg",
        MenuOrnament.Eucalyptus => "img/menu/eucalyptus.svg",
        MenuOrnament.Autumn => "img/menu/autumn.svg",
        MenuOrnament.Stars => "img/menu/stars.svg",
        MenuOrnament.Vine => "img/menu/vine.svg",
        MenuOrnament.Arcs => "img/menu/arcs.svg",
        MenuOrnament.None => null,
        _ => null,
    };

    /// <summary>The design of an address, one of the app's or of the household's <paramref name="own"/>; null when it names none.</summary>
    public static MenuDesign? Find(string? key, IReadOnlyList<MenuDesign> own) => All.Concat(own).FirstOrDefault(d => d.Key == key);

    /// <summary>Whether an address may carry the key: a design of the app or the form of an own one, which may still be in the making.</summary>
    public static bool IsKey([NotNullWhen(true)] string? key) => All.Any(d => d.Key == key) || MenuDesignStore.IsId(key);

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
