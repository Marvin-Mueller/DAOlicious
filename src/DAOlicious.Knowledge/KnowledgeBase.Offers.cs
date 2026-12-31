using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Lines that offer to leave something out ("Nudeln, evtl. ohne Knoblauch, in Sahnesauce"). Where the
/// exclusion ends is a guess, so such a line is read without the offered part, which leaves nothing out, with a
/// certain "ohne", with one that ends at the next food, and with a "mit oder ohne". "und/oder" is read as "und" too,
/// and a choice of free-from words ("vegan oder laktosefrei") once per word. "Butter (vegan: Margarine)" is read without its stand-in.
/// The strictest reading counts on every axis, so an offer never makes a line milder than the same line without it.
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>One way to read a line. A <see cref="IsKind"/> is the line with one of the kinds it leaves to choose.</summary>
    private readonly record struct Reading(string Name, string Line, bool IsKind = false, bool IsMilkFree = false);

    private List<Reading> ReadingsOf(string canonicalName, string? rawText)
    {
        var line = rawText ?? string.Empty;
        var name = WithAndOr(canonicalName, line);
        var written = ReadingsOfOffers(name, line);
        List<Reading> offers = [.. written, .. written.SelectMany(WithoutStandIn).Distinct()];
        List<Reading> readings = [.. offers, .. offers.SelectMany(KindsOf).Distinct()];
        // "tomaten und/oder reis" is looked up by its last food as long as nothing splits it. Both may be in the dish.
        return name.Contains(AndOr, StringComparison.Ordinal) ? [.. readings, .. readings.Select(r => WithAndOrAs(" und ", r))] : readings;
    }

    private IEnumerable<Reading> WithoutStandIn(Reading line) =>
        OfferedFreeWords.ReadingsWithoutStandIn(line.Name, line.Line, food => food.Length > 0 && ProfileOf(new Reading(food, food)) is not null)
            .Select(r => new Reading(r.Name, r.Line));

    /// <summary>Milk leaves a line of one food only: in "Butter, vegan oder milchfrei, und Sahne" the cream still holds it.</summary>
    private IEnumerable<Reading> KindsOf(Reading offer) =>
        from kind in OfferedFreeWords.ReadingsPerPick(offer.Name, offer.Line)
        let reading = new Reading(kind.Name, kind.Line, IsKind: true)
        select reading with { IsMilkFree = kind.MilkFree && IsOneFood(reading) };

    /// <summary>Whether the line names one food and nothing next to it, whatever kind of it is meant.</summary>
    private bool IsOneFood(Reading reading)
    {
        var food = WithoutKinds(reading);
        return NamesOneFood(food.Name) && SaysOnlyTheChoice(food.Name, food.Line);
    }

    private static Reading WithoutKinds(Reading reading) =>
        new(OfferedFreeWords.WithoutKinds(reading.Name), OfferedFreeWords.WithoutKinds(reading.Line));

    /// <summary>
    /// The readings that tell what is unknown, which no free-from word changes. "und/oder" opens no gap that a plain "oder" has not, which already tells two
    /// states of one food ("rote und/oder orange Paprika") from two foods.
    /// </summary>
    private static IEnumerable<Reading> ReadingsForGap(string canonicalName, string? rawText)
    {
        var line = rawText ?? string.Empty;
        return ReadingsOfOffers(WithAndOr(canonicalName, line), line).Select(r => WithAndOrAs(" oder ", r));
    }

    private static List<Reading> ReadingsOfOffers(string name, string line) =>
        [new(name, line), .. OfferedFreeWords.OtherReadings(AddingWords.Respell(name), line).Distinct().Select(r => new Reading(r.Name, r.Line))];

    private static Reading WithAndOrAs(string joiner, Reading reading) =>
        reading.Name.Contains(AndOr, StringComparison.Ordinal)
            ? reading with { Name = reading.Name.Replace(AndOr, joiner, StringComparison.Ordinal), Line = AndOrInLine().Replace(reading.Line, joiner) }
            : reading;

    private IntoleranceProfile? ProfileOf(Reading reading)
    {
        var ((name, line), choice, alternatives) = WithoutOffers(reading);
        var profile = alternatives is null ? SingleProfile(name, line) : EitherOrProfile(choice, alternatives, line);
        var whole = WithLostFish(WithHistamineOfWholeLine(profile, choice, line), choice, line);
        return whole is not null && reading.IsMilkFree
            ? whole with { Contains = whole.Contains & ~FoodTraits.Milk, MayContain = whole.MayContain & ~FoodTraits.Milk }
            : whole;
    }

    /// <summary>
    /// Whether the title of the recipe names the animal of the line (<see cref="TraitMatcher.SettlesByTitle"/>). "Hackfleisch,
    /// vegan oder normal" leaves the meat to one of its kinds, so every kind with meat in it has to be open.
    /// </summary>
    internal bool SettlesByTitle(string canonicalName, string rawText)
    {
        if (traits.SettlesByTitle(canonicalName, rawText))
        {
            return true;
        }

        List<Reading> withMeat = [.. ReadingsOf(canonicalName, rawText).Where(r => r.IsKind && ProfileOf(r) is { } p && p.ToLoad().AnyTraits.HasFlag(FoodTraits.Meat))];
        return withMeat.Count > 0 && withMeat.TrueForAll(r => traits.SettlesByTitle(r.Name, r.Line));
    }

    private KnowledgeGap GapOf(Reading reading)
    {
        var ((name, line), choice, alternatives) = WithoutOffers(reading);
        var gap = alternatives is null
            ? SingleGap(name, line, line)
            : KnowledgeGapRule.Combine(alternatives.Select(a => SingleGap(a, a, line)));
        return HistamineOfWholeLine(choice, line).IsOpen || LosesAFood(reading, choice, line)
            ? KnowledgeGapRule.Combine([gap, KnowledgeGap.Histamine])
            : gap;
    }

    private IReadOnlyList<Substitution> SwapsOf(Reading reading, CookingContext context)
    {
        var ((_, line), choice, alternatives) = WithoutOffers(reading);
        var swaps = alternatives is null
            ? SingleSubstitutions(OfferedFreeWords.Drop(reading.Name, reading.Line).Name, line, context)
            : EitherOrSubstitutions(choice, alternatives, line, context);
        return KeepingHistamineBesidePickle(KeepingHistamineOutsideName(swaps, choice, line, context), choice, line);
    }

    /// <summary>The line as it is rated: without its offers, with "mit oder ohne" as one word, and what it leaves to choose.</summary>
    private ((string Name, string Line) Plain, string Choice, string[]? Alternatives) WithoutOffers(Reading reading)
    {
        var name = AddingWords.Respell(reading.Name);
        var (choice, alternatives) = ChoiceOf(name, reading.Line);
        return (OfferedFreeWords.Drop(name, reading.Line), choice, alternatives);
    }

    /// <summary>Only what forgives every reading forgives the line: freshness of its worst foods, heat for a kind nothing brings heat stable.</summary>
    private static IntoleranceProfile? Strictest(IReadOnlyList<IntoleranceProfile> readings)
    {
        if (readings.Count < 2)
        {
            return readings.Count == 0 ? null : readings[0];
        }

        var load = readings.Select(r => r.ToLoad()).Aggregate((a, b) => a.Combine(b));
        var stable = readings.Aggregate(FoodTraits.None, (all, r) => all | (r.ToLoad().AnyTraits & ~r.HeatLabile));
        return new IntoleranceProfile(
            new HistamineProfile(
                load.Histamine,
                readings.Aggregate(HistamineMechanisms.None, (all, r) => all | r.Histamine.Mechanisms),
                readings.Where(r => r.Histamine.Class == load.Histamine).All(r => r.Histamine.FreshnessDependent)),
            new LactoseProfile(load.Lactose))
        {
            Contains = load.Contains,
            MayContain = load.MayContain,
            HeatLabile = readings.Aggregate(FoodTraits.None, (all, r) => all | r.HeatLabile) & ~stable,
        };
    }

    /// <summary>
    /// A swap settles only what it settles in every reading. One that a reading does not offer is a swap for
    /// another food there, so whatever that reading carries stays in the dish. Not so when the readings are kinds of
    /// one food: the swap takes the place of that food, whatever kind it is.
    /// </summary>
    private IReadOnlyList<Substitution> SettlingEveryReading(string canonicalName, List<Reading> lines, CookingContext context)
    {
        List<(Reading Line, IntoleranceProfile? Profile, IReadOnlyList<Substitution> Swaps)> readings = [.. lines.Select(l => (l, ProfileOf(l), SwapsOf(l, context)))];
        if (readings.Count == 1)
        {
            return readings[0].Swaps;
        }

        var asWritten = readings[0].Swaps;
        var hasKinds = lines.Exists(l => l.IsKind);
        var isOneFood = hasKinds && lines.TrueForAll(IsOneFood);
        Lazy<IReadOnlyList<Substitution>> ofPlainFood = new(() => hasKinds ? SwapsOf(WithoutKinds(lines[0]), context) : []);
        List<Substitution> settled = [.. readings
            .SelectMany(r => r.Swaps.Select(s => (Swap: s, Offered: r.Swaps, r.Line.IsKind)))
            .Where(x => TwinIn(asWritten, x.Swap, x.Offered) is { } twin ? IsNamedLike(twin, x.Swap) : !(x.IsKind && IsAlternativeOfLine(x.Swap)))
            .DistinctBy(x => x.Swap.LabelCheck ? string.Empty : x.Swap.ToDisplay, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Swap.LabelCheck ? OfEveryLabel(x.Swap) : readings.Aggregate((Substitution?)x.Swap, (swap, r) => SettledIn(swap, r.Profile, TwinOf(x.Swap, x.Offered, r.Swaps)?.Fixes)))
            .OfType<Substitution>()];
        return hasKinds ? [.. settled.Select(BesideItsProduct).OfType<Substitution>()] : settled;

        // "vegetarisches/veganes Hack" is one alternative of the line as it is written, which its readings call differently. Two of
        // them ("vegane oder laktosefreie Sahne oder Butter") are two products and never twins of each other.
        Substitution? TwinOf(Substitution swap, IReadOnlyList<Substitution> offered, IReadOnlyList<Substitution> there)
        {
            return ReferenceEquals(offered, asWritten) || ReferenceEquals(there, asWritten)
                ? TwinIn(there, swap, offered)
                : there.FirstOrDefault(s => !s.LabelCheck && IsNamedLike(s, swap));
        }

        // The label tells of every product in the line, but takes nothing away that is certainly in one of them.
        Substitution? OfEveryLabel(Substitution check)
        {
            var load = readings.Select(r => r.Profile?.ToLoad() ?? IngredientLoad.Harmless).Aggregate((a, b) => a.Combine(b));
            return load.MayContain == FoodTraits.None ? null : check with { Fixes = check.Fixes! with { Traits = load.MayContain } };
        }

        // "Glutenfreie Nudeln" may be a swap and a product to check. The check goes when the swap solves as much, and else it is
        // about the food of every kind, so the two are not called the same.
        Substitution? BesideItsProduct(Substitution swap)
        {
            var product = swap.LabelCheck ? settled.Find(s => !s.LabelCheck && IsNamedLike(s, swap)) : null;
            var solved = (product?.Fixes?.Traits ?? ~FoodTraits.None) & ~(product?.Fixes?.Brings?.AnyTraits ?? FoodTraits.None);
            var solvesAsMuch = product is not null && (swap.Fixes!.Traits & ~solved) == FoodTraits.None;
            return (product, solvesAsMuch) switch
            {
                (null, _) => swap,
                (_, true) => null,
                _ => swap with { ToDisplay = DisplayName(OfferedFreeWords.WithoutKinds(canonicalName)) },
            };
        }

        Substitution? SettledIn(Substitution? swap, IntoleranceProfile? profile, SubstitutionFixes? twin)
        {
            if (swap?.Fixes is not { } fixes || (twin is null && hasKinds && (isOneFood || ReplacesTheLine(swap)) && OfferedFreeWords.NamesOneKindAtMost(swap.ToDisplay)))
            {
                return swap;
            }

            // The kind may be free of what the swap is listed for ("glutenfreies Mehl zum Bestäuben"), but it is the same food.
            twin ??= ofPlainFood.Value.FirstOrDefault(s => !s.LabelCheck && IsNamedLike(s, swap))?.Fixes;
            var load = profile?.ToLoad() ?? IngredientLoad.Harmless;
            var left = fixes with
            {
                Histamine = fixes.Histamine && (twin is { Histamine: true } || load.Histamine == ToleranceClass.WellTolerated),
                Lactose = fixes.Lactose && (twin is { Lactose: true } || load.Lactose == LactoseLoad.None),
                Traits = fixes.Traits & ((twin?.Traits ?? FoodTraits.None) | ~load.AnyTraits),
                Brings = twin?.Brings is { } more ? more.Combine(fixes.Brings ?? IngredientLoad.Harmless) : fixes.Brings,
                KeptPollen = fixes.KeptPollen | (twin?.KeptPollen ?? (load.AnyTraits & PollenKinds.Kinds)),
            };
            return left is { Histamine: false, Lactose: false, Traits: FoodTraits.None } && fixes != left ? null : swap with { Fixes = left };
        }
    }

    /// <summary>
    /// The same swap in another reading. An alternative the line names itself may be called differently there ("vegetarisches/veganes
    /// Hack" and "veganes Hack"), so it is found by its place among them. A label check is no twin of the product it is named like.
    /// </summary>
    private static Substitution? TwinIn(IReadOnlyList<Substitution> swaps, Substitution swap, IReadOnlyList<Substitution> offered)
    {
        if (swaps.FirstOrDefault(s => !s.LabelCheck && IsNamedLike(s, swap)) is { } sameName)
        {
            return sameName;
        }

        List<Substitution> own = [.. offered.Where(IsAlternativeOfLine)];
        List<Substitution> there = [.. swaps.Where(IsAlternativeOfLine)];
        var place = own.IndexOf(swap);
        return place >= 0 && own.Count == there.Count ? there[place] : null;
    }

    /// <summary>A pick of an either-or line, or a swap for one of its foods, takes the place of all of them, and says itself what it brings.</summary>
    private static bool ReplacesTheLine(Substitution swap) => swap.Fixes is { Histamine: true, Lactose: true, Traits: ~FoodTraits.None };

    private static bool IsNamedLike(Substitution a, Substitution b) => string.Equals(a.ToDisplay, b.ToDisplay, StringComparison.OrdinalIgnoreCase);

    private static bool IsAlternativeOfLine(Substitution swap) => swap.Note == EitherOrNote;
}
