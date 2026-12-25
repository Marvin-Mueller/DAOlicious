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
    ];

    private static readonly HashSet<string> TinWords = [with(StringComparer.Ordinal), "dose", "dosen", "konserve", "konserven", "glas"];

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
            .Select(Words).SelectMany(StatesOf);

    /// <summary>
    /// The adjective an entry for this state begins with ("getrocknet" for "getrocknete aprikose");
    /// null for a tin, which entries name as the food itself.
    /// </summary>
    public static string? AdjectiveOf(NutritionState state) => StateWords.FirstOrDefault(s => s.State == state).Words?[0];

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

    [GeneratedRegex("soja|tofu|seitan|hafer|mandel|reis(?:drink|milch)")]
    private static partial Regex PlantFood();

    [GeneratedRegex(@"[,(]\s*(?:(?:davon|nur|die|der|den|von|etwas|fein|feine|abgeriebene?|geriebene?)\s+)*(?:Abrieb|Schale|Zesten?)(?:\s+(?:davon|fein|abgerieben|gerieben))*\s*\)?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ZestOnly();
}
