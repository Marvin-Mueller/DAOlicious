using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Histamine lookup for fish whose name is not listed as such ("Lachsfilet", "Thunfischsteak",
/// "Räucherlachs"). The compound head of a fillet is the cut, and the SIGHI list files "Filet"
/// under meat, so the head rule alone rates every fish fillet like a pork fillet.
/// </summary>
public sealed partial class SighiProfileRepository
{
    /// <summary>Cuts at the end of a fish name: the fish in front decides, not the cut.</summary>
    private static readonly string[] FishCuts = ["filets", "filet", "steaks", "steak", "loins", "loin"];

    /// <summary>Prefixes of smoked fish ("Räucherlachs", "geräucherte Forelle").</summary>
    private static readonly string[] SmokedPrefixes = ["räucher", "raeucher", "geräuchert", "geraeuchert"];

    /// <summary>
    /// Preserved fish products by a part of their name: salted, marinated, dried or frozen fish
    /// is listed generically, a fermented anchovy sauce like fish sauce. First match wins.
    /// </summary>
    private static readonly (string Part, string Key)[] PreservedFish =
    [
        ("matjes", "gesalzene fische"),
        ("kaviar", "gesalzene fische"),
        ("anchovi", "sardelle"),
        ("rollmops", "marinierte fische"),
        ("bismarck", "marinierte fische"),
        ("stockfisch", "getrocknete fische"),
        ("klippfisch", "getrocknete fische"),
        ("bonitoflocken", "getrocknete fische"),
        ("dashi", "getrocknete fische"),
        ("fischstäbchen", "tiefgekühlter fisch"),
        ("fischstaebchen", "tiefgekühlter fisch"),
        ("worcester", "fischsauce"),
    ];

    /// <summary>Generic SIGHI entries for fish the list does not name.</summary>
    private const string SmokedFishKey = "geräucherte fische";

    /// <summary>Fresh fish of unknown freshness: "from the shop shelf", the cautious reading of a recipe.</summary>
    private const string FreshFishKey = "frischfisch ladenregal";

    /// <summary>
    /// Histamine profile of an ingredient that certainly contains fish: preserved products → their
    /// generic entry ("Matjes" → salted fish), smoked fish → the smoked entry; otherwise the listed fish in the name, with the cut and plural or linking forms
    /// stripped ("Makrelenfilets" → "Makrele"); otherwise the entry for fresh fish from the shop.
    /// null when the list has none of these (e.g. the demo excerpt). Ingest only.
    /// </summary>
    public HistamineProfile? HistamineOfFish(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var words = Normalize(canonicalName).Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return null;
        }

        var preserved = PreservedFish.FirstOrDefault(p => words.Any(w => w.Contains(p.Part, StringComparison.Ordinal))).Key;
        var key = preserved ?? (words.Any(w => SmokedPrefixes.Any(p => w.StartsWith(p, StringComparison.Ordinal)))
            ? SmokedFishKey
            : words.Reverse().Select(ListedFishKey).FirstOrDefault(k => k is not null) ?? FreshFishKey);
        return _sighiIndex.TryGetValue(key, out var entry) ? MapHistamine(entry) : null;
    }

    /// <summary>The SIGHI key of the fish a single word names, or null.</summary>
    private string? ListedFishKey(string word)
    {
        var stem = FishCuts.FirstOrDefault(c => word.Length > c.Length + 2 && word.EndsWith(c, StringComparison.Ordinal)) is { } cut
            ? word[..^cut.Length]
            : word;
        // "herings" → "hering", "forellen" → "forelle"; the head rule finds "thunfisch" in "gelbflossenthunfisch".
        string[] forms = [stem, stem.EndsWith('s', StringComparison.Ordinal) || stem.EndsWith('n', StringComparison.Ordinal) ? stem[..^1] : stem];
        return forms.Select(ResolveWithUmlautFallback).FirstOrDefault(IsFish)
            ?? forms.Select(CompoundHeadKey).FirstOrDefault(k => k is not null && IsFish(k));
    }

    private bool IsFish(string key) =>
        _sighiIndex.TryGetValue(key, out var entry) && entry.Category == SighiCategory.Fish;
}
