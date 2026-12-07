using System.Net;
using System.Text;
using System.Text.Json;
using DAOlicious.Data;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// The public, read-only view of the shopping list that Bring! imports. Bring! fetches the
/// page itself and reads schema.org/Recipe, so it shows only what to buy: no people, no
/// hints, no recipe links. Pure string building, testable without a server.
/// </summary>
public static class ShoppingSharePage
{
    /// <summary>Path prefix of the public link; the site password does not apply below it.</summary>
    public const string PathPrefix = "/teilen/einkauf";

    /// <summary>Bring!'s official import endpoint (web-to-app integration).</summary>
    public const string BringDeeplink = "https://api.getbring.com/rest/bringrecipes/deeplink";

    /// <summary>Relative path of the public link for a token.</summary>
    public static string PathFor(string token) => $"{PathPrefix}/{Uri.EscapeDataString(token)}";

    /// <summary>
    /// Absolute public URL of the link. Behind Fly.io the app sees plain HTTP, so the scheme
    /// comes from <c>X-Forwarded-Proto</c> when the proxy sets it.
    /// </summary>
    public static Uri PublicUrl(HttpRequest request, string token)
    {
        ArgumentNullException.ThrowIfNull(request);
        var forwarded = request.Headers["X-Forwarded-Proto"].ToString().Split(',')[0].Trim();
        var scheme = forwarded.ToUpperInvariant() switch
        {
            "HTTPS" => Uri.UriSchemeHttps,
            "HTTP" => Uri.UriSchemeHttp,
            _ => request.Scheme,
        };
        return new Uri($"{scheme}://{request.Host}{request.PathBase}{PathFor(token)}");
    }

    /// <summary>Bring! link that imports the page at <paramref name="publicUrl"/> into the app.</summary>
    public static Uri BringUrl(Uri publicUrl)
    {
        ArgumentNullException.ThrowIfNull(publicUrl);
        return new Uri($"{BringDeeplink}?url={Uri.EscapeDataString(publicUrl.AbsoluteUri)}&source=web");
    }

    /// <summary>
    /// One ingredient per open line, amount first like in recipes ("200 ml Hafermilch"),
    /// so Bring! can split amount and item.
    /// </summary>
    public static IReadOnlyList<string> Ingredients(IEnumerable<ShoppingLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return [.. lines
            .Where(l => !l.Done)
            .Select(l => string.IsNullOrEmpty(l.Quantity) ? l.Name : $"{l.Quantity} {l.Name}")];
    }

    /// <summary>
    /// Minimal HTML with schema.org/Recipe as JSON-LD and as microdata (Bring!'s guide shows
    /// microdata). <paramref name="title"/> and <paramref name="lang"/> are UI texts.
    /// </summary>
    public static string Html(string title, string lang, IReadOnlyList<string> ingredients)
    {
        ArgumentNullException.ThrowIfNull(ingredients);
        var jsonLd = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Recipe",
            ["name"] = title,
            ["recipeIngredient"] = ingredients,
        }).Replace("</", "<\\/", StringComparison.Ordinal);

        var html = new StringBuilder()
            .Append("<!DOCTYPE html>\n<html lang=\"").Append(WebUtility.HtmlEncode(lang)).Append("\">\n<head>\n")
            .Append("<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
            .Append("<meta name=\"robots\" content=\"noindex, nofollow\">\n")
            .Append("<title>").Append(WebUtility.HtmlEncode(title)).Append("</title>\n")
            .Append("<script type=\"application/ld+json\">").Append(jsonLd).Append("</script>\n")
            .Append("</head>\n<body>\n<main itemscope itemtype=\"https://schema.org/Recipe\">\n")
            .Append("<h1 itemprop=\"name\">").Append(WebUtility.HtmlEncode(title)).Append("</h1>\n<ul>\n");
        foreach (var item in ingredients)
        {
            var encoded = WebUtility.HtmlEncode(item);
            // One property per item, so a parser reading both formats sees each once in each.
            _ = html.Append("<li itemprop=\"recipeIngredient\">").Append(encoded).Append("</li>\n");
        }

        return html.Append("</ul>\n</main>\n</body>\n</html>\n").ToString();
    }
}
