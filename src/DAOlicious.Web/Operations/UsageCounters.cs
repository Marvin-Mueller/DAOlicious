using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Routing.Patterns;

namespace DAOlicious.Web.Operations;

/// <summary>
/// How often each page is opened and each action is used, counted per calendar month (UTC)
/// for <c>/ops/status</c>, so features nobody uses can be merged or hidden on evidence.
/// A key is the HTTP method and the route template (<c>GET /recipes/{id}</c>), never the
/// filled-in path: no ids, no household, no person, no cookie. Kept in a small JSON file on
/// the data volume; writing never throws, monitoring must not take the app down.
/// </summary>
/// <param name="filePath">The JSON file; a missing or broken file starts from zero.</param>
/// <param name="time">Clock for months and saving.</param>
public sealed class UsageCounters(string filePath, TimeProvider time)
{
    /// <summary>Months kept, the current one included: a quarter's review always sees a full year.</summary>
    public const int MonthsKept = 13;

    /// <summary>Bounds the file should the routes ever grow without limit.</summary>
    public const int MaxKeysPerMonth = 400;

    /// <summary>Unsaved counts are written at most this often (and when the app stops).</summary>
    public static readonly TimeSpan SaveEvery = TimeSpan.FromMinutes(10);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _filePath = filePath;
    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private readonly Lock _gate = new();
    private readonly SortedDictionary<string, Dictionary<string, long>> _months = new(Load(filePath), StringComparer.Ordinal);
    private DateTimeOffset _savedAt = time.GetUtcNow();
    private bool _dirty;

    /// <summary>The counter key of a route: method and template, the template with a leading slash.</summary>
    public static string KeyOf(string method, RoutePattern pattern)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(pattern);
        var raw = pattern.RawText ?? "/";
        return method.ToUpperInvariant() + " " + (raw.StartsWith('/', StringComparison.Ordinal) ? raw : "/" + raw);
    }

    /// <summary>Counts one use of <paramref name="key"/> in the current month.</summary>
    public void Record(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var now = _time.GetUtcNow();
        var month = MonthOf(now);
        lock (_gate)
        {
            if (!_months.TryGetValue(month, out var counts))
            {
                counts = [with(StringComparer.Ordinal)];
                _months[month] = counts;
                while (_months.Count > MonthsKept)
                {
                    _ = _months.Remove(_months.Keys.First());
                }
            }

            if (counts.TryGetValue(key, out var count))
            {
                counts[key] = count + 1;
            }
            else if (counts.Count < MaxKeysPerMonth)
            {
                counts[key] = 1;
            }
            else
            {
                return;
            }

            _dirty = true;
            if (now - _savedAt >= SaveEvery)
            {
                Save(now);
            }
        }
    }

    /// <summary>Writes unsaved counts now (called when the app stops).</summary>
    public void Flush()
    {
        lock (_gate)
        {
            if (_dirty)
            {
                Save(_time.GetUtcNow());
            }
        }
    }

    /// <summary>Per month, newest first; within a month the most used first.</summary>
    public IReadOnlyList<UsageMonth> Months()
    {
        lock (_gate)
        {
            return [.. _months.Reverse().Select(m => new UsageMonth(
                m.Key,
                m.Value.Values.Sum(),
                [.. m.Value.OrderByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.Ordinal).Select(c => new UsageCount(c.Key, c.Value))]))];
        }
    }

    /// <summary>
    /// The routes of <paramref name="known"/> that no kept month counted, sorted: the
    /// candidates for merging or hiding. Counted keys the app no longer has are not listed.
    /// </summary>
    public IReadOnlyList<string> NeverUsed(IEnumerable<string> known)
    {
        ArgumentNullException.ThrowIfNull(known);
        lock (_gate)
        {
            return [.. known
                .Distinct(StringComparer.Ordinal)
                .Where(k => !_months.Values.Any(m => m.ContainsKey(k)))
                .Order(StringComparer.Ordinal)];
        }
    }

    private static string MonthOf(DateTimeOffset time) =>
        time.UtcDateTime.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    private void Save(DateTimeOffset now)
    {
        // Not written (disk full or read-only): the counts stay in memory and the next save tries again.
        _dirty = !OpsJsonFile.Write(_filePath, _months, Json);
        _savedAt = now;
    }

    private static Dictionary<string, Dictionary<string, long>> Load(string filePath) =>
        (OpsJsonFile.Read<Dictionary<string, Dictionary<string, long>>>(filePath, Json) ?? [])
            .Where(m => m.Value is not null)
            .ToDictionary(m => m.Key, m => new Dictionary<string, long>(m.Value, StringComparer.Ordinal), StringComparer.Ordinal);
}

/// <summary>Feeds <see cref="UsageCounters"/> from the request pipeline and lists the routes it can count.</summary>
public static class UsageCounting
{
    private static readonly string[] Methods = ["GET", "POST", "PUT", "PATCH", "DELETE"];

    /// <summary>
    /// Counts a finished request by a person that a route answered: pages, posts and API
    /// calls alike, never static files, probes, failures or the automated checks.
    /// </summary>
    /// <param name="counters">Where the count goes.</param>
    /// <param name="context">The finished request.</param>
    /// <param name="area">Its area (<see cref="RequestTimings.AreaOf"/>).</param>
    /// <param name="byPerson">False for the agent key (ADR 0038).</param>
    public static void Count(UsageCounters counters, HttpContext context, string area, bool byPerson)
    {
        ArgumentNullException.ThrowIfNull(counters);
        ArgumentNullException.ThrowIfNull(context);
        if (byPerson
            && !IsPrefetch(context.Request)
            && IsUse(context, area)
            && context.GetEndpoint() is RouteEndpoint endpoint)
        {
            counters.Record(UsageCounters.KeyOf(context.Request.Method, endpoint.RoutePattern));
        }
    }

