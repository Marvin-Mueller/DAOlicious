namespace DAOlicious.Web.Recipes;

/// <summary>Match limit of the patterns that read step texts while a page renders.</summary>
internal static class RegexLimits
{
    /// <summary>
    /// The limit counts elapsed time, not work: right after a start, or while memory is short, the small
    /// machine can stand still for longer than a tight limit in the middle of a harmless match, and the
    /// page would answer 500. Generous on purpose, it only ends a match that really runs away.
    /// </summary>
    public const int MatchMs = 5000;
}
