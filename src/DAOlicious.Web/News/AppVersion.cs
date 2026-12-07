namespace DAOlicious.Web.News;

/// <summary>
/// The version shown under "Help": the newest changelog version (the release date users see
/// under "News") and the short commit it was built from. The commit comes from the deploy
/// (<c>DAOLICIOUS_VERSION</c>, ops/OpsPaths); locally it is "dev".
/// </summary>
public static class AppVersion
{
    private const int ShortLength = 7;

    /// <summary>
    /// Short form of a deployed commit: "5b98a89" for a full SHA, "rollback-5b98a89" for a
    /// rollback, anything else (e.g. "dev") unchanged.
    /// </summary>
    public static string ShortCommit(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return "dev";
        }

        var dash = version.LastIndexOf('-', StringComparison.Ordinal);
        var (prefix, sha) = dash >= 0 ? (version[..(dash + 1)], version[(dash + 1)..]) : ("", version);
        return sha.Length > ShortLength && sha.All(char.IsAsciiHexDigit)
            ? prefix + sha[..ShortLength]
            : version;
    }
}
