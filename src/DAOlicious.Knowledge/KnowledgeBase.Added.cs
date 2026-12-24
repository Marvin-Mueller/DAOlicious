using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Histamine of lines that leave something out and add something ("Tomate ohne Haut mit Reis").</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// A food and everything that comes with it ("tomate ohne haut mit reis"): the strictest of all, because the
    /// name as a whole is rated by its last word only, and whether a food that is certainly in it is not rated.
    /// For "mit oder ohne" an addition no list knows changes nothing, since the plain food is on the table too; a
    /// known food behind a word that hides it ("mit oder ohne tomaten pur") leaves the line open.
    /// </summary>
    private (HistamineProfile? Histamine, bool IsOpen) HistamineWithAdded(
        string canonicalName, FoodTraits contains, string food, IReadOnlyList<AddedFood> added)
    {
        var whole = HistamineOfWholeName(canonicalName, contains);
        var (inFront, isFrontOpen) = HistaminesIn(food);
        var additions = added.Select(a => (a.Optional, Foods: HistaminesIn(a.Name))).ToList();
        List<HistamineProfile> rated = [.. inFront, .. additions.SelectMany(a => a.Foods.Rated)];
        if (whole is not null && !additions.Exists(a => a.Optional))
        {
            rated.Add(whole);
        }

        // Only a name the list knows as a whole stands for its addition: "lachs ohne haut mit blubber" is rated as the salmon.
        var isOpen = isFrontOpen
            || added.Zip(additions).Any(a => a.First.Optional && a.Second.Foods.IsOpen && NamesKnownFood(a.First.Name))
            || (!IsListedAsWhole(TraitMatcher.WithoutExclusions(canonicalName)) && additions.Exists(a => !a.Optional && a.Foods.IsOpen));
        var isUnknown = rated.Count == 0 || (isOpen && rated.All(h => h.Class == ToleranceClass.WellTolerated));
        return (isUnknown ? null : Worst(rated), isOpen);
    }

    /// <summary>Whether a text names a food: one some list knows, or one out of a pack. Bones read as meat, but only say how the cut is sold.</summary>
    private bool NamesKnownFood(string text) =>
        TraitMatcher.FoodsJoinedIn(text).Any(food => !neutral.Contains(food) && !food.Equals("knochen", StringComparison.OrdinalIgnoreCase)
            && (FoodInMedium.NamesPackBehind(food) || traits.Match(food, food).Entries.Any(e => e.States) || allergenFree.Contains(food, food)))
            || text.Split(' ').Any(word => !neutral.Contains(word) && LookupOne(word, word).Histamine is not null);

    /// <summary>
    /// The ratings of every food a text joins ("tomaten mit reis", "tomaten auf reis", "tomaten + reis"), which as
    /// a whole is rated by its last word, and whether one of them is not rated.
    /// </summary>
    private (List<HistamineProfile> Rated, bool IsOpen) HistaminesIn(string text)
    {
        text = Origins.Without(text);
        var parts = TraitMatcher.FoodsJoinedIn(text);
        if (parts.Count < 2)
        {
            var (food, isFoodOpen) = HistamineOfPackedFood(text);
            return (food is null ? [] : [food], isFoodOpen);
        }

        var foods = parts.Select(HistamineOfPackedFood).ToList();
        return ([.. foods.Select(f => f.Histamine).Append(HistamineOfFood(text).Histamine).OfType<HistamineProfile>()],
            !IsListedAsWhole(text) && foods.Exists(f => f.IsOpen));
    }

    /// <summary>
    /// The rating of a food that may name its pack. Canned salmon is stricter than fresh, and beetroot from a jar is
    /// not rated at all, so the food with its pack counts next to the plain one, and it alone says whether it is open.
    /// </summary>
    private (HistamineProfile? Histamine, bool IsOpen) HistamineOfPackedFood(string name)
    {
        if (FoodInMedium.Parts(name) is not [var plain] || !FoodInMedium.EndsWithPack(name))
        {
            return HistamineOfFood(name);
        }

        var (food, isFoodOpen) = HistamineOfFood(plain);
        var packed = Lookup(name, name).Histamine;
        HistamineProfile?[] both = [food, packed];
        return (both.OfType<HistamineProfile>().ToList() is { Count: > 0 } rated ? Worst(rated) : null,
            (packed is null && isFoodOpen) || SingleGap(name, name, name) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
    }

    private bool IsListedAsWhole(string name) => (sighi.HistamineOf(name) ?? sighi.HistamineOfAlias(name)) is not null;

    /// <summary>
    /// The rating of one food. What was done with it stands behind it and hides the food from a lookup by the last
    /// word ("tomaten belegt"). Only words known to leave the histamine alone settle it then: behind any other
    /// ("tomaten fermentiert") the food still warns, but the line stays open.
    /// </summary>
    private (HistamineProfile? Histamine, bool IsOpen) HistamineOfFood(string name)
    {
        if (HistamineOfPlainFood(name) is { } histamine)
        {
            return (histamine, false);
        }

        if (AddingWords.BaseIn(name) is { } made)
        {
            return (HistamineOfPlainFood(made), false);
        }

        var plain = HarmlessWordsBehindFood().Replace(name, string.Empty);
        return plain != name && HistamineOfPlainFood(plain) is { } settled
            ? (settled, false)
            : (WordBehindFood().Replace(plain, string.Empty) is { } food && food != plain ? HistamineOfPlainFood(food) : null, true);
    }

    /// <summary>
    /// A name of two foods ("spinat-mais") is looked up by one of them, so a word that alone is
    /// rated stricter counts too, unless the list knows the name itself.
    /// </summary>
    private HistamineProfile? HistamineOfPlainFood(string name)
    {
        var histamine = LookupOne(name, name).Histamine;
        return histamine is null || IsListedAsWhole(name)
            ? histamine
            : Worst([histamine, .. name.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries)
                .Select(word => LookupOne(word, word).Histamine)
                .OfType<HistamineProfile>().Where(h => h.Class < histamine.Class)]);
    }

    /// <summary>
    /// The histamine of every food in a line that leaves something out and adds something: the ratings that warn, and
    /// whether an unrated food leaves the line open. Read before the line is split at an "und" or "oder", because the
    /// parts ("tomaten mit reis" of "tomaten mit reis und mais mit oder ohne butter") no longer show that. What the line
    /// adds outside its name ("Reis mit oder ohne Butter, <b>mit Tomaten</b>") no lookup by name sees at all. An unrated food
    /// may be stricter than the one that warns, so only the strictest class settles the line.
    /// </summary>
    private (List<HistamineProfile> Warnings, bool IsOpen) HistamineOfWholeLine(string canonicalName, string? rawText)
    {
        List<HistamineProfile> warnings = [];
        var isOpen = false;
        if (neutral.IsNonFood(canonicalName))
        {
            return (warnings, isOpen);
        }

        if (TraitMatcher.AddedApart(canonicalName) is { } parts)
        {
            (var histamine, isOpen) = HistamineWithAdded(canonicalName, traits.Match(canonicalName, canonicalName).Contains, parts.Food, parts.Added);
            if (histamine is { Class: not ToleranceClass.WellTolerated } warning)
            {
                warnings.Add(warning);
            }
        }

        if (rawText is null || !AddsFood(rawText))
        {
            return (warnings, isOpen && !IsWorst(warnings));
        }

        // Outside the name a word no list knows ("mit der Gabel zerdrückt") mostly is no food and leaves the line as it is.
        // A name with a "mit oder ohne" was never checked as a whole, so there it leaves it open.
        var isOptional = canonicalName.Contains(AddingWords.OptionalMark, StringComparison.Ordinal);
        foreach (var added in OutsideName(canonicalName, rawText))
        {
            var (rated, isUnrated) = HistaminesIn(added.Name);
            warnings.AddRange(rated.Where(h => h.Class != ToleranceClass.WellTolerated));
            isOpen |= isUnrated && ((isOptional && !added.Optional) || NamesKnownFood(added.Name));
        }

        return (warnings, isOpen && !IsWorst(warnings));
    }

    /// <summary>
    /// Whether the line may add a food outside its name: "Reis, gekocht, <b>mit Thunfisch</b>", or behind an "ohne", where
    /// more words than "mit" do (<see cref="AddingWords"/>).
    /// </summary>
    private static bool AddsFood(string rawText) =>
        rawText.Contains("mit", StringComparison.OrdinalIgnoreCase) || rawText.Contains("ohne", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The foods a line adds outside its name, in small letters like every name: the patterns for a pack or a word behind
    /// the food know no others. What was done with a food ("mit Milch verquirlt") is taken off, a state that changes it
    /// stays. What the food itself holds and the tool it was cut with are none the line adds.
    /// </summary>
    private IEnumerable<AddedFood> OutsideName(string canonicalName, string rawText) =>
#pragma warning disable CA1308 // lookup key is lower case by design
        TraitMatcher.AddedOutsideName(canonicalName, AddingWords.Respell(rawText))
            .SelectMany(a => FoodsWithPreparation(a.Name.ToLowerInvariant()).Select(food => a with { Name = food }))
            .Where(a => !TraitMatcher.IsInName(canonicalName, a.Name));
#pragma warning restore CA1308

    /// <summary>
    /// The foods of a text behind a "mit" with a state that changes them, without any other preparation: "milch
    /// verquirlt", "mehl zu streuseln verknetet", but both of "butter zu tomaten gegeben". None for "30 % fett" and "der
    /// knoblauchpresse gepresst".
    /// </summary>
    private IReadOnlyList<string> FoodsWithPreparation(string text)
    {
        var (food, words) = PreparationWords.Split(text);
        if (FoodParts.IsContent(food) || KitchenTools.IsOnly(food))
        {
            return [];
        }

        var preparation = string.Join(' ', words);
        if ((FoodsWorkedInto(text, food, preparation) ?? FoodsWithoutCircumstance(text, food, words)) is { } apart)
        {
            return apart;
        }

        if (words.Count == 0)
        {
            return [text];
        }

        if (food.Length == 0 || words.Any(PreparationWords.ChangesTheFood))
        {
            return Prepared(food, words);
        }

        // "rindfleisch gehackt" has a rating of its own, "butter weich gekocht" has none but the one of butter.
        var whole = $"{food} {preparation}";
        return [HistaminesIn(whole).IsOpen ? food : whole];
    }

    /// <summary>The foods on both sides of a "zu"; null when the text has none.</summary>
    private IReadOnlyList<string>? FoodsWorkedInto(string text, string food, string preparation)
    {
        if (WorkedInto().Match(food) is not { Success: true } into)
        {
            return null;
        }

        var result = into.Groups["what"].Value;
        return IsUnknownDish(result)
            ? [text]
            : [.. FoodsWithPreparation($"{food[..into.Index]} {preparation}".TrimEnd()),
                .. !Shape().IsMatch(result) && NamesKnownFood(result) ? FoodsWithPreparation($"{result} {preparation}".TrimEnd()) : []];
    }

    /// <summary>The foods without the last thing said about where, how long or how hot; null when there is none to take off.</summary>
    private IReadOnlyList<string>? FoodsWithoutCircumstance(string text, string food, IReadOnlyList<string> words)
    {
        if (Circumstance().Match(food) is not { Success: true } said)
        {
            return null;
        }

        var (inFront, what, preparation) = (food[..said.Index], said.Groups["what"].Value, string.Join(' ', words));
        var isFood = NamesKnownFood(what);
        if (KitchenTools.IsOnly(inFront))
        {
            return isFood ? FoodsWithPreparation($"{what} {preparation}".TrimEnd()) : [];
        }

        var changesTheFood = CuringMedium().IsMatch(said.Value) || (words.Any(PreparationWords.ChangesTheFood) && !KeepsTheFood().IsMatch(said.Value));
        var comesOff = words.Count > 0 && !isFood && !FoodInMedium.EndsWithPack(food);
        return (StaysWhole: changesTheFood || IsUnknownDish(what), comesOff) switch
        {
            (true, _) => [text],
            (_, true) => FoodsWithPreparation($"{inFront} {preparation}"),
            _ => null,
        };
    }

    /// <summary>A dish or sausage no list knows ("rotweinsauce", "knacker") may hold anything, so the text around it stays whole and leaves the line open.</summary>
    private bool IsUnknownDish(string text) => Dish().IsMatch(PreparationWords.Split(text).Food) && !NamesKnownFood(text);

    [GeneratedRegex(@"(?:sauce|so(?:ss|ß)e|suppe|salat|eintopf|ragout|gulasch|dressing|pesto|aufstrich|füllung|brühe|fond|sud|dip|chutney|wurst|würstchen|knacker)n?$", RegexOptions.CultureInvariant)]
    private static partial Regex Dish();

    /// <summary>
    /// What a food is worked into or added to ("butter <b>zu einem glatten teig</b> verknetet", "butter <b>zu tomaten</b>
    /// gegeben"). Not what it is for ("öl zum braten"), where the verb may read as a food.
    /// </summary>
    [GeneratedRegex(@"(?<=\S)\s+zu(?:[mr](?!\s+(?!kuchen|schinken)\p{L}+(?:en|eln|ern)$))?\s+(?<what>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex WorkedInto();

    /// <summary>A result that is only a form of what goes into it, although some of these words are known as foods.</summary>
    [GeneratedRegex("""
        (?<!\S)(?:(?:nudel|mürbe|pizza|knet|rühr|kuchen|brot)?teig(?:e|en)?|(?:kartoffel)?(?:pürees?|brei)|mus|streuseln?|bröseln?|krümeln?|masse|schaum|paste|creme|kugeln|klö(?:ss|ß)en|(?:ei)?schnee|baiser)$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Shape();

    /// <summary>
    /// Where, how long or how hot a food is prepared ("butter <b>in der pfanne</b> gebraten"). The caller keeps one that
    /// names a food ("zwiebeln in rotwein gekocht").
    /// </summary>
    [GeneratedRegex("""
        (?<=\S)\s+(?:
            (?:im|in|am|an|auf|bei|nach|unter|über|vor)\s+(?<what>(?:(?:der|dem|den|die|das|eine[mnr]?)\s+)?(?:\p{L}+e[mnr]\s+)?\p{L}+)
          | bei\s+(?:(?:ca\.?|etwa)\s+)?\d+(?:\s*[-–]\s*\d+)?\s*(?:°\s*c?|grad(?:\s+celsius)?)
          | (?:(?:ca\.?|etwa|mind\.?|mindestens)\s+)?\d+(?:\s*[-–]\s*\d+)?\s*(?:minuten?|min\.?|stunden?|std\.?|h|sekunden|sek\.?|tage?)(?:\s+lang)?
        )$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Circumstance();

    /// <summary>Smoke and curing change the food like "geräuchert" and "gepökelt" do, whatever verb stands behind them.</summary>
    [GeneratedRegex(@"\s(?:\p{L}*rauch|räucher\p{L}+|smoker|\p{L}*holz|(?:\p{L}+-?)?(?:salz|lake|sole|beize|marinade|essig|sud))$", RegexOptions.CultureInvariant)]
    private static partial Regex CuringMedium();

    /// <summary>A time or place that says nothing about how a food was cured, unlike "in zucker eingelegt".</summary>
    [GeneratedRegex(@"\d|\s(?:nacht|kühlschrank|schüssel|beutel|pfanne|ofen|backofen|grill)$", RegexOptions.CultureInvariant)]
    private static partial Regex KeepsTheFood();

    /// <summary>
    /// A swap changes one food, so it settles the histamine of the line only when nothing else the line adds outside
    /// its name warns: "Butter oder Margarine ohne Salz, mit Tomaten" keeps the tomatoes whichever fat is taken.
    /// </summary>
    private IReadOnlyList<Substitution> KeepingHistamineOutsideName(
        IReadOnlyList<Substitution> swaps, string canonicalName, string rawText, CookingContext context) =>
        !AddsFood(rawText) || neutral.IsNonFood(canonicalName)
            ? swaps
            : KeepingHistamineOf(OutsideName(canonicalName, rawText).Select(a => a.Name), swaps, context);

    /// <summary>
    /// The same for what the name itself adds: "Walnüsse mit oder ohne Rotwein" may still hold the wine when the nuts are
    /// swapped, and swapping the wine leaves the nuts.
    /// </summary>
    private IReadOnlyList<Substitution> KeepingHistamineInName(IReadOnlyList<Substitution> swaps, string canonicalName, CookingContext context) =>
        swaps.Count > 0 && TraitMatcher.AddedApart(AddingWords.Respell(canonicalName)) is { } parts
            ? KeepingHistamineOf(parts.Added.Select(a => a.Name).Prepend(parts.Food), swaps, context)
            : swaps;

    /// <summary>A swap that settles the histamine of a food itself is a swap for that food, any other leaves it in the dish.</summary>
    private IReadOnlyList<Substitution> KeepingHistamineOf(IEnumerable<string> foods, IReadOnlyList<Substitution> swaps, CookingContext context)
    {
        var warning = foods
            .Where(food => HistaminesIn(food).Rated.Exists(h => h.Class != ToleranceClass.WellTolerated))
            .Select(food => SingleSubstitutions(food, food, context)
                .Where(s => s.Fixes is null or { Histamine: true })
                .Select(s => s.ToDisplay).ToHashSet(StringComparer.OrdinalIgnoreCase))
            .ToList();
        return warning.Count == 0 ? swaps : [.. swaps
            .Select(s => warning.Exists(own => !own.Contains(s.ToDisplay)) ? KeepingHistamine(s) : s)
            .OfType<Substitution>()];
    }

    /// <summary>The swap without the histamine it settles; null when it settles nothing else.</summary>
    private static Substitution? KeepingHistamine(Substitution swap) => swap.Fixes switch
    {
        { Histamine: true, Lactose: false, Traits: FoodTraits.None } => null,
        { Histamine: true } fixes => swap with { Fixes = fixes with { Histamine = false } },
        _ => swap,
    };

    private static bool IsWorst(List<HistamineProfile> warnings) => warnings.Exists(h => h.Class == ToleranceClass.Avoid);

    private IntoleranceProfile? WithHistamineOfWholeLine(IntoleranceProfile? profile, string canonicalName, string rawText)
    {
        var (warnings, _) = HistamineOfWholeLine(canonicalName, rawText);
        return warnings.Count == 0 ? profile : (profile ?? new(warnings[0], new(LactoseLoad.None))) with
        {
            Histamine = Worst([.. warnings, .. profile is null ? [] : new[] { profile.Histamine }]),
        };
    }

    /// <summary>
    /// Serving, cutting and cooking words that make a food no worse. An allow list on purpose: a word it lacks
    /// ("gereift", "vom Vortag") costs an honest "not checked".
    /// </summary>
    [GeneratedRegex(@"(?:\s+(?:belegt|bestreut|bestrichen|betr(?:ä|ae)ufelt|(?:ü|ue)berbacken|(?:ü|ue)bergossen|gef(?:ü|ue)llt|gew(?:ü|ue)rzt|verfeinert|serviert|garniert"
        + @"|dekoriert|angerichtet|vermischt|gemischt|vermengt|verr(?:ü|ue)hrt|umwickelt|abgeschmeckt|gekocht|gegart|gebraten|gebacken|ger(?:ö|oe)stet|ged(?:ü|ue)nstet"
        + @"|ged(?:ä|ae)mpft|gerieben|geraspelt|gehobelt|gehackt|gemahlen|geschnitten|gew(?:ü|ue)rfelt|gesch(?:ä|ae)lt|zerdr(?:ü|ue)ckt|p(?:ü|ue)riert"
        + "|fein|grob|frisch|roh|wahlweise|optional|(?:in|[ai]m)" + AddingWords.Shape + "|" + AddingWords.OnNoFood + "))+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HarmlessWordsBehindFood();

    /// <summary>What else stands behind a food ("mit Tomaten fermentiert", "obendrauf", "vom Vortag") and hides its rating by the last word.</summary>
    [GeneratedRegex(@"\s+(?:\p{Ll}+(?:t|en)|obendrauf|natur|(?:als|vom)\s+\p{L}+)$", RegexOptions.CultureInvariant)]
    private static partial Regex WordBehindFood();
}
