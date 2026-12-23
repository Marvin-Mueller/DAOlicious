using System.Text.Json;
using System.Text.Json.Serialization;

namespace DAOlicious.Web.Operations;

/// <summary>
/// What the browser measured on the last page views, per area: Largest
/// Contentful Paint, Interaction to Next Paint and Cumulative Layout Shift. Next to the server
/// time in <see cref="RequestTimings"/> this tells "the server is slow" from "the page is slow
/// to draw or to answer a tap". Holds no user data: only the area and three numbers, no ids,
/// no cookie, no third party. Kept for <see cref="DaysKept"/> days in a small JSON file on the
/// data volume, because with several deploys a day a household never reaches
/// <see cref="MinViews"/> in between.
/// </summary>
public sealed class WebVitals
{
    /// <summary>Readings kept per area and measure.</summary>
    public const int PerArea = 100;

    /// <summary>
    /// Days a reading is kept: long enough that a household's week reaches <see cref="MinViews"/>.
    /// </summary>
    public const int DaysKept = 7;

    /// <summary>
    /// Views an area needs before <see cref="Slow"/> names it. The 75th percentile of fewer
    /// is one or two slow views, not a slow page.
    /// </summary>
    public const int MinViews = 10;

    /// <summary>
    /// Only the newest views decide in <see cref="Slow"/>: a page made faster is off the list
    /// after about 15 views instead of when the old readings are gone.
    /// </summary>
    public const int JudgedViews = 20;

    /// <summary>The Core Web Vitals limit up to which LCP counts as good.</summary>
    public const double GoodLcpMs = 2500;

    /// <summary>The Core Web Vitals limit up to which INP counts as good.</summary>
    public const double GoodInpMs = 200;

    /// <summary>Bounds the memory and the file, whatever is reported.</summary>
    private const int MaxAreas = 40;

    /// <summary>A longer reading is not a slow page but a tab left open or a broken report.</summary>
    private const double MaxMs = 60_000;

    /// <summary>A larger shift sum is a broken report, not a page that jumps.</summary>
    private const double MaxShift = 10;

    private readonly Lock _gate = new();
    private readonly string _filePath;
    private readonly TimeProvider _time;
    private readonly Dictionary<string, Samples> _areas;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Reads what is kept and removes readings that got too old while nobody opened a page.</summary>
    /// <param name="filePath">The JSON file; a missing or broken file starts empty.</param>
    /// <param name="time">Clock for the day of a reading.</param>
    public WebVitals(string filePath, TimeProvider time)
    {
        _filePath = filePath;
        _time = time;
        _areas = Load(filePath);
        if (DropOld(Today()))
        {
            Save();
        }
    }

    /// <summary>
    /// Records one page view's report. Values out of range count as not measured, so one
    /// bad report cannot skew an area; a report without any usable value is dropped.
    /// </summary>
    /// <param name="area">The page's area (<see cref="RequestTimings.AreaOf"/>).</param>
    /// <param name="lcpMs">Largest Contentful Paint, if the browser measures it.</param>
    /// <param name="inpMs">Slowest interaction of the view, if there was one; 40 stands for "40 or faster".</param>
    /// <param name="cls">Layout shift without input, summed over the view.</param>
    /// <param name="cold">
    /// The page waited for the machine (<see cref="MachineWake"/>), or the server took so long that
    /// the service worker showed the stored copy: its LCP is kept apart and never makes an area
    /// slow. Taps and shifts happen afterwards and count as usual.
    /// </param>
    public void Record(string area, double? lcpMs, double? inpMs, double? cls, bool cold = false)
    {
        ArgumentNullException.ThrowIfNull(area);
        var lcp = InRange(lcpMs, MaxMs);
        var inp = InRange(inpMs, MaxMs);
        var shift = InRange(cls, MaxShift);
        if (lcp is null && inp is null && shift is null)
        {
            return;
        }

        var today = Today();
        lock (_gate)
        {
            _ = DropOld(today);
            if (!_areas.TryGetValue(area, out var samples))
            {
                if (_areas.Count >= MaxAreas)
                {
                    return;
                }

                samples = new Samples();
                _areas[area] = samples;
            }

            Add(cold ? samples.ColdLcp : samples.Lcp, today, lcp);
            Add(samples.Inp, today, inp);
            Add(samples.Cls, today, shift);

            // Every time, not now and then: the machine is suspended soon after the last view and
            // a deploy replaces it without a stop, so what is not on disk by then is lost.
            Save();
        }
    }

    /// <summary>Per area, the slowest (by LCP at the 75th percentile) first.</summary>
    public IReadOnlyList<VitalsStats> Areas()
    {
        lock (_gate)
        {
            _ = DropOld(Today());
            return [.. _areas
                .Select(a => new VitalsStats(a.Key, Stats(a.Value.Lcp), Stats(a.Value.Inp), Stats(a.Value.Cls), Stats(a.Value.ColdLcp)))
                .OrderByDescending(s => s.Lcp?.P75 ?? -1)
                .ThenBy(s => s.Area, StringComparer.Ordinal)];
        }
    }

    /// <summary>
    /// Areas whose LCP or INP is over the good limit at the 75th percentile of the last
    /// <see cref="JudgedViews"/> views, furthest over it first. The ops check raises its alarm
    /// from this list.
    /// </summary>
    public IReadOnlyList<SlowVital> Slow()
    {
        lock (_gate)
        {
            _ = DropOld(Today());
            return [.. _areas
                .SelectMany(a => new[] { Over(a.Key, "lcp", a.Value.Lcp, GoodLcpMs), Over(a.Key, "inp", a.Value.Inp, GoodInpMs) })
                .OfType<SlowVital>()
                .OrderByDescending(s => s.P75 / s.Limit)
                .ThenBy(s => s.Area, StringComparer.Ordinal)];
        }
    }

