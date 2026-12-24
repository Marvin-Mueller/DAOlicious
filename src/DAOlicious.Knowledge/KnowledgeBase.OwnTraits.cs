using System.Collections.Frozen;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>What a swap from <c>traits.json</c> leaves of the traits in a line that names more than one food.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>Traits with a rule of their own for the rest of the line (grain, nickel, pollen).</summary>
    private const FoodTraits SettledElsewhere = GrainTraits | FoodTraits.Nickel | PollenKinds.All;

    /// <summary>
    /// A swap replaces one food of the line, and another one keeps what it brings or may bring: coconut aminos for
    /// the soy sauce of "Sojasauce mit Tofu" leave the soy of the tofu. A food that takes the same swap is replaced
    /// with it, and so is one that names the same food ("Käse, Gouda"). Null when nothing is left that the swap
    /// settles. The lactose stays settled as for the curated swaps (<see cref="SettlingOnlyItsFood"/>).
    /// </summary>
    private Substitution? LeavingOtherTraits(Substitution swap, TraitEntry source, List<LineFood> foods, TraitMatch match, string line)
    {
        if (foods.Count < 2 || swap.Fixes is not { } fixes || (fixes.Traits & ~SettledElsewhere) == FoodTraits.None)
        {
            return swap;
        }

        bool TakesTheSwap(LineFood food)
        {
            return traits.Match(food.Name).HeadEntries.Any(e => e.Key == source.Key
                    || FamilyOf(e) == FamilyOf(source)
                    || e.Alternatives.Any(a => a.ToDisplay == swap.ToDisplay))
                // "blätterteig mit butter" is one entry for the whole pastry.
                || (source.Key.Contains(" mit ", StringComparison.Ordinal)
                    && source.Key.Split(' ').Contains(TraitMatcher.Fold(food.Name)));
        }

        var replaced = foods.FindAll(TakesTheSwap);
        if (replaced.Count == 0)
        {
            // "käsesauce und sojasauce-sauce": only as part of the line is the cheese a food to swap, not in its sauce alone.
            replaced = foods.FindAll(f => traits.Match(f.Name).Entries.Any(e => e.Key == source.Key));
        }

        var rest = foods
            .Where(f => !replaced.Contains(f) && !replaced.Exists(r => IsSameFoodInList(f, r, foods, line)))
            .Aggregate(FoodTraits.None, (all, f) => all | LeftIn(f, match, line));
        var left = fixes with { Traits = fixes.Traits & ~(rest & ~SettledElsewhere) };
        return left.Histamine || left.Lactose || left.Traits != FoodTraits.None ? swap with { Fixes = left } : null;
    }

    /// <summary>
    /// What a food of the line brings or may bring to it: nothing the line takes out of it ("Brot (milchfrei) mit
    /// Butter"), but also what the plant substitute it stands for may be made of ("Wurst (vegan)").
    /// </summary>
    private FoodTraits LeftIn(LineFood food, TraitMatch line, string text)
    {
        if (FoodNamedIn(food.Name, text) is not { } name)
        {
            return FoodTraits.None;
        }

        var load = SingleProfile(name, name == food.Name ? food.Text : name)?.ToLoad().AnyTraits ?? FoodTraits.None;
        var entries = traits.Match(name).Entries;
        var freed = entries.Aggregate(FoodTraits.None, (all, e) => InLine(e, line) is { Count: > 0 } own
            ? all | (TraitsOf(e) & ~own.Aggregate(FoodTraits.None, (left, o) => left | TraitsOf(o)))
            : all);
        // Another word of the food may still bring what the line takes out of the first one.
        var kept = entries.Aggregate(FoodTraits.None, (all, e) => all | (InLine(e, line) is { Count: > 0 } own
            ? own.Aggregate(FoodTraits.None, (left, o) => left | TraitsOf(o))
            : TraitsOf(e)));
        var plants = line.PlantMays.Where(p => entries.Any(e => e.Key == p.Entry.Key)).Aggregate(FoodTraits.None, (all, p) => all | p.May);
        var left = (load & ~(freed & ~kept)) | plants;
        return IsMilkFree(name, text) ? left & ~FoodTraits.Milk : left;
    }

    /// <summary>
    /// "Brot (milchfrei)", "milchfreies Brot". The word is only read here, where it says that the food leaves the butter next to
    /// it as the one with milk; the line itself stays rated with milk. Any word of doubt ("möglichst", "oder normales") counts.
    /// </summary>
    private static bool IsMilkFree(string food, string line) =>
        !DoubtsMilkFree().IsMatch(line)
        && MilkFreeFood().Matches(line) is { Count: > 0 } said
        && TraitMatcher.Fold(food).Split(' ') is var words
        && said.Any(m => words.Contains(TraitMatcher.Fold(m.Groups["food"].Value)));

    private static FoodTraits TraitsOf(TraitEntry entry)
    {
        var (contains, may) = PollenKinds.Normalize(TreeNutKinds.Normalize(entry.Contains, entry.MayContain));
        return contains | may;
    }

    /// <summary>
    /// "200 g Käse, Gouda" and "Wein, Weißwein" name one food by its general word and its kind, which the parser
    /// joins with "und" like two foods. With a joining word or an amount in front of the second they are two. Two kinds behind
    /// a comma ("Wurst, Salami und Chorizo") are both kinds of it, and "Hackfleisch vom Rind und Schwein" is one meat.
    /// </summary>
    private bool IsSameFoodInList(LineFood one, LineFood other, List<LineFood> foods, string line) =>
        IsMeatOfBoth(one, other) || IsMeatOfBoth(other, one)
        || (IsKindOf(one, other) && IsNamedAsKind(one, other, foods, line))
        || (IsKindOf(other, one) && IsNamedAsKind(other, one, foods, line));

    private bool IsMeatOfBoth(LineFood meat, LineFood animal) =>
        AnimalAlone().IsMatch(animal.Name)
        && MeatOfAnimal().IsMatch(meat.Name)
        && !MadeOfMeat().IsMatch(meat.Name)
        && traits.Match(meat.Name).Contains.HasFlag(FoodTraits.Meat);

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

    /// <summary>Only for words nobody uses for a food next to its own kind.</summary>
    private bool IsKindOf(LineFood kind, LineFood general)
    {
        var heads = traits.Match(kind.Name).HeadEntries;
        return TraitMatcher.Fold(CutBehind().Replace(general.Name, string.Empty)).Split(' ')[^1] switch
        {
            // Pesto may hold cheese and is none.
            "kaese" or "reibekaese" => heads.Any(e => e.Contains.HasFlag(FoodTraits.Milk) && (e.Contains | e.MayContain).HasFlag(FoodTraits.AnimalRennet)),
            "nuss" or "nuesse" => traits.Match(kind.Name).Contains.HasFlag(FoodTraits.TreeNuts),
            "wurst" => heads.Any(e => (e.Sausage && !e.Cut) || Sausages.Contains(e.Key) || e.Key.EndsWith("wurst", StringComparison.Ordinal)),
            "fleisch" => heads.Any(e => e.Contains.HasFlag(FoodTraits.Meat)) && !MadeOfMeat().IsMatch(kind.Name),
            "hackfleisch" => heads.Any(e => FamilyOf(e) is "hackfleisch" or "hack" or "gehacktes") || Animal().IsMatch(kind.Name),
            "wein" => heads.Any(e => e.Contains.HasFlag(FoodTraits.Alcohol) && e.Key.EndsWith("wein", StringComparison.Ordinal)),
            _ => false,
        };
    }

    /// <summary>Sausages whose entry does not carry the mark, which says something about the species of their meat.</summary>
    private static readonly FrozenSet<string> Sausages = FrozenSet.Create(
        StringComparer.Ordinal, "chorizo", "salsiccia", "mortadella", "cabanossi", "nduja", "luganig", "aufschnitt", "galler bratwuerst");

    private const string Animals = "(?:rind|schwein|kalb|lamm|schaf|ziege|zicklein|huhn|hähnchen|poulet|pute|truthahn|geflügel|ente|gans|wild|wildschwein|hirsch|reh|hase|kaninchen|pferd)(?:e?s|e|e?n)?";

    [GeneratedRegex(@"brühe|fond|glace|sauce|soße|sosse|saft|suppe|gelatine|aspik|schmalz|talg|fett|knochen|speise|marshmallow", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MadeOfMeat();

    [GeneratedRegex(@"(?:^|\s)" + Animals + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Animal();

    [GeneratedRegex(@"^(?:(?:vom|von|aus|dem)\s+)*" + Animals + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnimalAlone();

    /// <summary>"Hackfleisch vom Rind": the meat with its first animal.</summary>
    [GeneratedRegex(@"\S\s+(?:vom|von|aus)\s+(?:dem\s+)?" + Animals + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MeatOfAnimal();

    [GeneratedRegex(@"milchfreie[mnrs]?\s+(?<food>[\p{L}-]+)|(?<food>[\p{L}-]+)\s*(?:\(\s*milchfrei\s*\)|,\s*milchfrei(?=\s*(?:,|$)))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MilkFreeFood();

    [GeneratedRegex("""
        / | (?<!\p{L})(?:oder|bzw|beziehungsweise|alternativ|ersatzweise|wahlweise|normal\p{L}*|möglichst|moeglichst|besten|idealerweise|kann|darf|sollte
        |fast|nahezu|beinahe|quasi|wenn|falls|ggfs?|gegebenenfalls|evtl?|eventuell|optional|bei|je|gerne?|auch|lieber|nicht|keine?\p{L}*|wunsch|bedarf)(?!\p{L})
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex DoubtsMilkFree();

    /// <summary>A word that puts a second food next to the first.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:und|mit|plus|sowie|samt|gefüllt|in)(?!\p{L})|[&+]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinsFoods();

    [GeneratedRegex(@"\p{L}+(?:-\p{L}+)*", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    /// <summary>"käse in scheiben", "wurst am stück", "wurst ca. 500 g"</summary>
    [GeneratedRegex(@"\s(?:(?:in|am|im|ca\.?|etwa)\s|\d).*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CutBehind();

    /// <summary>
    /// The food a part of the line names once its cut or purpose is left out: the cheese of "Scheiben vom Gouda" and "als
    /// Topping Käse". Null when none remains: "in Streifen vom Rind" says of which animal the meat is, "für den Milchreis"
    /// what the milk is for.
    /// </summary>
    private static string? FoodNamedIn(string part, string line)
    {
        var name = PurposeBehind().Replace(part, string.Empty);
        if (FoodInMedium.IsCutOfTheFood(name))
        {
            name = CutInFront().Match(name) is { Success: true } cut ? name[cut.Length..] : string.Empty;
            name = Animal().IsMatch(name) ? string.Empty : name;
        }
        else if (OfferedInstead().IsMatch(name) || InsteadOfIt().IsMatch(name))
        {
            return null;
        }
        else if (PurposeInFront().IsMatch(name))
        {
            // Only the line as written tells the words that describe the purpose from its noun ("für den cremigen Milchreis").
            var at = line.IndexOf(name, StringComparison.OrdinalIgnoreCase);
            var written = at < 0 ? name : line.Substring(at, name.Length);
            var purpose = PurposeAsWritten().Match(written) is { Success: true } noun ? noun : PurposeInSmallLetters().Match(written);
            name = purpose.Success ? name[purpose.Length..] : string.Empty;
        }

        name = name.Trim(' ', ',', ':', '(', ')');
        return name.Length == 0 ? null : name;
    }

    /// <summary>"scheiben vom gouda", "stücke von parmesan"; not "scheiben ohne rinde vom brot".</summary>
    [GeneratedRegex(@"^(?:(?!ohne\s)\S+\s+)*?(?:vom|von)\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CutInFront();

    [GeneratedRegex(@"^(?:statt|anstatt|anstelle|oder)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InsteadOfIt();

    /// <summary>"Milch, für den Milchreis": the parser joins what the food is for with "und".</summary>
    [GeneratedRegex(@"^(?:für|fürs|zum|zur|als|nach)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PurposeInFront();

    [GeneratedRegex(@"^\p{L}+\s+(?:\p{Ll}+\s+)*\p{Lu}[\p{L}-]*", RegexOptions.CultureInvariant)]
    private static partial Regex PurposeAsWritten();

    /// <summary>Behind an article a word in "-en" or "-e" in front of another one describes it.</summary>
    [GeneratedRegex(@"^\p{L}+\s+(?:(?:den|die|das|dem|der)\s+(?:\p{L}+en?\s+(?=\p{L}))?)?[\p{L}-]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PurposeInSmallLetters();

    /// <summary>"Mehl für den Hefeteig mit Milch": what the flour is for brings nothing.</summary>
    [GeneratedRegex(@"\s(?:für|fürs|zum|zur)\s.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PurposeBehind();
}
