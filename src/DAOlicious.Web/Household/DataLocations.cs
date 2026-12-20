namespace DAOlicious.Web.Household;

/// <summary>
/// Where the shared recipe DB and household one's files live (ADR 0027, ADR 0036), read once
/// from configuration at start-up.
/// </summary>
/// <param name="DbConfigPath">The DB path as configured; the importer resolves it the same way.</param>
/// <param name="DbPath">Absolute path of the recipe DB.</param>
/// <param name="ProfilesPath">Path of household one's people file.</param>
/// <param name="Home">Household one's folder, with the one lock its stores share.</param>
public sealed record DataLocations(string DbConfigPath, string DbPath, string ProfilesPath, HouseholdFolder Home)
{
    /// <summary>Folder of the recipe DB (the data volume).</summary>
    public string DataDir => Path.GetDirectoryName(DbPath)!;

    /// <summary>Path of household one's groups file.</summary>
    public string GroupsPath => Home.PathOf(HouseholdStores.GroupsFileName);

    /// <summary>Reads <c>Daolicious:DbPath</c> and <c>Daolicious:ProfilesPath</c>; the people live next to the DB unless set.</summary>
    public static DataLocations From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var dbConfigPath = configuration["Daolicious:DbPath"] ?? "data/recipes.db";
        // A relative path starts at the repository root, five levels above bin/Debug/net11.0/.
        var dbPath = Path.IsPathRooted(dbConfigPath)
            ? dbConfigPath
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", dbConfigPath));
        var profilesPath = configuration["Daolicious:ProfilesPath"];
        profilesPath = string.IsNullOrWhiteSpace(profilesPath)
            ? Path.Combine(Path.GetDirectoryName(dbPath)!, "profiles.json")
            : profilesPath;
        return new(dbConfigPath, dbPath, profilesPath, new HouseholdFolder(Path.GetDirectoryName(Path.GetFullPath(profilesPath))!));
    }
}
