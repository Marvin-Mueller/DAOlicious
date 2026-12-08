using DAOlicious.Web.Household;

namespace DAOlicious.Web.Operations;

/// <summary>
/// Where one household's data files are (ADR 0036, decision 9): backup, export and restore
/// read and write exactly these, so a household never sees another one's files.
/// </summary>
/// <param name="Id">The household's id (<see cref="HouseholdRegistry.HomeId"/> for household one).</param>
/// <param name="Directory">The household's folder (ADR 0027).</param>
/// <param name="ProfilesPath">Its people file (<c>profiles.json</c> unless configured).</param>
public sealed record HouseholdFiles(string Id, string Directory, string ProfilesPath)
{
    /// <summary>Name of the people file inside a bundle or ZIP, whatever it is called on disk.</summary>
    public const string ProfilesEntry = "profiles.json";

    /// <summary>Folder of further households inside household one's folder and inside the backup bundle.</summary>
    public const string HouseholdsFolder = "households";

    /// <summary>Its saved groups.</summary>
    public string GroupsPath => Path.Combine(Directory, HouseholdStores.GroupsFileName);

    /// <summary>The files of a household's stores.</summary>
    public static HouseholdFiles Of(HouseholdStores household)
    {
        ArgumentNullException.ThrowIfNull(household);
        return new(household.Id, household.Folder.Directory, household.Folder.PathOf(household.ProfilesFileName));
    }

    /// <summary>Household one's files as the start-up configuration names them.</summary>
    public static HouseholdFiles Of(OpsPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var profiles = Path.GetFullPath(paths.ProfilesPath);
        return new(HouseholdRegistry.HomeId, Path.GetDirectoryName(profiles)!, profiles);
    }

    /// <summary>
    /// Every data file of the household as (name in a bundle or ZIP, path on disk): people,
    /// groups and <see cref="DataFiles.NextToProfiles"/>, whether the file exists or not.
    /// </summary>
    public IEnumerable<(string Name, string Path)> All()
    {
        yield return (ProfilesEntry, ProfilesPath);
        yield return (HouseholdStores.GroupsFileName, GroupsPath);
        foreach (var name in DataFiles.NextToProfiles)
        {
            yield return (name, Path.Combine(Directory, name));
        }
    }

    /// <summary>Path on disk of a file named as in <see cref="All"/>.</summary>
    public string PathOf(string name) => name switch
    {
        ProfilesEntry => ProfilesPath,
        _ => Path.Combine(Directory, name),
    };
}
