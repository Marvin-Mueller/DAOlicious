using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>A state that makes another food of the one in front of it, with other values per 100 g.</summary>
internal enum NutritionState
{
    Dried = 0,
    Cooked = 1,
    Smoked = 2,
    Pickled = 3,
    LowFat = 4,
    PlantBased = 5,
    Tinned = 6,

    /// <summary>Soaked before cooking: the weight is the dry one.</summary>
    Soaked = 7,

    /// <summary>The lean variety of a dairy product ("Magerstufe", "1,5 % Fett"); lean meat is the usual meat.</summary>
    Lean = 8,
}

/// <summary>
/// The state behind a food: "250 g Kichererbsen, getrocknet", "400 g Linsen (Dose)" (ADR 0031).
/// The parser drops it from the name, and the same grams of the plain food would be far off.
/// </summary>
internal static partial class NutritionStates
{
    private static readonly (NutritionState State, string[] Words)[] StateWords =
    [
        (NutritionState.Dried, ["getrocknet", "gedoerrt", "luftgetrocknet", "sonnengetrocknet", "gefriergetrocknet"]),
        (NutritionState.Cooked, ["gekocht", "gegart", "vorgekocht", "vorgegart", "weichgekocht", "hartgekocht"]),
        (NutritionState.Smoked, ["geraeuchert"]),
        (NutritionState.Pickled, ["eingelegt"]),
        (NutritionState.LowFat, ["fettarm", "fettreduziert", "entrahmt"]),
        (NutritionState.PlantBased, ["vegan", "pflanzlich"]),
        (NutritionState.Soaked, ["eingeweicht", "vorgeweicht"]),
        (NutritionState.Lean, ["mager", "magerstufe"]),
    ];

    /// <summary>States whose food is listed under another adjective: soaked chickpeas are weighed as dried ones.</summary>
    private static readonly Dictionary<NutritionState, string> EntriesOfAnotherState = new()
    {
        [NutritionState.Soaked] = "getrocknet",
        [NutritionState.Lean] = "fettarm",
    };

    /// <summary>
    /// Beginnings of adjectives in front of a food whose meaning depends on it: dry chickpeas are dried
    /// ones, dry wine and dry bread are not.
    /// </summary>
    private static readonly (string Beginning, NutritionState State)[] FrontWords =
    [
        ("trocken", NutritionState.Dried), ("sonnengetrocknet", NutritionState.Dried), ("luftgetrocknet", NutritionState.Dried),
        ("gefriergetrocknet", NutritionState.Dried), ("eingeweicht", NutritionState.Soaked), ("mager", NutritionState.Lean),
    ];

    private static readonly HashSet<string> TinWords = [with(StringComparer.Ordinal), "dose", "dosen", "buechse", "buechsen", "konserve", "konserven", "glas"];

    /// <summary>First words of a part that offers something instead of naming what is weighed.</summary>
    private static readonly HashSet<string> OfferWords =
        [with(StringComparer.Ordinal), "oder", "auch", "optional", "evtl", "eventuell", "ggf", "bei", "falls", "wenn", "fuer", "alternativ", "wahlweise"];

    /// <summary>
    /// Words that turn a state into a step of the recipe: washed and dried, cooked by the packet
    /// (the weight is the dry one), left in the marinade overnight.
    /// </summary>
    private static readonly Dictionary<NutritionState, string[]> StepWords = new()
    {
        [NutritionState.Dried] = ["gewaschen", "abgewaschen", "gespuelt", "abgespuelt", "geputzt", "abgebraust"],
        [NutritionState.Cooked] = ["nach", "laut", "dente", "bissfest"],
        [NutritionState.Pickled] = ["nacht", "stunde", "stunden", "std", "minuten"],
    };

    /// <summary>The states named behind the food, in the order of the line.</summary>
    public static IEnumerable<NutritionState> Read(string line) =>
        Separators().Split(line).Skip(1).Where(part => !part.Contains(':', StringComparison.Ordinal))
            .Select(Words).SelectMany(StatesOf)
            .Concat(LowFatShare().IsMatch(line) ? [NutritionState.Lean] : []);

    /// <summary>
    /// The state an adjective in front of the food names, with the name without it ("trockene weisse
    /// bohnen" -> dried, "weisse bohnen"), or null.
    /// </summary>
    public static (NutritionState State, string Name)? ReadFront(string normalizedName)
    {
        var words = normalizedName.Split(' ');
        for (var i = 0; i < words.Length - 1 && NutritionPortions.LooksLikeAdjective(words[i]); i++)
        {
            foreach (var (beginning, state) in FrontWords)
            {
                if (words[i].StartsWith(beginning, StringComparison.Ordinal) && words[i].Length <= beginning.Length + 2)
                {
                    return (state, string.Join(' ', [.. words[..i], .. words[(i + 1)..]]));
                }
            }
        }

        return null;
    }

