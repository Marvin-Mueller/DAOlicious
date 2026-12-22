using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Household;

/// <summary>
/// The folder that holds one household's data files (lists, plans, notes …) and the one
/// lock every store of that household takes before it reads or writes (ADR 0027). Stores
/// that share the gate can be changed together in one step, and a later second household
/// gets a folder of its own with the same file names.
/// </summary>
public sealed class HouseholdFolder
{
    /// <summary>Creates the folder handle; the directory itself is created on the first write.</summary>
    /// <param name="directory">Directory of the household's data files.</param>
    public HouseholdFolder(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory = Path.GetFullPath(directory);
    }

    /// <summary>Absolute path of the household's directory.</summary>
    public string Directory { get; }

    /// <summary>
    /// The household's lock. Re-entrant, so a step that changes several stores can hold it
    /// around all of them while each store takes it again inside.
    /// </summary>
    public Lock Gate { get; } = new();

    /// <summary>Raised by every write of a store in this folder; open pages follow it (ADR 0089).</summary>
    public HouseholdStamp Stamp { get; } = new();

    /// <summary>Full path of a data file of this household.</summary>
    /// <param name="fileName">File name without directory, e.g. <c>meal-plan.json</c>.</param>
    public string PathOf(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        return IsPlainFileName(fileName)
            ? Path.Combine(Directory, fileName)
            : throw new ArgumentException("A plain file name is expected, without directories.", nameof(fileName));
    }

    /// <summary>No directory part: both separators on every OS, so <c>sub\x.json</c> is refused on Linux too.</summary>
    private static bool IsPlainFileName(string fileName) =>
        fileName is not ("." or "..")
        && fileName.IndexOfAny(['/', '\\', .. Path.GetInvalidFileNameChars()]) < 0;

    /// <summary>A JSON list file of this household (the caller holds <see cref="Gate"/> around every use).</summary>
    internal JsonListFile<T> ListFile<T>(string fileName) => new(PathOf(fileName), Stamp);
}
