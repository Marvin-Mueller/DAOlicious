using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Tofu and vegetables cured like salmon: "Tofu-Gravlax" and "Kohlrabi-Gravlax" mostly hold no fish, but the
/// name does not rule it out, so they read as "gravlaxart", whose fish depends on the product. Only a hyphen or
/// one word joins them: "Tofu Gravlax" may be two foods. Beetroot is left out, because "Rote-Bete-Gravlax"
/// is salmon cured with it, and so is a second flavour in front ("Dill-Tofu-Gravlax"). Carrots cured like
/// salmon are known well enough for an entry of their own (<see cref="BorrowedNames"/>).
/// The shelf and the icon read them through the twin in the ingest (<c>spellings.fold_plant_gravlax</c>).
/// </summary>
internal static partial class PlantGravlax
{
    /// <summary>The text with every such food in its one spelling.</summary>
    public static string Respell(string text) => Name().Replace(text, "${plant} gravlaxart");

    /// <summary>The text with the plant alone ("eingelegtes Tofu-Gravlax" → "eingelegtes Tofu"); null when it names none.</summary>
    public static string? AsPlant(string text) => Name().IsMatch(text) ? Name().Replace(text, "${plant}") : null;

    [GeneratedRegex(
        @"(?<![\p{L}\u002D\u2010\u2011])(?<plant>tofu|tempeh|seitan|kohlrabi|auberginen?|wassermelonen?)[\u002D\u2010\u2011]?" +
        @"(?:grav(?:ed|ad)?[\s\u002D\u2010\u2011]?(?:lachs|lax)|beizlachs)(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Name();
}