    private static SlowVital? Over(string area, string measure, Queue<Reading> readings, double limit) =>
        Stats(readings.TakeLast(JudgedViews)) is { Count: >= MinViews } stats && stats.P75 > limit
            ? new SlowVital(area, measure, stats.P75, limit, stats.Count)
            : null;

    private static double? InRange(double? value, double max) =>
        value is { } v && double.IsFinite(v) && v >= 0 && v <= max ? v : null;

    private DateOnly Today() => DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);

    private void Save() => _ = OpsJsonFile.Write(_filePath, _areas, Json);

    /// <summary>True when there was something to drop.</summary>
    private bool DropOld(DateOnly today)
    {
        var dropped = false;
        foreach (var (area, samples) in _areas)
        {
            var left = 0;
            foreach (var queue in samples.All)
            {
                while (queue.TryPeek(out var oldest) && oldest.Day <= today.AddDays(-DaysKept))
                {
                    _ = queue.Dequeue();
                    dropped = true;
                }

                left += queue.Count;
            }

            if (left == 0)
            {
                _ = _areas.Remove(area);
            }
        }

        return dropped;
    }

    private static Dictionary<string, Samples> Load(string filePath) =>
        new(
            (OpsJsonFile.Read<Dictionary<string, Samples?>>(filePath, Json) ?? [])
                .Where(a => a.Value is not null)
                .Select(a => KeyValuePair.Create(a.Key, a.Value!)),
            StringComparer.Ordinal);

    private static void Add(Queue<Reading> queue, DateOnly day, double? value)
    {
        if (value is not { } v)
        {
            return;
        }

        if (queue.Count == PerArea)
        {
            _ = queue.Dequeue();
        }

        queue.Enqueue(new Reading(day, v));
    }

    /// <summary>
    /// The 75th percentile is what Core Web Vitals judge a page by; the worst reading shows
    /// whether a few views pull it up.
    /// </summary>
    private static MeasureStats? Stats(IEnumerable<Reading> values)
    {
        var sorted = values.Select(r => r.Value).Order().ToArray();
        if (sorted.Length == 0)
        {
            return null;
        }

        var p75 = sorted[Math.Clamp((int)Math.Ceiling(0.75 * sorted.Length) - 1, 0, sorted.Length - 1)];
        return new MeasureStats(sorted.Length, Math.Round(p75, 3), Math.Round(sorted[^1], 3));
    }

    private sealed class Samples
    {
        public Queue<Reading> Lcp { get; init => field = value ?? []; } = [];

        public Queue<Reading> ColdLcp { get; init => field = value ?? []; } = [];

        public Queue<Reading> Inp { get; init => field = value ?? []; } = [];

        public Queue<Reading> Cls { get; init => field = value ?? []; } = [];

        [JsonIgnore]
        public IEnumerable<Queue<Reading>> All => [Lcp, ColdLcp, Inp, Cls];
    }

    private readonly record struct Reading(DateOnly Day, double Value);
}

/// <summary>One measure of one area: how many views reported it, 75th percentile, worst.</summary>
public sealed record MeasureStats(int Count, double P75, double Max);

/// <summary>Browser measures of one page area; a measure no view reported is null.</summary>
/// <param name="Area">The page's area.</param>
/// <param name="Lcp">Largest Contentful Paint of loads the server answered without a wait.</param>
/// <param name="Inp">Slowest interaction.</param>
/// <param name="Cls">Summed layout shift.</param>
/// <param name="ColdLcp">Largest Contentful Paint of loads that waited for the machine or the connection.</param>
public sealed record VitalsStats(string Area, MeasureStats? Lcp, MeasureStats? Inp, MeasureStats? Cls, MeasureStats? ColdLcp);

/// <summary>One measure of one area that is over its good limit.</summary>
/// <param name="Area">The page's area.</param>
/// <param name="Measure"><c>lcp</c> or <c>inp</c>.</param>
/// <param name="P75">The 75th percentile in ms.</param>
/// <param name="Limit">The good limit it is over, in ms.</param>
/// <param name="Count">Views judged, at most <see cref="WebVitals.JudgedViews"/>.</param>
public sealed record SlowVital(string Area, string Measure, double P75, double Limit, int Count);

/// <summary>One page view's report as the browser posts it to <c>/ops/vitals</c>.</summary>
/// <param name="Path">The page's path, reduced to its area on the server.</param>
/// <param name="Lcp">Largest Contentful Paint in ms.</param>
/// <param name="Inp">Slowest interaction in ms.</param>
/// <param name="Cls">Summed layout shift.</param>
/// <param name="Launch">Set instead of the measures when the installed app was opened.</param>
/// <param name="Cold">The page came with <see cref="MachineWake.Mark"/>, from the server or the service worker.</param>
public sealed record VitalsReport(string? Path, double? Lcp, double? Inp, double? Cls, LaunchReport? Launch = null, bool Cold = false);

/// <summary>Where the time of one opening of the installed app went, in ms from the tap.</summary>
/// <param name="Ttfb">Until the first byte of the page (a waking machine and the network).</param>
/// <param name="Fcp">Until the first paint (before it, the phone shows an empty screen).</param>
/// <param name="Ready">Until the page and its scripts were ready.</param>
/// <param name="Type">The browser's navigation type: <c>navigate</c> or <c>reload</c>.</param>
public sealed record LaunchReport(double? Ttfb, double? Fcp, double? Ready, string? Type);
