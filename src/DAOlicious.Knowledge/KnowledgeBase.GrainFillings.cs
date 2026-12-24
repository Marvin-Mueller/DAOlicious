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
        var name = foods[other].Name;
        if (MadeFrom().Match(name) is { Success: true } from && !HoldsGluten(from.Groups["food"].Value))
        {
            return CanBeMadeOfGrain(from.Groups["food"].Value);
        }

        return IsNamedAfterItsGrain(MadeFrom().Match(name) is { Success: true } origin ? origin.Groups["food"].Value : name)
            || foods.Skip(own + 1).Take(other - own - 1).Any(f => Filling().IsMatch(f.Name))
            || IsFurtherPartOfAMixture();

        // "Bratlinge aus Linsen <b>und Dinkel</b>", but not "Wurst vom Metzger und Roggenmehl"
        bool IsFurtherPartOfAMixture()
        {
            for (var i = other; i > own + 1 && !foods[i].Added; i--)
            {
                if (MadeFrom().Match(foods[i - 1].Name) is { Success: true } mixture && !mixture.Groups["origin"].Success)
                {
                    return CanBeMadeOfGrain(mixture.Groups["food"].Value);
                }
            }

            return false;
        }
    }

    private bool HoldsGluten(string name) => traits.Match(name).Contains.HasFlag(FoodTraits.Gluten);

    private bool CanBeMadeOfGrain(string food) => !FormOfGrain().IsMatch(food) && traits.CanBeMadeOfGrain(food);

    /// <summary>"Dinkelbratlinge", "Dinkel-Gemüse-Bratlinge" and "Dinkel Bratlinge", but not "Dinkelmehl".</summary>
    private bool IsNamedAfterItsGrain(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var keys = traits.Match(name).Entries.Where(e => e.Contains.HasFlag(FoodTraits.Gluten)).Select(e => e.Key).ToList();
        return words.Index().Any(w => keys.Exists(key => TraitMatcher.Fold(w.Item) is var word
            && word.LastIndexOf(key, StringComparison.Ordinal) is >= 0 and var at
            && ((!GrainEnding().IsMatch(word[(at + key.Length)..]) && !FormOfGrain().IsMatch(w.Item))
                || (w.Index + 1 < words.Length && DishOfGrain().IsMatch(words[w.Index + 1])))));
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
    /// </summary>
    private static FoodTraits StarchOfGlutenFreeFoods(TraitMatch line, Func<TraitEntry, bool> isSwappedToo)
    {
        return line.EntriesInLine.Any(e => (e.Contains | e.MayContain) is var traits
                && traits.HasFlag(FoodTraits.Wheat) && !traits.HasFlag(FoodTraits.Gluten)
                && !e.Grain.HasFlag(GrainRole.Purpose) && !isSwappedToo(e))
            ? FoodTraits.Wheat
            : FoodTraits.None;
    }

    /// <summary>"Brötchen mit Bratlingen <b>(Dinkel)</b>" and "Bratlingen<b>, aus Dinkel</b>": the parser leaves the note out of the name.</summary>
    private FoodAtPlace WithItsGrain(FoodAtPlace food, string rawText)
    {
        var note = food.Added
            ? GrainNote().Matches(rawText).FirstOrDefault(m => food.Name.EndsWith(m.Groups["food"].Value, StringComparison.OrdinalIgnoreCase)
                && HoldsGluten(m.Groups["note"].Value))
            : null;
        return note is null || HoldsGluten(food.Name) || !CanBeMadeOfGrain(food.Name)
            ? food
            : food with { Name = $"{food.Name} aus {note.Groups["note"].Value}" };
    }

    [GeneratedRegex(@"(?<food>\p{L}[\p{L}-]*)\s*(?:\(\s*(?:aus\s+)?|,\s*aus\s+|:\s*)(?!(?:oder|alternativ|wahlweise|ersatzweise|statt|nicht|ohne|für)(?!\p{L}))(?<note>[^(),;]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GrainNote();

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
        (?:mehl|schrot|grie(?:ß|ss)|grütze|flocke|korn|körner|kerne?|keim(?:ling)?e?|kleie|sprosse|malz|extrakt|stärke|sauer|teig|ferment|anteil|mischung
        |gluten|kleber|eiwei(?:ß|ss)|protein|pulver|faser|dunst|saat|kruste|mantel|rand)[ens]{0,2}$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex FormOfGrain();

    /// <summary>The name of the grain itself, "Weizen" or "Dinkels".</summary>
    [GeneratedRegex("^[ens]{0,2}$", RegexOptions.CultureInvariant)]
    private static partial Regex GrainEnding();

    [GeneratedRegex("^(?:bratling|burger|patt(?:y|ie)|bällchen|puffer|taler|küchle|laibchen|frikadelle|füllung|aufstrich|creme|salat|risotto)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DishOfGrain();
}
