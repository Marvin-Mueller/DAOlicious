using System.Net;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Tests;

/// <summary>Posts forms like a browser: the antiforgery token comes from a page the same client has opened.</summary>
internal static partial class PageForm
{
    /// <summary>Name of the hidden antiforgery field.</summary>
    public const string TokenField = "__RequestVerificationToken";

    /// <summary>The antiforgery token in a page's markup.</summary>
    public static string TokenIn(string html)
    {
        var match = TokenPattern().Match(html);
        Assert.True(match.Success, "no antiforgery token on the page");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    /// <summary>Opens a page and returns its antiforgery token (the client keeps the matching cookie).</summary>
    public static async Task<string> TokenAsync(this HttpClient client, string page) =>
        TokenIn(await client.GetStringAsync(new Uri(page, UriKind.Relative)));

    /// <summary>Opens a page and posts its form with these fields; a name may repeat.</summary>
    public static async Task<HttpResponseMessage> PostFormAsync(
        this HttpClient client, string page, string action, IEnumerable<KeyValuePair<string, string>> fields)
    {
        var token = await client.TokenAsync(page);
        using var form = new FormUrlEncodedContent([new(TokenField, token), .. fields]);
        return await client.PostAsync(new Uri(action, UriKind.Relative), form);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();
}
