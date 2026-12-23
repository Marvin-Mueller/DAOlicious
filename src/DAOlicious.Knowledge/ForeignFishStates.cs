using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// How a line says in English or French that its fish is kept ("smoked salmon", "salmon, smoked", "1 can mackerel",
/// "truite fumée"). Recipe lines use the same words for everything around the fish ("salt to taste", "can be frozen",
/// "rinsed and dried", "with smoked paprika"), so a word counts only when nothing unknown stands between it and the
/// fish, or when its part of the line, between commas or brackets, says nothing else. Ingest only.
/// </summary>
internal static partial class ForeignFishStates
{
    private const string Smoked = "geräucherte fische";
    private const string Salted = "gesalzene fische";
    private const string Dried = "getrocknete fische";
    private const string Canned = "fischkonserven";
    private const string Pickled = "fische in essig";

    /// <summary>English participles stand in front of what they describe: "salmon and smoked paprika" says nothing about the salmon.</summary>
    private static readonly FrozenDictionary<string, string> English = new Dictionary<string, string>
    {
        ["smoked"] = Smoked,
        ["kippered"] = Smoked,
        ["salted"] = Salted,
        ["dried"] = Dried,
        ["canned"] = Canned,
        ["tinned"] = Canned,
        ["pickled"] = Pickled,
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<string, string> French = new Dictionary<string, string>
    {
        ["fume"] = Smoked,
        ["fumes"] = Smoked,
        ["fumee"] = Smoked,
        ["fumees"] = Smoked,
        ["sale"] = Salted,
        ["sales"] = Salted,
        ["salee"] = Salted,
        ["salees"] = Salted,
        ["seche"] = Dried,
        ["seches"] = Dried,
        ["sechee"] = Dried,
        ["sechees"] = Dried,
        ["conserve"] = Canned,
        ["boite"] = Canned,
        ["boites"] = Canned,
    }.ToFrozenDictionary();

    private static readonly FrozenSet<string> Packs = FrozenSet.ToFrozenSet(["can", "cans", "tin", "tins"]);

    /// <summary>What may stand between the amount and the pack ("1 small can", "a 14 oz tin").</summary>
    private static readonly FrozenSet<string> PackSizes =
        FrozenSet.ToFrozenSet(["a", "an", "one", "two", "small", "medium", "large", "oz", "ounce", "ounces", "g", "gram", "grams", "ml", "lb"]);

    /// <summary>What the cook does with water before patting the fish dry. Gutting comes before real drying, too.</summary>
    private static readonly FrozenSet<string> Washing = FrozenSet.ToFrozenSet(
        ["cleaned", "washed", "rinsed", "nettoye", "nettoyee", "nettoyes", "nettoyees", "lave", "lavee", "laves", "lavees",
         "rince", "rincee", "rinces", "rincees"]);

    /// <summary>Words that add nothing to a food but end its name: "salt to taste", "salt the trout", "salt and salmon".</summary>
    private static readonly FrozenSet<string> Joints = FrozenSet.ToFrozenSet(
        ["and", "or", "ou", "et", "und", "oder", "to", "into", "in", "on", "off", "of", "without", "sans", "a", "an", "the", "each",
         "de", "du", "des", "d", "la", "le", "les", "l", "au", "en", "about", "serve", "taste"]);

    private static readonly FrozenSet<string> Negations =
        FrozenSet.ToFrozenSet(["not", "no", "non", "never", "pas", "nicht", "kein", "keine", "keinen"]);

    /// <summary>
    /// The list entry for how the fish in <paramref name="text"/> is kept, or null.
    /// </summary>
    /// <param name="text">The name or the whole recipe line.</param>
    /// <param name="fishNames">Folded names of the fish in the line.</param>
    /// <param name="words">Knows the words that add nothing to a food.</param>
    public static string? KeyOf(string text, IReadOnlyCollection<string> fishNames, AllergenFreeFoods words)
    {
        var inNames = fishNames.SelectMany(n => n.Split(' ')).ToHashSet();
        var names = inNames.Where(n => !words.AddsNothingForeign(n) && !IsState(n)).ToHashSet();
        var isWashed = false;
        foreach (var part in PartRegex().Split(text).Select(Words))
        {
            // "Cleaned, dried": patted dry, unless the part names the fish it dries ("dried cod").
            if (KeyOfPart(part, names, inNames, words) is { } key && !(key == Dried && isWashed && part.All(w => !inNames.Contains(w))))
            {
                return key;
            }

            isWashed |= part.Any(Washing.Contains);
        }

        return null;
    }

    private static string? KeyOfPart(string[] part, HashSet<string> names, HashSet<string> inNames, AllergenFreeFoods words)
    {
        bool IsFish(string word)
        {
            return !IsState(word) && names.Any(name => TraitMatcher.IsWithCuts(name, word));
        }

        bool IsKnown(string word)
        {
            return char.IsDigit(word[0]) || IsState(word) || Packs.Contains(word) || words.AddsNothingForeign(word) || IsFish(word);
        }

        var negation = Array.FindIndex(part, Negations.Contains);
        var fish = Enumerable.Range(0, part.Length).Where(i => IsFish(part[i])).ToList();
        if (fish.Count == 0 && !part.All(IsKnown))
        {
            return null;
        }

        for (var at = 0; at < part.Length; at++)
        {
            if ((negation < 0 || at < negation)
                && StateAt(part, at, word => IsFish(word) || (!IsState(word) && inNames.Contains(word)), words) is { } key
                && (fish.Count == 0 || fish.Exists(f => Between(part, at, f).All(IsKnown)))
                && !(English.ContainsKey(part[at]) && at + 1 < part.Length && !IsKnown(part[at + 1])))
            {
                return key;
            }
        }

        return null;
    }

    private static string? StateAt(string[] part, int at, Func<string, bool> isFish, AllergenFreeFoods words)
    {
        var word = part[at];
        var before = at > 0 ? part[at - 1] : null;
        var next = at + 1 < part.Length ? part[at + 1] : null;
        var isMeantOtherwise = word switch
        {
            "salted" => part.Contains("taste"),
            "sale" or "sales" => before is "on" or "for",
            // "Smoked salt" and "smoked sea salt" are the salt; "smoked salt cod" is the fish.
            _ when English.ContainsKey(word) && SaltBehind(part, at) is { } salt => !NamesFishBehind(part, salt, isFish, words),
            // "Cleaned and dried", "rincée et séchée": patted dry.
            _ => StateOf(word) == Dried && (before is "and" or "et") && part[..at].Any(Washing.Contains),
        };
        return word switch
        {
            _ when isMeantOtherwise => null,
            _ when Packs.Contains(word) => IsPack(part[..at], next, isFish) ? Canned : null,
            // Only "salt cod" is salted; anywhere else the salt is what the cook adds.
            "salt" => NamesFishBehind(part, at, isFish, words) ? Salted : null,
            _ => StateOf(word),
        };
    }

    private static int? SaltBehind(string[] part, int at) => part[(at + 1)..] switch
    {
        ["salt", ..] => at + 1,
        ["sea", "salt", ..] => at + 2,
        _ => null,
    };

    /// <summary>"Salt cod" and "salt Atlantic cod": only words that describe the fish stand between.</summary>
    private static bool NamesFishBehind(string[] part, int at, Func<string, bool> isFish, AllergenFreeFoods words) =>
        part.Skip(at + 1).SkipWhile(w => !isFish(w) && !Joints.Contains(w) && words.AddsNothingForeign(w)).FirstOrDefault() is { } word
        && isFish(word);

    /// <summary>"1 can", "2 small tins", "can of trout", "tin salmon", but not the verb ("can be frozen", "you can use").</summary>
    private static bool IsPack(string[] before, string? next, Func<string, bool> isFish) =>
        next == "of" || (next is not null && isFish(next))
        || (before.Length == 0 ? next is null : before.All(w => char.IsDigit(w[0]) || PackSizes.Contains(w)));

    private static string? StateOf(string word) => English.GetValueOrDefault(word) ?? French.GetValueOrDefault(word);

    private static bool IsState(string word) => StateOf(word) is not null;

    private static string[] Between(string[] part, int one, int other) =>
        part[(Math.Min(one, other) + 1)..Math.Max(one, other)];

    /// <summary>The words folded, the amounts kept: "1 can" is a pack, a bare "can" mostly a verb.</summary>
    private static string[] Words(string part) =>
        [.. WordRegex().Matches(part).Select(m => char.IsLetter(m.Value[0]) ? TraitMatcher.Fold(m.Value) : "0").Where(w => w.Length > 0)];

    [GeneratedRegex(@"[,;:()\[\]]|\s[-\u2013\u2014]\s|[.!]\s", RegexOptions.CultureInvariant)]
    private static partial Regex PartRegex();

    [GeneratedRegex(@"[\p{L}\p{M}]+|[\p{N}./]*\p{N}", RegexOptions.CultureInvariant)]
    private static partial Regex WordRegex();
}