    /// <summary>
    /// A page a person got to see: no form post, no data for the app, no redirect, no copy
    /// stored ahead, not the sign-in page and not the automated checks.
    /// </summary>
    /// <param name="context">The request, its response about to start.</param>
    /// <param name="area">Its area (<see cref="RequestTimings.AreaOf"/>).</param>
    public static bool IsOpenedPage(HttpContext context, string area)
    {
        ArgumentNullException.ThrowIfNull(context);
        return HttpMethods.IsGet(context.Request.Method)
            && context.Response.StatusCode is >= 200 and < 300
            && !IsExcluded(area)
            && !IsPrefetch(context.Request)
            && context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>() is not null
            && !Security.AgentAccessMiddleware.IsAgent(context);
    }

    /// <summary>True when the app has a page in this area, so made-up paths can be told apart.</summary>
    /// <param name="endpoints">The app's routes.</param>
    /// <param name="area">The area to look for (<see cref="RequestTimings.AreaOf"/>).</param>
    public static bool HasPage(EndpointDataSource endpoints, string area)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        return !IsExcluded(area) && endpoints.Endpoints
            .OfType<RouteEndpoint>()
            .Any(e => e.Metadata.GetMetadata<ComponentTypeMetadata>() is not null && AreaOf(e.RoutePattern) == area);
    }

    private static string? AreaOf(RoutePattern pattern) =>
        RequestTimings.AreaOf(new PathString("/" + (pattern.RawText ?? "").TrimStart('/')));

    /// <summary>
    /// A page that answered, or an action that went through: the app's form posts end in a
    /// redirect (302 as well as 303), so any redirect of a non-GET request counts, unless it
    /// sends the person to sign in. Sign-in and invite pages are not features.
    /// </summary>
    private static bool IsUse(HttpContext context, string area)
    {
        var status = context.Response.StatusCode;
        return !IsExcluded(area)
            && (status is (>= 200 and < 300) or StatusCodes.Status303SeeOther
                || (status is >= 300 and < 400
                    && !HttpMethods.IsGet(context.Request.Method)
                    && !HttpMethods.IsHead(context.Request.Method)
                    && RequestTimings.AreaOf(new PathString(LocationPath(context.Response))) is not ("/sign-in" or "/invite")));
    }

    private static string LocationPath(HttpResponse response)
    {
        var location = response.Headers.Location.ToString();
        // On Unix a rooted path parses as an absolute file URI that keeps the query escaped
        // in its path, so rooted paths never go through Uri.
        return location switch
        {
            ['/', '/', ..] => HttpPath(location),
            ['/', ..] => location.Split('?', '#')[0],
            _ => HttpPath(location),
        };
    }

    private static string HttpPath(string location) =>
        Uri.TryCreate(location, UriKind.Absolute, out var absolute)
            && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps)
                ? absolute.AbsolutePath
                : "/";

    private static bool IsExcluded(string? area) => area is null or "/sign-in" or "/invite" or "/not-found" or Pwa.LiveEndpoints.LivePath;

    /// <summary>
    /// A page stored ahead of time (the service worker's offline copies, the browser's
    /// speculative loads), which nobody has opened yet.
    /// </summary>
    public static bool IsPrefetch(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Headers["Purpose"].ToString().Contains("prefetch", StringComparison.OrdinalIgnoreCase)
            || request.Headers["Sec-Purpose"].ToString().Contains("prefetch", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Every route a person can use, as counter keys. A route that answers both GET and POST
    /// (a page with forms) is listed by its GET only: opening it is the use that matters.
    /// </summary>
    public static IEnumerable<string> Known(EndpointDataSource endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        return KnownKeys(endpoints);
    }

    private static IEnumerable<string> KnownKeys(EndpointDataSource endpoints)
    {
        foreach (var endpoint in endpoints.Endpoints.OfType<RouteEndpoint>())
        {
            if (IsExcluded(AreaOf(endpoint.RoutePattern))
                || (endpoint.RoutePattern.RawText ?? "/").Equals("/Error", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET"];
            var listed = methods.Contains("GET", StringComparer.OrdinalIgnoreCase)
                ? ["GET"]
                : methods.Where(m => Methods.Contains(m, StringComparer.OrdinalIgnoreCase));
            foreach (var method in listed)
            {
                yield return UsageCounters.KeyOf(method, endpoint.RoutePattern);
            }
        }
    }
}

/// <summary>One month of counts.</summary>
/// <param name="Month">Calendar month, <c>yyyy-MM</c> (UTC).</param>
/// <param name="Total">All counted uses of the month.</param>
/// <param name="Counts">Per route, the most used first.</param>
public sealed record UsageMonth(string Month, long Total, IReadOnlyList<UsageCount> Counts);

/// <summary>How often one route was used.</summary>
/// <param name="Key">Method and route template, e.g. <c>POST /week/plan</c>.</param>
/// <param name="Count">Uses in the month.</param>
public sealed record UsageCount(string Key, long Count);
