using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Spelt patties in rolls: grain behind "mit" that is no part of the bread, the pasta or the flour in front of it.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// "Brot mit <b>Dinkel</b>" and "Brot mit <b>Dinkelflocken</b>" name the dough, "Brötchen mit <b>Bratlingen aus
    /// Dinkel</b>" and "Brötchen mit <b>Dinkelbratlingen</b>" a food that stays when the rolls are swapped. A word nobody
    /// knows counts as such a food: no swap is better than one that leaves the gluten.
    /// </summary>
    private bool IsFoodMadeOfGrain(IReadOnlyList<FoodAtPlace> foods, int own, int other)
    {
        var name = WithoutDeniedGrain(foods[other].Name);
        var head = MadeFrom().Match(name) is { Success: true } from ? from.Groups["food"].Value : name;
        return HoldsGluten(name) && (head != name && !HoldsGluten(head)
            ? CanBeMadeOfGrain(head)
            : IsNamedAfterItsGrain(head)
                || foods.Skip(own + 1).Take(other - own - 1).Any(f => Filling().IsMatch(f.Name))
                || IsAddedToAFilling()
                || IsFurtherPartOfAMixture());

        // "Brötchen mit Bratlingen <b>mit Dinkel</b>"
        bool IsAddedToAFilling()
        {
            return other - 1 > own && foods[other].Added && foods[other - 1].Added && CanBeMadeOfGrain(foods[other - 1].Name);
        }

        // "Bratlinge aus Linsen <b>und Dinkel</b>", but not "Wurst vom Metzger und Roggenmehl"
        bool IsFurtherPartOfAMixture()
        {
            for (var i = other; i > own + 1 && !foods[i].Added; i--)
            {
                if (MadeFrom().Match(WithoutWhereItIsFrom(foods[i - 1].Name)) is { Success: true } mixture && !mixture.Groups["origin"].Success)
                {
                    return CanBeMadeOfGrain(mixture.Groups["food"].Value);
                }
            }

            return false;
        }
    }

    /// <summary>"Salz <b>aus dem Meer</b>", "Kichererbsen <b>aus der Dose</b>"</summary>
    private static string WithoutWhereItIsFrom(string name) => OutOfAPack().Replace(Origins.Without(name), string.Empty);

    /// <summary>"Bratlinge (<b>kein Dinkel</b>, Linsen)", "<b>weizenfreie</b> Bratlinge": what is not in the food makes nothing of it.</summary>
    private static string WithoutDeniedGrain(string text) => DeniedGrain().Replace(text, string.Empty);

    private bool HoldsGluten(string name) => traits.Match(name).Contains.HasFlag(FoodTraits.Gluten);

    private bool CanBeMadeOfGrain(string food) =>
        !FormOfGrain().IsMatch(food) && !Seasoning().IsMatch(food) && traits.CanBeMadeOfGrain(food);

    /// <summary>"Dinkelbratlinge", "Dinkel-Gemüse-Bratlinge" and "Dinkel Bratlinge", but not "Dinkelmehl".</summary>
    private bool IsNamedAfterItsGrain(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var keys = traits.Match(name).Entries.Where(e => e.Contains.HasFlag(FoodTraits.Gluten)).Select(e => e.Key).ToList();
        return words.Index().Any(w => BehindItsLastGrain(TraitMatcher.Fold(w.Item)) is { } behind
            && ((!GrainEnding().IsMatch(behind) && !FormOfGrain().IsMatch(w.Item))
                || (w.Index + 1 < words.Length && DishOfGrain().IsMatch(words[w.Index + 1]))));

        // "Roggen-Weizen" names two grains and no dish, so the last one decides.
        string? BehindItsLastGrain(string word)
        {
            var ends = keys.Select(key => word.LastIndexOf(key, StringComparison.Ordinal) is >= 0 and var at ? at + key.Length : -1);
            return ends.DefaultIfEmpty(-1).Max() is >= 0 and var end ? word[end..] : null;
        }
    }

    /// <summary>
    /// "Brötchen (mit Bratlingen <b>aus Dinkel</b>)": what a filling is made of belongs to it. Behind any other word it says
    /// something of the food in front and names no further one ("Brötchen (aus Dinkel)").
    /// </summary>
    private string WithoutWhatIsNoFood(string line)
    {
        return NoFurtherFood().Replace(line, words => SaysWhatFillingIsMadeOf(words) ? words.Value : string.Empty);

        bool SaysWhatFillingIsMadeOf(Match words)
        {
            return MadeFromWord().IsMatch(words.Value)
                && FoodBehindMit().Match(line[..words.Index]) is { Success: true } filling
                && CanBeMadeOfGrain(filling.Groups["food"].Value);
        }
    }

    /// <summary>
    /// Food sold as gluten-free may be made of wheat starch, and rice for the couscous of "glutenfreies Paniermehl und
    /// Couscous" leaves that in the crumbs. The bare name does not tell it for "Paniermehl (glutenfrei)", the line does.
    /// Next to its ordinary kind ("Mehl und glutenfreies Mehl") one product stands in for both.
    /// </summary>
    private FoodTraits StarchOfGlutenFreeFoods(TraitMatch line, Func<TraitEntry, bool> isSwappedToo)
    {
        return line.EntriesInLine.Any(e => (e.Contains | e.MayContain) is var traits
                && traits.HasFlag(FoodTraits.Wheat) && !traits.HasFlag(FoodTraits.Gluten)
                && !e.Grain.HasFlag(GrainRole.Purpose) && !isSwappedToo(e) && IsLeftOver(e))
            ? FoodTraits.Wheat
            : FoodTraits.None;

        bool IsLeftOver(TraitEntry e)
        {
            var ordinary = traits.Match(GlutenFreeWord().Replace(e.Key, string.Empty)).HeadEntries;

            // Broth and sauces only may hold wheat, they are not made of flour.
            return ordinary.Any(o => o.Contains.HasFlag(FoodTraits.Gluten) && !SaucesAndDrinks.Contains(FamilyOf(o)))
                && !ordinary.Any(isSwappedToo);
        }
    }

    /// <summary>"Brötchen mit Bratlingen <b>(Dinkel)</b>" and "Bratlingen<b>, aus Dinkel</b>": the parser leaves the note out of the name.</summary>
    private FoodAtPlace WithItsGrain(FoodAtPlace food, string rawText)
    {
        if (!food.Added || HoldsGluten(food.Name) || !CanBeMadeOfGrain(food.Name))
        {
            return food;
        }

        var grain = GrainNote().Matches(rawText)
            .Where(m => food.Name.EndsWith(m.Groups["food"].Value, StringComparison.OrdinalIgnoreCase))
            .Select(m => EatenWith().Replace(WithoutDeniedGrain(m.Groups["note"].Value), string.Empty).Trim(' ', ','))
            .FirstOrDefault(SaysWhatItIsMadeOf);
        return grain is null ? food : food with { Name = $"{food.Name} aus {grain}" };

        // "(passen auch in Fladenbrot)" names a food with gluten too, but neither a grain nor what is in the patties.
        bool SaysWhatItIsMadeOf(string note)
        {
            return traits.Match(note).Entries.Where(e => e.Contains.HasFlag(FoodTraits.Gluten)).ToList() is { Count: > 0 } found
                && (IngredientList().IsMatch(note) || found.Exists(e => e.Grain != GrainRole.None && !e.Grain.HasFlag(GrainRole.Purpose)));
        }
    }

    [GeneratedRegex("""
        (?<food>\p{L}[\p{L}-]*)\s*
        (?:(?<bracket>\()\s*(?:aus\s+)?|,\s*aus\s+|:\s*)
        (?!(?:oder|alternativ|wahlweise|ersatzweise|statt|für)(?!\p{L}))
        (?<note>(?(bracket)[^();]+|[^(),;]+))
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex GrainNote();

    /// <summary>"Linsen, Brot und 10 % geröstetes Paniermehl": nothing but foods, with an amount or a describing word.</summary>
    [GeneratedRegex("""
        ^(?:(?:^|\s*(?:,|/|\+|&|\sund\s)\s*(?:und\s+)?)(?:mit\s+)?(?:\d+\s*(?:%|g)?\s*)?(?:(?-i:\p{Ll})\p{L}*e[mnrs]?\s+){0,2}(?-i:\p{Lu})[\p{L}-]+)+\s*$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex IngredientList();

    /// <summary>
    /// "ohne Weizen", "kein Dinkel", "frei von Weizen, Roggen und Dinkel", "weizen- und dinkelfrei". A comma goes on with
    /// the list only when an "und" ends it: "ohne Ei, Dinkel" has spelt. "Glutenfrei" is left to the matcher.
    /// </summary>
    [GeneratedRegex("""
        (?<!\p{L})(?:
            (?:ohne|kein(?:e[mnrs]?)?|nicht|weder|frei\s+von)\s+(?:(?:aus|mit|von)\s+)?(?:(?:jede[nrms]?|jegliche[nrms]?)\s+)?
            [\p{L}-]+(?:(?:\s*,\s*[\p{L}-]+)*\s+(?:und|oder|noch)\s+(?!(?:mit|aus|nur)\s)(?:kein(?:e[mnrs]?)?\s+)?[\p{L}-]+)?
          | (?:\p{L}+-\s*(?:,|und|oder)\s+)+\p{L}+frei(?:e[mnrs]?)?
          | (?!gluten)[\p{L}-]+frei(?:e[mnrs]?)?
        )(?!\p{L})
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex DeniedGrain();

    [GeneratedRegex(@"\s+aus\s+(?:(?:de[rmn]|eine[rm]?)\s+)?(?:dose|b(?:ü|ue)chse|glas|glase|packung|beutel|tüte|kühlregal|kühltheke|tiefkühler|kühlschrank|mühle|metzgerei|bäckerei)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OutOfAPack();

    /// <summary>"passen <b>zu Dinkelsuppe</b>", "schmecken auch <b>in Dinkelbrötchen</b>"</summary>
    [GeneratedRegex("""
        (?<!\p{L})(?:(?:zu[mr]?|für)\s+(?:(?-i:\p{Ll})\p{L}*\s+){0,2}(?-i:\p{Lu})[\p{L}-]+
          | (?:in|im|auf)\s+(?:(?-i:\p{Ll})\p{L}*\s+){0,2}[\p{L}-]*(?:brot|brötchen|semmel|baguette|wrap|burger)[ens]{0,2})(?!\p{L})
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex EatenWith();

    /// <summary>"<b>Glutenfreies</b> Mehl" as the keys of the entries spell it.</summary>
    [GeneratedRegex(@"(?<!\p{L})glutenfrei(?:e[mnrs]?)?(?!\p{L})\s*", RegexOptions.CultureInvariant)]
    private static partial Regex GlutenFreeWord();

    [GeneratedRegex(@"^(?<food>.*?\p{L})(?:\s*:|\s+(?:aus|auf\s+basis|(?<origin>vom|von))\s)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MadeFrom();

    [GeneratedRegex(@"^(?:aus|vom)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MadeFromWord();

    [GeneratedRegex(@"(?<!\p{L})(?:mit|gefüllt|belegt)\s(?<food>[^,;()]*\p{L})\s+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FoodBehindMit();

    [GeneratedRegex(@"(?:füllung(?:en)?|bel[aä]ge?n?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Filling();

    /// <summary>What goes into a dough or is baked into it, whatever grain it is of.</summary>
    [GeneratedRegex("""
        (?:mehl(?:-?type?)?(?:-?t?\d+)?|schrot|grie(?:ß|ss)|grütze|flocke|korn|körner|kerne?|keim(?:ling)?e?|kleie|sprosse|malz|extrakt|stärke|sauer|teig|ferment|anteil|mischung|mix
        |gluten|kleber|eiwei(?:ß|ss)|protein|pulver|faser|dunst|saat|kruste|mantel|rand
        |(?:koch|brüh|quell|aroma)stücke?|anstellgut|poolish|biga)[ens]{0,2}$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex FormOfGrain();

    [GeneratedRegex("(?:salz|gewürz|zucker|hefe)[ens]{0,2}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Seasoning();

    /// <summary>The name of the grain itself, "Weizen" or "Dinkels".</summary>
    [GeneratedRegex("^[ens]{0,2}$", RegexOptions.CultureInvariant)]
    private static partial Regex GrainEnding();

    [GeneratedRegex("^(?:bratling|burger|patt(?:y|ie)|bällchen|puffer|taler|küchle|laibchen|frikadelle|füllung|aufstrich|creme|salat|risotto)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DishOfGrain();
}
