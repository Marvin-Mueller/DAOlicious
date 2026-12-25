using System.Text.RegularExpressions;
using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The preview picture of a recipe from the web, on the portal's own server (ADR 0094): the browser
/// loads it from there, nothing is copied. The address follows from the recipe's number, so no page is read.
/// </summary>
public static partial class WebRecipePicture
{
    /// <summary>The picture servers the browser may load from (Content-Security-Policy).</summary>
    public const string Hosts = "https://recipecontent.fooby.ch";

    [GeneratedRegex(@"^https://(?:www\.)?fooby\.ch/[a-z]{2}/rezepte/(\d+)/", RegexOptions.CultureInvariant)]
    private static partial Regex FoobyNumber();

    /// <summary>The address of the picture (3:2, 480 px wide); null for a page whose picture is not known.</summary>
    public static string? Of(WebRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return FoobyNumber().Match(recipe.SourceUrl) is { Success: true } match
            ? $"{Hosts}/rezeptbilder/rms_data/{match.Groups[1].Value}/3_2_480_320.jpeg"
            : null;
    }
}
