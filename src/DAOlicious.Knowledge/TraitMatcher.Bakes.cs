using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Finished bakes and dishes named as the purpose of a line, not as its ingredient (<see cref="TraitEntry.Bake"/>).</summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// "Butter für den Kuchen" is butter, also where the parser kept the purpose in the name
    /// ("butter für einen kuchen"). For a mix or a dough the purpose says what the product is
    /// ("Backmischung für Schokokuchen"), so there it counts. Only the bake itself is dropped, not
    /// the filling it names, so nothing known before is lost.
    /// </summary>
    private static bool IsPurposeBake((TraitEntry Entry, int End) match, string text, int nameLength)
    {
        if (!match.Entry.Bake)
        {
            return false;
        }

        // The text is the canonical name followed by the written line; each is read on its own.
        var start = match.End - match.Entry.Key.Length;
        var part = start < nameLength ? 0 : Math.Min(nameLength + 1, start);
        var before = text[part..Math.Max(part, text.AsSpan(0, start).LastIndexOf(' ') + 1)];
        var purpose = PurposeRegex().Match(before);
        return purpose.Success && !MixRegex().IsMatch(before[..purpose.Index]);
    }

    /// <summary>A gluten-free bake may be made with gluten-free wheat starch, which a wheat allergy still reacts to.</summary>
    private static FoodTraits StarchOf(TraitEntry entry, FoodTraits removed) =>
        entry.Bake && removed.HasFlag(FoodTraits.Gluten) ? entry.Contains & FoodTraits.Wheat : FoodTraits.None;

    /// <summary>What stands before the bake a line is meant for; folded text, so "für 1 Kuchen" reads "fuer kuchen".</summary>
    [GeneratedRegex(@"(?:^|(?<= ))fuer(?:s| den| die| das| einen| eine| ein)?(?: (?:klein|gross|ganz)(?:e|en|es))? $", RegexOptions.CultureInvariant)]
    private static partial Regex PurposeRegex();

    [GeneratedRegex(@"\b(?:(?:back|fertig|teig|kuchen)?mischung(?:en)?|(?:back|fertig)mix|\w*teig)\b", RegexOptions.CultureInvariant)]
    private static partial Regex MixRegex();
}
