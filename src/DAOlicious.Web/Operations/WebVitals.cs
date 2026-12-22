namespace DAOlicious.Web.Operations;

/// <summary>
/// What the browser measured on the last page views, per area, in memory only: Largest
/// Contentful Paint, Interaction to Next Paint and Cumulative Layout Shift. Next to the server
/// time in <see cref="RequestTimings"/> this tells "the server is slow" from "the page is slow
/// to draw or to answer a tap". Holds no user data: only the area and three numbers, no ids,
/// no cookie, no third party. Lost on restart, on purpose.
/// </summary>
public sealed class WebVitals
{
    /// <summary>Readings kept per area and measure.</summary>
    public const int PerArea = 100;

    /// <summary>
    /// Views an area needs before <see cref="Slow"/> names it. The 75th percentile of fewer
    /// is one or two slow views (a machine that had to wake up), not a slow page.
    /// </summary>
    public const int MinViews = 10;

    /// <summary>The Core Web Vitals limit up to which LCP counts as good.</summary>
    public const double GoodLcpMs = 2500;

    /// <summary>The Core Web Vitals limit up to which INP counts as good.</summary>
    public const double GoodInpMs = 200;

    /// <summary>Bounds the memory when something posts many made-up paths.</summary>
    private const int MaxAreas = 40;

    /// <summary>A longer reading is not a slow page but a tab left open or a broken report.</summary>
    private const double MaxMs = 60_000;

    /// <summary>A larger shift sum is a broken report, not a page that jumps.</summary>
    private const double MaxShift = 10;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Samples> _areas = [with(StringComparer.Ordinal)];

    /// <summary>
    /// Records one page view's report. Values out of range count as not measured, so one
    /// bad report cannot skew an area; a report without any usable value is dropped.
    /// </summary>
    /// <param name="area">The page's area (<see cref="RequestTimings.AreaOf"/>).</param>
    /// <param name="lcpMs">Largest Contentful Paint, if the browser measures it.</param>
    /// <param name="inpMs">Slowest interaction of the view, if there was one; 40 stands for "40 or faster".</param>
    /// <param name="cls">Layout shift without input, summed over the view.</param>
    public void Record(string area, double? lcpMs, double? inpMs, double? cls)
    {
        ArgumentNullException.ThrowIfNull(area);
        var lcp = InRange(lcpMs, MaxMs);
        var inp = InRange(inpMs, MaxMs);
        var shift = InRange(cls, MaxShift);
        if (lcp is null && inp is null && shift is null)
        {
            return;
        }

        lock (_gate)
        {
            if (!_areas.TryGetValue(area, out var samples))
            {
                if (_areas.Count >= MaxAreas)
                {
                    return;
                }

                samples = new Samples();
                _areas[area] = samples;
            }

            Add(samples.Lcp, lcp);
            Add(samples.Inp, inp);
            Add(samples.Cls, shift);
        }
    }

    /// <summary>Per area, the slowest (by LCP at the 75th percentile) first.</summary>
    public IReadOnlyList<VitalsStats> Areas()
    {
        lock (_gate)
        {
            return [.. _areas
                .Select(a => new VitalsStats(a.Key, Stats(a.Value.Lcp), Stats(a.Value.Inp), Stats(a.Value.Cls)))
                .OrderByDescending(s => s.Lcp?.P75 ?? -1)
                .ThenBy(s => s.Area, StringComparer.Ordinal)];
        }
    }

    /// <summary>
    /// Areas whose LCP or INP stays over the good limit at the 75th percentile, furthest over
    /// it first. The ops check raises its alarm from this list.
    /// </summary>
    public IReadOnlyList<SlowVital> Slow() =>
        [.. Areas()
            .SelectMany(a => new[] { Over(a.Area, "lcp", a.Lcp, GoodLcpMs), Over(a.Area, "inp", a.Inp, GoodInpMs) })
            .OfType<SlowVital>()
            .OrderByDescending(s => s.P75 / s.Limit)
            .ThenBy(s => s.Area, StringComparer.Ordinal)];

    private static SlowVital? Over(string area, string measure, MeasureStats? stats, double limit) =>
        stats is { Count: >= MinViews } && stats.P75 > limit
            ? new SlowVital(area, measure, stats.P75, limit, stats.Count)
            : null;

    private static double? InRange(double? value, double max) =>
        value is { } v && double.IsFinite(v) && v >= 0 && v <= max ? v : null;

    private static void Add(Queue<double> queue, double? value)
    {
        if (value is not { } v)
        {
            return;
        }

        if (queue.Count == PerArea)
        {
            _ = queue.Dequeue();
        }

        queue.Enqueue(v);
    }

    /// <summary>
    /// The 75th percentile is what Core Web Vitals judge a page by; the worst reading shows
    /// whether a few views pull it up.
    /// </summary>
    private static MeasureStats? Stats(Queue<double> values)
    {
        if (values.Count == 0)
        {
            return null;
        }

        var sorted = values.Order().ToArray();
        var p75 = sorted[Math.Clamp((int)Math.Ceiling(0.75 * sorted.Length) - 1, 0, sorted.Length - 1)];
        return new MeasureStats(sorted.Length, Math.Round(p75, 3), Math.Round(sorted[^1], 3));
    }

    private sealed class Samples
    {
        public Queue<double> Lcp { get; } = new(PerArea);

        public Queue<double> Inp { get; } = new(PerArea);

        public Queue<double> Cls { get; } = new(PerArea);
    }
}

/// <summary>One measure of one area: how many views reported it, 75th percentile, worst.</summary>
public sealed record MeasureStats(int Count, double P75, double Max);

/// <summary>Browser measures of one page area; a measure no view reported is null.</summary>
public sealed record VitalsStats(string Area, MeasureStats? Lcp, MeasureStats? Inp, MeasureStats? Cls);

/// <summary>One measure of one area that is over its good limit.</summary>
/// <param name="Area">The page's area.</param>
/// <param name="Measure"><c>lcp</c> or <c>inp</c>.</param>
/// <param name="P75">The 75th percentile in ms.</param>
/// <param name="Limit">The good limit it is over, in ms.</param>
/// <param name="Count">Views that reported the measure.</param>
public sealed record SlowVital(string Area, string Measure, double P75, double Limit, int Count);

/// <summary>One page view's report as the browser posts it to <c>/ops/vitals</c>.</summary>
/// <param name="Path">The page's path, reduced to its area on the server.</param>
/// <param name="Lcp">Largest Contentful Paint in ms.</param>
/// <param name="Inp">Slowest interaction in ms.</param>
/// <param name="Cls">Summed layout shift.</param>
/// <param name="Launch">Set instead of the measures when the installed app was opened.</param>
public sealed record VitalsReport(string? Path, double? Lcp, double? Inp, double? Cls, LaunchReport? Launch = null);

/// <summary>Where the time of one opening of the installed app went, in ms from the tap.</summary>
/// <param name="Ttfb">Until the first byte of the page (a waking machine and the network).</param>
/// <param name="Fcp">Until the first paint (before it, the phone shows an empty screen).</param>
/// <param name="Ready">Until the page and its scripts were ready.</param>
/// <param name="Type">The browser's navigation type: <c>navigate</c> or <c>reload</c>.</param>
public sealed record LaunchReport(double? Ttfb, double? Fcp, double? Ready, string? Type);
