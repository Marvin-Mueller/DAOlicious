using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Import;

/// <summary>
/// Stable recipe ID of a recipe page on any website other than Chefkoch:
/// <c>web-&lt;first 16 hex digits of SHA-256(canonical URL)&gt;</c>.
///
/// Mirrors <c>canonical_url</c> and <c>recipe_id_for_url</c> in
/// <c>ingest/daolicious_ingest/scrape_web.py</c>, so the Verdict API finds a recipe the
/// ingest stored without importing it again. Parity is pinned by the shared fixture
/// <c>ingest/tests/fixtures/web_recipe_ids.json</c>, which both test suites read.
/// Pure: no I/O, no network.
/// </summary>
public static partial class WebRecipeId
{
    // Same list as _TRACKING_PARAMS in scrape_web.py.
    [GeneratedRegex(@"^(utm_.*|fbclid|gclid|mc_cid|mc_eid|igsh|igshid|si)$", RegexOptions.CultureInvariant)]
    private static partial Regex TrackingParamRegex();

    // Same as _CHEFKOCH_RECIPE_RE in scrape_web.py (anchored, https only, ASCII digits).
    [GeneratedRegex(@"^https://www\.chefkoch\.de/rezepte/([0-9]+)/", RegexOptions.CultureInvariant)]
    private static partial Regex ChefkochRecipeRegex();

    /// <summary>
    /// The ID the ingest stores for a recipe at <paramref name="address"/>
    /// (<c>recipe_id_for_url</c>): <c>chefkoch-&lt;digits&gt;</c> for a Chefkoch recipe,
    /// <c>web-…</c> for every other page, null when it is no web link.
    /// </summary>
    public static string? RecipeIdFor(string? address) =>
        address is not null && ChefkochRecipeRegex().Match(address.Trim()) is { Success: true } m
            ? $"chefkoch-{m.Groups[1].Value}"
            : ForAddress(address);

    /// <summary>
    /// The <c>web-…</c> ID of <paramref name="address"/>, or null when it is not an absolute
    /// http(s) URL with a host name.
    /// </summary>
    public static string? ForAddress(string? address) =>
        CanonicalAddress(address) is { } canonical
            ? "web-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))[..16]
            : null;

    /// <summary>
    /// Normalises <paramref name="address"/> like the ingest: lower-case scheme and host without
    /// <c>www.</c>, no user info, port or fragment, no tracking parameters, no trailing slash.
    /// Returns null for anything that is not an absolute http(s) URL with a host.
    /// </summary>
    public static string? CanonicalAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return null;
        }

        // urlsplit drops tabs and line breaks anywhere in the URL.
        var rest = address.Trim().Replace("\t", "", StringComparison.Ordinal)
            .Replace("\r", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal);

        var colon = rest.IndexOf(':', StringComparison.Ordinal);
        if (colon <= 0)
        {
            return null;
        }

#pragma warning disable CA1308 // the ingest lower-cases; the ID must match byte for byte
        var scheme = rest[..colon].ToLowerInvariant();
#pragma warning restore CA1308
        if (scheme is not ("http" or "https") || !rest[(colon + 1)..].StartsWith("//", StringComparison.Ordinal))
        {
            return null;
        }

        rest = rest[(colon + 3)..];
        var netlocEnd = rest.IndexOfAny(['/', '?', '#']);
        var netloc = netlocEnd < 0 ? rest : rest[..netlocEnd];
        rest = netlocEnd < 0 ? "" : rest[netlocEnd..];

        var hash = rest.IndexOf('#', StringComparison.Ordinal);
        if (hash >= 0)
        {
            rest = rest[..hash];
        }

        var question = rest.IndexOf('?', StringComparison.Ordinal);
        var path = question < 0 ? rest : rest[..question];
        var query = question < 0 ? "" : rest[(question + 1)..];

        var host = Host(netloc);
        if (host.Length == 0)
        {
            return null;
        }

        path = path.TrimEnd('/');
        if (path.Length == 0)
        {
            path = "/";
        }

        var canonical = $"{scheme}://{host}{path}";
        var cleanQuery = CleanQuery(query);
        return cleanQuery.Length == 0 ? canonical : $"{canonical}?{cleanQuery}";
    }

    /// <summary>urlsplit(...).hostname: after the last '@', inside brackets or before the first ':'.</summary>
    private static string Host(string netloc)
    {
        var hostInfo = netloc[(netloc.LastIndexOf('@', StringComparison.Ordinal) + 1)..];
        var open = hostInfo.IndexOf('[', StringComparison.Ordinal);
        string host;
        if (open >= 0)
        {
            var bracketed = hostInfo[(open + 1)..];
            var close = bracketed.IndexOf(']', StringComparison.Ordinal);
            host = close < 0 ? bracketed : bracketed[..close];
        }
        else
        {
            var portColon = hostInfo.IndexOf(':', StringComparison.Ordinal);
            host = portColon < 0 ? hostInfo : hostInfo[..portColon];
        }

#pragma warning disable CA1308 // the ingest lower-cases; the ID must match byte for byte
        host = host.ToLowerInvariant();
#pragma warning restore CA1308
        return host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
    }

    /// <summary>
    /// <c>urlencode([(k, v) for k, v in parse_qsl(query) if not tracking])</c>: pairs without
    /// '=' or with an empty value are dropped, names and values are decoded ('+' is a space)
    /// and encoded again with quote_plus.
    /// </summary>
    private static string CleanQuery(string query)
    {
        var pairs = new List<string>();
        foreach (var pair in query.Split('&'))
        {
            var equals = pair.IndexOf('=', StringComparison.Ordinal);
            if (equals < 0 || equals == pair.Length - 1)
            {
                continue;
            }

            var name = Decode(pair[..equals]);
            if (TrackingParamRegex().IsMatch(name))
            {
                continue;
            }

            pairs.Add($"{QuotePlus(name)}={QuotePlus(Decode(pair[(equals + 1)..]))}");
        }

        return string.Join('&', pairs);
    }

    private static string Decode(string part) =>
        Uri.UnescapeDataString(part.Replace('+', ' '));

    /// <summary>
    /// quote_plus(safe=''): everything but RFC 3986 unreserved characters is %-encoded
    /// (UTF-8, upper-case hex), spaces become '+'.
    /// </summary>
    private static string QuotePlus(string text) =>
        Uri.EscapeDataString(text).Replace("%20", "+", StringComparison.Ordinal);
}