    /// <summary>
    /// The adjective an entry for this state begins with ("getrocknet" for "getrocknete aprikose");
    /// null for a tin, which entries name as the food itself.
    /// </summary>
    public static string? AdjectiveOf(NutritionState state) =>
        EntriesOfAnotherState.GetValueOrDefault(state) ?? StateWords.FirstOrDefault(s => s.State == state).Words?[0];

    /// <summary>
    /// true when the plain entry would give wrong values for the state. Pasta and grains are weighed
    /// dry, pulses with a tin weight are the drained tin, and cooked vegetables stay close to raw ones.
    /// </summary>
    public static bool ChangesValues(NutritionState state, NutritionFoodEntry entry, FoodGroup group, bool counted) => state switch
    {
        NutritionState.Dried => group is not (FoodGroup.Starch or FoodGroup.Fat or FoodGroup.Sugar or FoodGroup.Other),
        NutritionState.Cooked => !counted && !IsTin(entry)
            && group is FoodGroup.Starch or FoodGroup.Legume or FoodGroup.Protein or FoodGroup.RedMeat,
        NutritionState.PlantBased => group is FoodGroup.Dairy or FoodGroup.Cheese or FoodGroup.Protein or FoodGroup.RedMeat && !PlantFood().IsMatch(entry.Key),
        NutritionState.LowFat => group is FoodGroup.Dairy or FoodGroup.Cheese or FoodGroup.Fat or FoodGroup.Protein or FoodGroup.RedMeat,
        NutritionState.Tinned => !IsTin(entry) && group is FoodGroup.Fruit or FoodGroup.Legume or FoodGroup.Protein or FoodGroup.RedMeat,
        NutritionState.Soaked => group is FoodGroup.Legume,
        NutritionState.Lean => group is FoodGroup.Dairy or FoodGroup.Cheese,
        NutritionState.Smoked or NutritionState.Pickled => true,
        _ => true,
    };

    /// <summary>"1 Zitrone (Abrieb)": only the zest is eaten, a few kcal.</summary>
    public static bool IsZestOnly(string line) => ZestOnly().IsMatch(line);

    private static bool IsTin(NutritionFoodEntry entry) => entry.Units.ContainsKey("dose") || entry.Units.ContainsKey("glas");

    private static IEnumerable<NutritionState> StatesOf(string[] words)
    {
        if (words.Length == 0 || OfferWords.Contains(words[0]))
        {
            yield break;
        }

        for (var i = 0; i < words.Length; i++)
        {
            // "frisch oder getrocknet", "nicht gekocht": the plain food is the one that counts.
            if (StateOf(words, i) is { } state && (i == 0 || words[i - 1] is not ("oder" or "nicht")) && !IsStep(state, words))
            {
                yield return state;
            }
        }
    }

    private static NutritionState? StateOf(string[] words, int index)
    {
        var word = words[index];
        if (words.Length <= 3 && TinWords.Contains(word))
        {
            return NutritionState.Tinned;
        }

        if (words is ["trocken"])
        {
            return NutritionState.Dried;
        }

        // An inflected form belongs to the food behind it ("mit gekochtem Schinken") unless nothing follows.
        var last = index == words.Length - 1;
        foreach (var (state, forms) in StateWords)
        {
            if (forms.Any(f => word == f || (last && word.StartsWith(f, StringComparison.Ordinal) && word.Length <= f.Length + 2)))
            {
                return state;
            }
        }

        return null;
    }

    private static bool IsStep(NutritionState state, string[] words) =>
        StepWords.TryGetValue(state, out var steps) && words.Any(w => steps.Contains(w, StringComparer.Ordinal));

    private static string[] Words(string part) =>
        [.. NutritionKnowledge.Normalize(part).Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.Trim('.', '"', '*')).Where(w => w.Length > 0)];

    [GeneratedRegex(@"[,;()\[\]]|\s[–-]\s")]
    private static partial Regex Separators();

    /// <summary>Up to 2 % fat; "0,1 % Laktose" and an offer ("oder 1,5 % Fett") say nothing about it.</summary>
    [GeneratedRegex(@"(?<![\d.,]|\boder\s*)(?:[01](?:[.,]\d+)?|2(?:[.,]0+)?)\s*(?:%|Prozent)(?:ige[nrsm]?\b|\s*(?:Fett(?:gehalt|anteil)?\b|(?=$|[,;)\]])))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LowFatShare();

    [GeneratedRegex("soja|tofu|seitan|hafer|mandel|reis(?:drink|milch)")]
    private static partial Regex PlantFood();

    [GeneratedRegex(@"[,(]\s*(?:(?:davon|nur|die|der|den|von|etwas|fein|feine|abgeriebene?|geriebene?)\s+)*(?:Abrieb|Schale|Zesten?)(?:\s+(?:davon|fein|abgerieben|gerieben))*\s*\)?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ZestOnly();
}
