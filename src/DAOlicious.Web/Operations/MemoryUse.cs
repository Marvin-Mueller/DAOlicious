using System.Globalization;

namespace DAOlicious.Web.Operations;

/// <summary>A process and the memory it holds itself (<c>VmRSS</c>).</summary>
public sealed record ProcessUse(string Name, long Bytes);

/// <summary>
/// What held the machine's memory at one moment. <paramref name="BalloonBytes"/> is memory the
/// host took back from the machine: a virtual machine sees it as used, although no process
/// holds it, so without this number the app gets the blame (ADR 0009).
/// </summary>
/// <param name="BalloonBytes">Null where the system does not say.</param>
/// <param name="Processes">The largest processes, by name only: a command line can hold a link or an id.</param>
/// <param name="Job">The kind of the import job that ran, null when none did.</param>
public sealed record MemoryUse(long? BalloonBytes, IReadOnlyList<ProcessUse> Processes, string? Job)
{
    private const int Largest = 4;

    /// <summary>Reads the machine the app runs on; without Linux's <c>/proc</c> everything is empty.</summary>
    /// <param name="job">The running job's kind.</param>
    public static MemoryUse OfMachine(string? job) => new(ReadBalloon(), ReadProcesses(), job);

    /// <summary>The memory the host holds back right now, or null.</summary>
    internal static long? ReadBalloon()
    {
        try
        {
            return ParseBalloon(File.ReadLines("/proc/vmstat"), Environment.SystemPageSize);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// <c>/proc/vmstat</c> only counts pages ever taken and ever given back; the difference is held now.
    /// </summary>
    internal static long? ParseBalloon(IEnumerable<string> vmstat, int pageSize)
    {
        var counters = vmstat.ToList();
        return (Pages(counters, "balloon_inflate") - Pages(counters, "balloon_deflate")) * pageSize;
    }

    /// <summary>Name and memory from a <c>/proc/…/status</c> file; null for a kernel thread, which has none.</summary>
    internal static ProcessUse? ParseProcess(IEnumerable<string> status)
    {
        string? name = null;
        foreach (var line in status)
        {
            if (line.StartsWith("Name:", StringComparison.Ordinal))
            {
                name = line["Name:".Length..].Trim();
            }
            else if (line.StartsWith("VmRSS:", StringComparison.Ordinal))
            {
                return name is not null
                    && line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries) is [_, var kib, ..]
                    && long.TryParse(kib, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                        ? new ProcessUse(name, value * 1024)
                        : null;
            }
        }

        return null;
    }

    private static long? Pages(List<string> counters, string name) =>
        counters.Find(l => l.StartsWith(name + ' ', StringComparison.Ordinal)) is { } line
        && long.TryParse(line.AsSpan(name.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var pages)
            ? pages
            : null;

    private static IReadOnlyList<ProcessUse> ReadProcesses()
    {
        try
        {
            return
            [
                .. Directory.EnumerateDirectories("/proc")
                    .Where(static d => char.IsAsciiDigit(Path.GetFileName(d)[0]))
                    .Select(ReadProcess)
                    .OfType<ProcessUse>()
                    .OrderByDescending(static p => p.Bytes)
                    .Take(Largest),
            ];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Null also for a process that ended since the folder was listed.</summary>
    private static ProcessUse? ReadProcess(string folder)
    {
        try
        {
            return ParseProcess(File.ReadLines(Path.Combine(folder, "status")));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
