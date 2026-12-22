namespace DAOlicious.Web.Operations;

/// <summary>
/// The last openings of the installed app as their browsers measured them, newest first, in
/// memory only. A start that shows an empty screen for long is either the machine waking up,
/// the network, or the page's own files; the three times of a reading tell which. Holds no
/// user data: the area, the server's clock and three numbers. Lost on restart, on purpose.
/// </summary>
public sealed class AppLaunches(TimeProvider time)
{
    /// <summary>Readings kept.</summary>
    public const int Kept = 30;

    /// <summary>A longer reading is a broken report, not a slow start.</summary>
    private const double MaxMs = 120_000;

    private readonly Lock _gate = new();
    private readonly LinkedList<AppLaunch> _launches = [];

    /// <summary>Records one opening; a report without any usable time is dropped.</summary>
    public void Record(string area, LaunchReport report)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(report);
        var (ttfb, fcp, ready) = (InRange(report.Ttfb), InRange(report.Fcp), InRange(report.Ready));
        if (ttfb is null && fcp is null && ready is null)
        {
            return;
        }

        var type = report.Type is "navigate" or "reload" ? report.Type : null;
        lock (_gate)
        {
            _ = _launches.AddFirst(new AppLaunch(time.GetUtcNow(), area, ttfb, fcp, ready, type));
            if (_launches.Count > Kept)
            {
                _launches.RemoveLast();
            }
        }
    }

    /// <summary>The kept openings, newest first.</summary>
    public IReadOnlyList<AppLaunch> Recent()
    {
        lock (_gate)
        {
            return [.. _launches];
        }
    }

    private static double? InRange(double? value) =>
        value is { } v && double.IsFinite(v) && v >= 0 && v <= MaxMs ? Math.Round(v) : null;
}

/// <summary>One opening of the installed app: when the report came, the page area and its times in ms.</summary>
public sealed record AppLaunch(DateTimeOffset At, string Area, double? Ttfb, double? Fcp, double? Ready, string? Type);
