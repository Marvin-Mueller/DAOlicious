using System.Text.RegularExpressions;

namespace DAOlicious.Web.Tests;

/// <summary>
/// The recipe page as shown: without the other text it carries for the "Original · Angepasst"
/// switch (&lt;template data-version-alt&gt;, js/version-swap.js).
/// </summary>
internal static partial class ShownPage
{
    public static string Of(string html) => Alternative().Replace(html, "");

    /// <summary>Only the other text the page carries; empty when there is none.</summary>
    public static string AlternativeOf(string html) => Alternative().Match(html).Value;

    [GeneratedRegex("<template data-version-alt[\\s\\S]*?</template>")]
    private static partial Regex Alternative();
}
