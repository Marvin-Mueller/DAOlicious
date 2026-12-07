using System.Text.RegularExpressions;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// A video linked to a recipe (ADR 0012). YouTube and Vimeo play inside the page in their
/// privacy modes (youtube-nocookie, Vimeo dnt), loaded only when shown; every other https
/// address stays a link.
/// </summary>
/// <param name="Url">The address as given (https only).</param>
/// <param name="EmbedUrl">Player address for YouTube and Vimeo; null for other sites.</param>
public sealed partial record RecipeVideo(string Url, string? EmbedUrl)
{
    /// <summary>Most videos per recipe.</summary>
    public const int MaxPerRecipe = 6;

    /// <summary>Longest accepted address.</summary>
    public const int MaxUrlLength = 500;

    /// <summary>Reads a pasted address; null when it is not a plain https link.</summary>
    public static RecipeVideo? From(string? text)
    {
        var trimmed = text?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxUrlLength
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo)
                ? null
                : new RecipeVideo(uri.AbsoluteUri, Embed(uri));
    }

    /// <summary>Name for the link text: "YouTube", "Vimeo", else the host without "www.".</summary>
    public string Site
    {
        get
        {
            if (EmbedUrl is { } embed)
            {
                return embed.Contains("vimeo", StringComparison.Ordinal) ? "Vimeo" : "YouTube";
            }

            var host = new Uri(Url).Host;
            return host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
        }
    }

    private static string? Embed(Uri uri)
    {
        var host = uri.Host.ToUpperInvariant() switch
        {
            var h when h.StartsWith("WWW.", StringComparison.Ordinal) => h[4..],
            var h when h.StartsWith("M.", StringComparison.Ordinal) => h[2..],
            var h => h,
        };
        var path = uri.AbsolutePath;
        string? youtube = host switch
        {
            "YOUTU.BE" => path.TrimStart('/'),
            "YOUTUBE.COM" when path == "/watch" => QueryValue(uri.Query, "v"),
            "YOUTUBE.COM" when ShortsPattern().Match(path) is { Success: true } m => m.Groups[1].Value,
            _ => null,
        };
        if (youtube is not null && YouTubeIdPattern().IsMatch(youtube))
        {
            return $"https://www.youtube-nocookie.com/embed/{youtube}";
        }

        var vimeo = host == "VIMEO.COM" ? VimeoPattern().Match(path) : Match.Empty;
        return vimeo.Success ? $"https://player.vimeo.com/video/{vimeo.Groups[1].Value}?dnt=1" : null;
    }

    private static string? QueryValue(string query, string key) =>
        query.TrimStart('?').Split('&')
            .Select(p => p.Split('=', 2))
            .FirstOrDefault(p => p.Length == 2 && p[0] == key)?[1];

    [GeneratedRegex("^[A-Za-z0-9_-]{11}$", RegexOptions.CultureInvariant)]
    private static partial Regex YouTubeIdPattern();

    [GeneratedRegex("^/(?:shorts|embed|live)/([A-Za-z0-9_-]{11})/?$", RegexOptions.CultureInvariant)]
    private static partial Regex ShortsPattern();

    [GeneratedRegex("^/([0-9]{1,12})/?$", RegexOptions.CultureInvariant)]
    private static partial Regex VimeoPattern();
}
