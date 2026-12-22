namespace DAOlicious.Knowledge;

/// <summary>Finished bakes named as the purpose of a line, not as its ingredient (<see cref="TraitEntry.Bake"/>).</summary>
public sealed partial class TraitMatcher
{
    /// <summary>What stands before the bake a line is meant for ("Butter <b>für den</b> Kuchen").</summary>
    private static readonly string[] PurposeWords =
        ["fuer", "fuers", "fuer den", "fuer die", "fuer das", "fuer einen", "fuer eine", "fuer ein"];

    /// <summary>
    /// "Butter für den Kuchen" is butter. Only the written line is read this way: a purpose the
    /// parser kept in the name ("Backmischung für Schokokuchen") says what the product is. Only the
    /// bake itself is dropped, not the filling it names, so nothing known before is lost.
    /// </summary>
    private static bool IsPurposeBake((TraitEntry Entry, int End) match, string text, int nameLength)
    {
        var start = match.End - match.Entry.Key.Length;
        if (!match.Entry.Bake || start <= nameLength)
        {
            return false;
        }

        var before = text[..(text.AsSpan(0, start).LastIndexOf(' ') + 1)];
        return PurposeWords.Any(p => $" {before}".EndsWith($" {p} ", StringComparison.Ordinal));
    }
}
