using System.Collections.Frozen;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Which parts of a line name one and the same food, so that one swap replaces them all.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// "200 g Käse, Gouda" and "Wein, Weißwein" name one food by its general word and its kind, which the parser
    /// joins with "und" like two foods. With a joining word or an amount in front of the second they are two. Two kinds behind
    /// a comma ("Wurst, Salami und Chorizo") are both kinds of it, and "Hackfleisch vom Rind und Schwein" is one meat.
    /// </summary>
    private bool IsSameFoodInList(LineFood one, LineFood other, List<LineFood> foods, string line) =>
        IsAnimalOfMeat(one, other, foods, line) || IsAnimalOfMeat(other, one, foods, line)
        || (IsKindOf(one, other) && IsNamedAsKind(one, other, foods, line))
        || (IsKindOf(other, one) && IsNamedAsKind(other, one, foods, line));

    /// <summary>"Wurst: Salami und Chorizo" lists the kinds of one food; the parser leaves the first with the general word.</summary>
    private List<LineFood> WithKindsBehindColon(List<LineFood> foods) =>
        [.. foods.SelectMany(f => f.Name.Split(": ", 2) is [var general, var kind]
            && new LineFood(general, general) is var first && new LineFood(kind, kind) is var second && IsKindOf(second, first)
                ? new[] { first, second } : [f])];

    /// <summary>
    /// "Hackfleisch vom Rind und Schwein": the second part only says which other animal the meat or broth is made of, whatever
    /// describes it ("halb vom Bio-Schwein vom Metzger ohne Zusätze"). The parts in between must do the same.
    /// </summary>
    private bool IsAnimalOfMeat(LineFood animal, LineFood meat, List<LineFood> foods, string line)
    {
        var (at, start) = (foods.IndexOf(animal), foods.IndexOf(meat));
        if (start < 0 || at <= start || MadeOf().Match(meat.Name) is not { Success: true } made)
        {
            return false;
        }

        // "aus Rind- und Schweinefleisch": only there is the meat of an animal what the food is made of.
        var ofMeat = made.Groups["aus"].Success;
        return OnlyNamesAnimal(made.Groups["of"].Value, ofMeat)
            && foods[(start + 1)..(at + 1)].TrueForAll(f => BringsNoFoodOfItsOwn(f.Name, line) && OnlyNamesAnimal(f.Name, ofMeat));
    }

    /// <summary>An animal, and no other word that is a food or a cut ("Filet vom Schwein").</summary>
    private bool OnlyNamesAnimal(string part, bool ofMeat)
    {
        var words = Word().Matches(PurposeBehind().Replace(WithoutExclusion().Replace(part, string.Empty), string.Empty)).Select(m => m.Value).ToList();
        bool IsAnimal(string word)
        {
            return AnimalWord().IsMatch(ofMeat && word.EndsWith("fleisch", StringComparison.OrdinalIgnoreCase) ? word[..^"fleisch".Length] : word);
        }

        return words.Exists(IsAnimal) && words.TrueForAll(w => IsAnimal(w) || traits.Match(w).Entries.Count == 0);
    }

    /// <summary>
    /// "Brühe vom Rind und 1 Huhn" and "Brühe vom Rind mit Hähnchen" put the animal itself next to the broth. With "vom" in
    /// front it belongs to the meat again ("50 % vom Rind und 50 % vom Schwein").
    /// </summary>
    private static bool BringsNoFoodOfItsOwn(string animal, string line)
    {
        var said = Word().Matches(animal).LastOrDefault(w => AnimalWord().IsMatch(w.Value) || w.Value.EndsWith("fleisch", StringComparison.OrdinalIgnoreCase));
        var at = said is null ? -1 : line.LastIndexOf(said.Value, StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            return true;
        }

        var front = line[..at];
        var joined = JoinsFoods().Matches(front).LastOrDefault();
        var clause = joined is null ? front : front[(joined.Index + joined.Length)..];
        var isPart = MadeOf().Match(" " + clause.TrimStart() + " x") is { Success: true };
        return isPart
            ? !NounInFront().IsMatch(clause)
            : !AddsApart().IsMatch(joined?.Value ?? string.Empty) && !AmountInFront().IsMatch(clause);
    }

    /// <summary>The joining word in front of the last kind belongs to the kind before it when that one is named as a kind too.</summary>
    private bool IsNamedAsKind(LineFood kind, LineFood general, List<LineFood> foods, string line)
    {
        if (!AreJoined(kind, general, line))
        {
            return true;
        }

        var (at, start) = (foods.IndexOf(kind), foods.IndexOf(general));
        return at - start > 1
            && foods[at - 1] is var before
            && IsKindOf(before, general)
            && IsNamedAsKind(before, general, foods, line)
            && !HasAmountBetween(before, kind, line);
    }

    private bool HasAmountBetween(LineFood one, LineFood other, string line) =>
        Word().Matches(line) is var words
        && WordOf(one, words) is { } first
        && WordOf(other, words) is { } second
        && line[Math.Min(first.Index, second.Index)..Math.Max(first.Index, second.Index)].Any(char.IsDigit);

    /// <summary>
    /// Only what stands right in front of the second food counts: "Käse, Gouda, in Scheiben" and "Wurst am Stück,
    /// Salami" are one food. A food the line spells differently is not found, then the whole line counts.
    /// </summary>
    private bool AreJoined(LineFood one, LineFood other, string line)
    {
        var words = Word().Matches(line);
        if (WordOf(one, words) is not { } first || WordOf(other, words) is not { } second || first.Index == second.Index)
        {
            return JoinsFoods().IsMatch(line);
        }

        var (front, behind) = first.Index < second.Index ? (first, second) : (second, first);
        var between = line[(front.Index + front.Length)..behind.Index];
        var clause = between[(between.LastIndexOfAny([',', ';', '(', ')', ':']) + 1)..];
        return JoinsFoods().IsMatch(clause) || clause.Any(char.IsDigit);
    }

    private Match? WordOf(LineFood food, MatchCollection words)
    {
        var name = TraitMatcher.Fold(food.Name).Split(' ');
        var keys = traits.Match(food.Name).HeadEntries.Select(e => e.Key).ToHashSet(StringComparer.Ordinal);
        return words.FirstOrDefault(w => name.Contains(TraitMatcher.Fold(w.Value)))
            ?? words.FirstOrDefault(w => traits.Match(w.Value).HeadEntries is { Count: > 0 } heads && keys.SetEquals(heads.Select(e => e.Key)));
    }

    /// <summary>Only for general words nobody uses for a food next to its own kind; "Goudakäse" and "Leberwurst" are kinds themselves.</summary>
    private bool IsKindOf(LineFood kind, LineFood general)
    {
        var heads = traits.Match(kind.Name).HeadEntries;
        var written = CutBehind().Replace(general.Name, string.Empty).Split(' ')[^1];
        var word = TraitMatcher.Fold(written);
        return traits.Match(word).HeadEntries is [var entry, ..] && entry.Key switch
        {
            // Pesto may hold cheese and is none.
            "kaese" or "schafskaese" or "schafkaese" => word.EndsWith("kaese", StringComparison.Ordinal)
                // "Raclettekäse, dazu Gorgonzola": the first word names its kind already.
                && traits.Match(word).Entries.All(e => PlainCheeses.Contains(e.Key) || e.AlternativesOf == "kaese")
                && heads.Any(e => e.Contains.HasFlag(FoodTraits.Milk) && (e.Contains | e.MayContain).HasFlag(FoodTraits.AnimalRennet))
                && heads.All(e => !CheeseWords.TryGetValue(FamilyOf(e), out var words) || words.Contains(word)
                    || TraitMatcher.Fold(CutBehind().Replace(general.Name, string.Empty)) == "kaese"),
            "wurst" or "wuerst" or "wuerstchen" => heads.Any(e => (e.Sausage && !e.Cut) || Sausages.Contains(e.Key) || e.Key.EndsWith("wurst", StringComparison.Ordinal)),
            _ => word switch
            {
                "nuss" or "nuesse" => traits.Match(kind.Name).Contains.HasFlag(FoodTraits.TreeNuts),
                "fleisch" => heads.Any(e => e.Contains.HasFlag(FoodTraits.Meat)) && !MadeOfMeat().IsMatch(kind.Name),
                "hackfleisch" => heads.Any(e => FamilyOf(e) is "hackfleisch" or "hack" or "gehacktes") || OnlyNamesAnimal(kind.Name, ofMeat: true),
                "fett" => heads.Any(e => FatWord().IsMatch(e.Key)),
                "wein" => heads.Any(e => e.Contains.HasFlag(FoodTraits.Alcohol) && e.Key.EndsWith("wein", StringComparison.Ordinal)),
                _ => written.EndsWith("fleisch", StringComparison.OrdinalIgnoreCase) && IsCutOf(kind.Name, written[..^"fleisch".Length]),
            },
        };
    }

    /// <summary>
    /// "Rindfleisch, Rinderfilet", "Rindfleisch, Gulasch": a cut or the mince of the same animal, or one that names none. What is
    /// made of the meat and the parts nobody calls meat ("Rinderleber", "Rindersalami") are foods next to it.
    /// </summary>
    private bool IsCutOf(string kind, string animal) =>
        AnimalWord().Match(animal) is { Success: true } named
        && KindsOfAnimal(named.Groups["animal"].Value) is var allowed
        && traits.Match(kind) is var match
        && match.Contains.HasFlag(FoodTraits.Meat)
        && !match.HeadEntries.Any(e => e.Sausage || Sausages.Contains(e.Key))
        && !MadeOfMeat().IsMatch(kind) && !KeptOrOffal().IsMatch(kind)
        && (AnimalInWord().Matches(kind) is { Count: > 0 } animals
            ? animals.All(m => allowed.Contains(StemOf(m.Value)))
            : match.HeadEntries.Any(e => e.Cut || e.MeatForm || e.ByTitle) || (BeefCuts.Contains(TraitMatcher.Fold(kind)) && allowed.Contains("rind")));

    private static string[] KindsOfAnimal(string animal) => StemOf(animal) switch
    {
        "gefl" => ["gefl", "huhn", "pute", "ente", "gans", "wach"],
        "wild" => ["wild", "hirs", "reh", "hase", "fasa"],
        var stem => [stem],
    };

    /// <summary>"Huhn", "Hühner" and "Hähnchen" are one animal; four letters tell the others apart.</summary>
    private static string StemOf(string animal) => TraitMatcher.Fold(animal) switch
    {
        "huehn" or "haehnchen" or "huehnchen" or "hahn" or "poulet" or "poularde" => "huhn",
        "truthahn" => "pute",
        "gaens" => "gans",
        "kaelb" => "kalb",
        "laemm" or "schaf" => "lamm",
        "ferkel" => "schw",
        "ochse" => "rind",
        var word => word[..Math.Min(4, word.Length)],
    };

    private static readonly FrozenSet<string> PlainCheeses = FrozenSet.Create(StringComparer.Ordinal, "kaese", "schafskaese", "schafkaese");

    /// <summary>
    /// Cheeses that only some words mean besides the bare "Käse": "Weichkäse, Brie" is one food, "Bergkäse, Camembert" and
    /// "geriebener Käse, Gorgonzola" are two.
    /// </summary>
    private static readonly FrozenDictionary<string, string[]> CheeseWords = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["camembert"] = ["weichkaese", "schimmelkaese", "weissschimmelkaese"],
        ["gorgonzola"] = ["weichkaese", "schimmelkaese", "blauschimmelkaese", "edelpilzkaese"],
        ["halloumi"] = ["grillkaese", "bratkaese"],
        ["burrata"] = ["frischkaese"],
        ["huettenkaese"] = ["frischkaese"],
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private static readonly FrozenSet<string> BeefCuts = FrozenSet.Create(StringComparer.Ordinal, "roastbeef", "entrecote");

    /// <summary>Sausages whose entry does not carry the mark, which says something about the species of their meat.</summary>
    private static readonly FrozenSet<string> Sausages = FrozenSet.Create(
        StringComparer.Ordinal, "chorizo", "salsiccia", "mortadella", "cabanossi", "nduja", "luganig", "aufschnitt", "galler bratwuerst");

    private const string Animals = "(?<animal>wildschwein|rind|ochse|büffel|bison|schwein|ferkel|kalb|kälb|lamm|lämm|schaf|ziege|zicklein|huhn|hühn|hähnchen|hühnchen|hahn|poulet|poularde|pute|truthahn|geflügel|ente|gans|gäns|wachtel|fasan|wild|hirsch|(?<!d)reh|hase|kaninchen|pferd)";

    private const string AnimalEnding = "(?:e?s|e|e?n|ern?)?";

    [GeneratedRegex(@"brühe|fond|glace|sauce|soße|sosse|saft|suppe(?!n(?:huhn|hühner|fleisch))|gelatine|aspik|schmalz|talg|fett|knochen|speise|marshmallow", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MadeOfMeat();

    /// <summary>What "200 g Fett (Butter)" can mean, by the end of the folded entry.</summary>
    [GeneratedRegex("(?:butter|margarine|schmalz|talg|fett)$", RegexOptions.CultureInvariant)]
    private static partial Regex FatWord();

    [GeneratedRegex(@"(?:^|\s)" + Animals + AnimalEnding + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Animal();

    /// <summary>Also as the end of a compound: "Bio-Rind", "Weiderind", "Freilandschwein".</summary>
    [GeneratedRegex(@"^[\p{L}-]*?" + Animals + AnimalEnding + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnimalWord();

    [GeneratedRegex(Animals, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnimalInWord();

    /// <summary>"Hackfleisch halb vom Rind", "Brühe vom Rind", "Hackfleisch aus Rindfleisch": what the meat or broth is made of.</summary>
    [GeneratedRegex(@"\s(?:vom|von|(?<aus>aus))\s+(?<of>.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MadeOf();

    [GeneratedRegex(@"\sohne\s.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WithoutExclusion();

    [GeneratedRegex(@"^(?:mit|plus|samt|gefüllt)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddsApart();

    /// <summary>"1 Huhn", "ein ganzes Huhn"; a share ("50 % Schwein") is none.</summary>
    [GeneratedRegex(@"\d(?![\d.,]*\s*(?:%|Prozent))(?!\d)|(?<!\p{L})(?:ein(?:e[nmr]?)?|zwei|drei|vier|ganze[nrs]?|halbe[nrs]?)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AmountInFront();

    /// <summary>"Filet vom Schwein" is a food, "zur Hälfte vom Schwein" a share. Only the line as written shows the noun.</summary>
    [GeneratedRegex(@"^[^\p{L}]*(?:\p{Ll}+\s+)*(?!(?:Hälfte|Teil|Anteil|Drittel|Viertel|Prozent)|(?:[Vv]om|[Vv]on|[Aa]us)\s)\p{Lu}\p{L}*\s(?:.*\s)?(?:vom|von|aus)\s", RegexOptions.CultureInvariant)]
    private static partial Regex NounInFront();

    [GeneratedRegex(@"speck|schinken|wurst|würst|salami|leber|herz|niere|zunge|kutteln|mark$|bacon|pastete|terrine", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KeptOrOffal();

    /// <summary>A word that puts a second food next to the first.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:und|mit|plus|sowie|dazu|samt|gefüllt|in)(?!\p{L})|[&+]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinsFoods();

    [GeneratedRegex(@"\p{L}+(?:-\p{L}+)*", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    /// <summary>"käse in scheiben", "wurst am stück", "wurst ca. 500 g"</summary>
    [GeneratedRegex(@"\s(?:(?:in|am|im|ca\.?|etwa)\s|\d).*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CutBehind();
}
