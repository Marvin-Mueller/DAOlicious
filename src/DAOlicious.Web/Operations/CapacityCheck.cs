namespace DAOlicious.Web.Operations;

/// <summary>
/// How full the one Fly machine is (wish 17f stage 3, ADR 0036 decision 10): further
/// households against the sign-up limit and the data volume's use. Pure; <c>/ops/status</c>
/// reports it so the live check and the maintainer see early when the machine gets tight. It never
/// adds machines or volume: that stays the maintainer's decision.
/// </summary>
/// <param name="Households">Further households that exist (household one not counted).</param>
/// <param name="HouseholdLimit">Most further households (<see cref="Household.SignUpLimits.Households"/>).</param>
/// <param name="FreeBytes">Free bytes on the data volume; null when unknown.</param>
/// <param name="TotalBytes">Size of the data volume; null when unknown.</param>
public sealed record CapacityCheck(int Households, int HouseholdLimit, long? FreeBytes, long? TotalBytes)
{
    /// <summary>Share in percent from which a part counts as tight.</summary>
    public const int TightPercent = 80;

    /// <summary>Further households in percent of the limit (100 when the limit is 0).</summary>
    public int HouseholdPercent => HouseholdLimit <= 0 ? 100 : Percent(Households, HouseholdLimit);

    /// <summary>Used share of the data volume in percent; null when its size is unknown.</summary>
    public int? DiskUsedPercent => (FreeBytes, TotalBytes) is ({ } free, > 0 and var total)
        ? Percent(Math.Max(0, total - free), total)
        : null;

    /// <summary>The households are close to the limit.</summary>
    public bool HouseholdsTight => HouseholdPercent >= TightPercent;

    /// <summary>The data volume is close to full.</summary>
    public bool DiskTight => DiskUsedPercent >= TightPercent;

    /// <summary>Either part is tight: time for the maintainer to look (raise a limit, clean up, or decide on more volume).</summary>
    public bool Tight => HouseholdsTight || DiskTight;

    private static int Percent(long part, long whole) => (int)Math.Min(100, Math.Round(100.0 * part / whole, MidpointRounding.AwayFromZero));
}

/// <summary>Size of a folder on disk, for the households overview in <c>/ops/status</c>.</summary>
public static class FolderSize
{
    /// <summary>Bytes of every file below <paramref name="dir"/>; 0 when it is missing or unreadable.</summary>
    public static long Of(string dir)
    {
        try
        {
            return Directory.Exists(dir)
                ? new DirectoryInfo(dir).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Sum(f => f.Length)
                : 0;
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }
}
