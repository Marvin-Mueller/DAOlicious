using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Cookbooks;

/// <summary>
/// How the household's printed cookbook looks (docs/features/printed-cookbook.md). Its recipes are the
/// favourites, so only what differs from that is stored.
/// </summary>
/// <param name="Title">Its name; null for the default one.</param>
/// <param name="Dedication">The line under the name; null for none.</param>
/// <param name="Design">Key of the design picked by hand (<see cref="MenuDesign"/>); null while it follows the name.</param>
/// <param name="Gift">Made to be given away: nothing about the household's health and no text or picture of others.</param>
/// <param name="LeftOut">Favourites that are not in the book.</param>
/// <param name="Cover">Recipe whose photo is on the cover; null for the first one that has a photo.</param>
/// <param name="Made">The design a sentence made for it: it belongs to the book, not to the menus' designs.</param>
/// <param name="Before">The book before the last sentence, until something is changed by hand.</param>
public sealed record Cookbook(
    string? Title = null, string? Dedication = null, string? Design = null, bool Gift = false, IReadOnlyList<string>? LeftOut = null, string? Cover = null,
    MenuDesign? Made = null, Cookbook? Before = null)
{
    /// <summary>Longest name.</summary>
    public const int MaxTitle = 60;

    /// <summary>Longest dedication.</summary>
    public const int MaxDedication = 140;

    /// <summary>The design that suits its words, unless another one is picked. The plain one needs a photo: without, the cover would be an empty sheet.</summary>
    /// <param name="photo">Whether there is a photo for the cover.</param>
    public MenuDesign SuggestedDesign(bool photo) =>
        MenuDesign.Suggest($"{Title} {Dedication}", null) is var design && design == MenuDesign.Plain && !photo ? MenuDesign.Festive : design;

    /// <summary>
    /// The design a sentence made, as it prints. Type only takes the drawing that suits the words where no photo can be printed, which
    /// shows only here: a gift leaves out the photos of others, and a photo can come later.
    /// </summary>
    /// <param name="photo">Whether there is a photo for the cover.</param>
    public MenuDesign? MadeDesign(bool photo) => Made is { Art: null } made && !photo ? made with { Ornament = SuggestedDesign(photo).Ornament } : Made;

    /// <summary>The design it is printed in.</summary>
    /// <param name="own">The household's own designs.</param>
    /// <param name="photo">Whether there is a photo for the cover.</param>
    public MenuDesign DesignFrom(IReadOnlyList<MenuDesign> own, bool photo) => MenuDesign.Find(Design, MadeDesign(photo) is { } made ? [.. own, made] : own) ?? SuggestedDesign(photo);

    /// <summary>The book a sentence asks for. What it does not mention stays, and it never turns a gift back into the household's own book.</summary>
    public Cookbook Follow(BookWish wish, MenuDesign design)
    {
        ArgumentNullException.ThrowIfNull(wish);
        ArgumentNullException.ThrowIfNull(design);
        var named = Clean(wish.Title, MaxTitle);
        var line = Clean(wish.Dedication, MaxDedication);
        var renamed = named is not null && named != Title;
        return this with
        {
            Title = named ?? Title,
            // An old dedication does not belong under a new name.
            Dedication = renamed ? line : line ?? Dedication,
            Design = design.Key,
            Made = design,
            Gift = Gift || wish.Gift,
            LeftOut = wish.Recipes.Count == 0 ? LeftOutWithout(wish.Joins) : [.. wish.Offered.Except(wish.Recipes, StringComparer.Ordinal)],
            Cover = wish.Cover ?? Cover,
            Before = this with { Before = null },
        };
    }

    private IReadOnlyList<string>? LeftOutWithout(string? joins) => LeftOut?.Contains(joins) == true ? [.. LeftOut.Where(id => id != joins)] : LeftOut;

    /// <summary>Trimmed and cut to <paramref name="max"/>; null when nothing is left.</summary>
    public static string? Clean(string? text, int max)
    {
        var clean = (text ?? "").Trim();
        clean = clean.Length > max ? clean[..max].TrimEnd() : clean;
        return clean.Length == 0 ? null : clean;
    }
}

/// <summary>The household's cookbook in <c>cookbook.json</c>. Changes run under the household's gate (ADR 0027).</summary>
public sealed class CookbookStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (in <c>DataFiles</c>, so backup and export carry it).</summary>
    public const string FileName = "cookbook.json";

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<Cookbook> _file = household.ListFile<Cookbook>(FileName);

    /// <summary>The book as last set up.</summary>
    public Cookbook Get()
    {
        lock (_gate)
        {
            return _file.Load(b => b is not null)?.FirstOrDefault() ?? new Cookbook();
        }
    }

    /// <summary>Changes the book.</summary>
    public void Change(Func<Cookbook, Cookbook> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        lock (_gate)
        {
            _file.Save([change(_file.Load(b => b is not null)?.FirstOrDefault() ?? new Cookbook())]);
        }
    }
}
