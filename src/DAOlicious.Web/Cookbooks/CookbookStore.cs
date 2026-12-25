using DAOlicious.Web.Household;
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
public sealed record Cookbook(
    string? Title = null, string? Dedication = null, string? Design = null, bool Gift = false, IReadOnlyList<string>? LeftOut = null, string? Cover = null)
{
    /// <summary>Longest name.</summary>
    public const int MaxTitle = 60;

    /// <summary>Longest dedication.</summary>
    public const int MaxDedication = 140;

    /// <summary>The design that suits its words, unless another one is picked.</summary>
    public MenuDesign SuggestedDesign => MenuDesign.Suggest($"{Title} {Dedication}", null);

    /// <summary>The design it is printed in.</summary>
    /// <param name="own">The household's own designs.</param>
    public MenuDesign DesignFrom(IReadOnlyList<MenuDesign> own) => MenuDesign.Find(Design, own) ?? SuggestedDesign;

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
