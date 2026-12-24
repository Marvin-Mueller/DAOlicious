using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Porridge is oats and may hold milk, unless the line says what it is made of.</summary>
public sealed partial class TraitMatcher
{
    private const string OtherGrain =
        """
        (?:hirse|reis|buchweizen|quinoa|amaranth?|teff|mais|polenta|sorghum|dinkel|weizen|gersten?|roggen|grie(?:ss|ß)|emmer|einkorn|kamut|couscous|bulgur|graupen)
        (?:(?:vollkorn)?(?:flocken?|mehl|grie(?:ss|ß)|grütze|schrot|körnern?))?(?!\p{L})
        """;

    /// <summary>The porridge of the line with what it brings there.</summary>
    private static List<(TraitEntry Entry, int End)> WithPorridge(
        List<(TraitEntry Entry, int End)> found, string canonical, string raw)
    {
        var hasMilk = found.Exists(f => f.Entry.Contains.HasFlag(FoodTraits.Milk) && "milch" == (f.Entry.AlternativesOf ?? f.Entry.Key));
        // The name may have lost what only the line says ("Porridge (Hirse)"). One porridge of oats keeps them all strict.
        var line = PorridgeRegex().IsMatch(raw) ? raw : canonical;
        var (all, uses) = (PorridgeRegex().Count(line), PorridgeAsUseRegex().Count(line));
        if (all > 0 && uses == all)
        {
            return found.FindAll(f => f.Entry.Key != "porridge");
        }

        var isOfOtherGrain = all > 0 && uses + PorridgeOfOtherGrainRegex().Count(line) == all;
        return found.ConvertAll(f =>
        {
            if (f.Entry is not { Key: "porridge" } && f.Entry.AlternativesOf != "porridge")
            {
                return f;
            }

            var (part, offset) = PartAt(f.End - f.Entry.Key.Length, canonical, raw);
            bool StandsIn(Regex wording)
            {
                return wording.Matches(part).Any(m => Fold(part[..(m.Groups["porridge"].Index + m.Groups["porridge"].Length)]).Length == f.End - offset);
            }

            var entry = f.Entry;
            if (entry.Key == "porridge" && isOfOtherGrain)
            {
                // The other grain brings its own traits; what else is in it nobody knows.
                entry = entry with { Contains = FoodTraits.None, Alternatives = [], Grain = GrainRole.None, AllergensOpen = true };
            }
            else if (PorridgeInFrontRegex().Matches(part).Any(m =>
                Fold(part[..(m.Groups["porridge"].Index + m.Groups["porridge"].Length)]).Length == f.End - offset
                && Fold(part[..(m.Index + m.Length)]).Length is var end
                && found.Exists(b => b.Entry.Contains.HasFlag(FoodTraits.Gluten) && b.End - offset > f.End - offset && b.End - offset <= end)))
            {
                // The oats of "Porridge-Brot" are part of its dough, no dish next to it.
                entry = entry with { Bake = false };
            }

            // "Porridge mit Milch" says which milk is in it, so there is no second one that a swap would leave.
            return (hasMilk && !StandsIn(PorridgeMixRegex()) ? entry with { MayContain = entry.MayContain & ~FoodTraits.Milk } : entry, f.End);
        });
    }

    [GeneratedRegex(@"(?<!\p{L})porridge(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PorridgeRegex();

    /// <summary>"Hirse als Porridge", "Reisflocken, zu Porridge gekocht": what the food in front becomes, no oats next to it.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:als|zu[mr]?|f(?:ü|ue)rs?)\s+(?:\p{L}+\s+)?porridge(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PorridgeAsUseRegex();

    /// <summary>"Hirse-Porridge", "Porridge aus feinen Reisflocken", "Porridge (Hirse)"; not "Porridge mit Dinkelflocken" or "Reis, Porridge".</summary>
    [GeneratedRegex(OtherGrain + """
        (?:\s*-\s*|\s+)porridge(?!\p{L})
        | (?<!\p{L})porridge(?:\s+(?:aus|von|auf\s+Basis\s+von)\s+|\s*\(\s*(?:aus\s+)?|\s+|\s*-\s*)(?:\p{L}+e[mnr]\s+)?
        """ + OtherGrain, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex PorridgeOfOtherGrainRegex();

    /// <summary>"<b>Porridge</b>-Brot"</summary>
    [GeneratedRegex(@"(?<porridge>porridge|brei)(?:\s*-\s*|\s+)\p{L}+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PorridgeInFrontRegex();

    /// <summary>A mix often holds milk powder, whatever is poured on it.</summary>
    [GeneratedRegex(@"(?<porridge>porridge|brei)[\s-]*(?:mischung|mix|pulver)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PorridgeMixRegex();
}
