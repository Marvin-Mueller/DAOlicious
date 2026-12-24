using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Lines that offer to leave something out ("Nudeln, evtl. ohne Knoblauch, in Sahnesauce"). Where the
/// exclusion ends is a guess, so such a line is read without the offered part, which leaves nothing out, with a
/// certain "ohne", with one that ends at the next food, and with a "mit oder ohne". "und/oder" is read as "und" too,
/// and a choice of free-from words ("vegan oder laktosefrei") once per word.
/// The strictest reading counts on every axis, so an offer never makes a line milder than the same line without it.
/// </summary>
public sealed partial class KnowledgeBase
{
    private static List<(string Name, string Line)> ReadingsOf(string canonicalName, string? rawText)
    {
        var line = rawText ?? string.Empty;
        var name = WithAndOr(canonicalName, line);
        var offers = ReadingsOfOffers(name, line);
        List<(string Name, string Line)> readings = [.. offers, .. offers.SelectMany(r => OfferedFreeWords.ReadingsPerPick(r.Name, r.Line)).Distinct()];
        // "tomaten und/oder reis" is looked up by its last food as long as nothing splits it. Both may be in the dish.
        return name.Contains(AndOr, StringComparison.Ordinal) ? [.. readings, .. readings.Select(r => WithAndOrAs(" und ", r))] : readings;
    }

    /// <summary>
    /// The readings that tell what is unknown, which no free-from word changes. "und/oder" opens no gap that a plain "oder" has not, which already tells two
    /// states of one food ("rote und/oder orange Paprika") from two foods.
    /// </summary>
    private static IEnumerable<(string Name, string Line)> ReadingsForGap(string canonicalName, string? rawText)
    {
        var line = rawText ?? string.Empty;
        return ReadingsOfOffers(WithAndOr(canonicalName, line), line).Select(r => WithAndOrAs(" oder ", r));
    }

    private static List<(string Name, string Line)> ReadingsOfOffers(string name, string line) =>
        [(name, line), .. OfferedFreeWords.OtherReadings(AddingWords.Respell(name), line).Distinct()];

    private static (string Name, string Line) WithAndOrAs(string joiner, (string Name, string Line) reading) =>
        reading.Name.Contains(AndOr, StringComparison.Ordinal)
            ? (reading.Name.Replace(AndOr, joiner, StringComparison.Ordinal), AndOrInLine().Replace(reading.Line, joiner))
            : reading;

    private IntoleranceProfile? ProfileOf((string Name, string Line) reading)
    {
        var ((name, line), choice, alternatives) = WithoutOffers(reading);
        var profile = alternatives is null ? SingleProfile(name, line) : EitherOrProfile(choice, alternatives, line);
        return WithHistamineOfWholeLine(profile, choice, line);
    }

    private KnowledgeGap GapOf((string Name, string Line) reading)
    {
        var ((name, line), choice, alternatives) = WithoutOffers(reading);
        var gap = alternatives is null
            ? SingleGap(name, line, line)
            : KnowledgeGapRule.Combine(alternatives.Select(a => SingleGap(a, a, line)));
        return HistamineOfWholeLine(choice, line).IsOpen
            ? KnowledgeGapRule.Combine([gap, KnowledgeGap.Histamine])
            : gap;
    }

    private IReadOnlyList<Substitution> SwapsOf((string Name, string Line) reading, CookingContext context)
    {
        var ((_, line), choice, alternatives) = WithoutOffers(reading);
        var swaps = alternatives is null
            ? SingleSubstitutions(OfferedFreeWords.Drop(reading.Name, reading.Line).Name, line, context)
            : EitherOrSubstitutions(choice, alternatives, line, context);
        return KeepingHistamineBesidePickle(KeepingHistamineOutsideName(swaps, choice, line, context), choice, line);
    }

    /// <summary>The line as it is rated: without its offers, with "mit oder ohne" as one word, and what it leaves to choose.</summary>
    private ((string Name, string Line) Plain, string Choice, string[]? Alternatives) WithoutOffers((string Name, string Line) reading)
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
    /// another food there, so whatever that reading carries stays in the dish.
    /// </summary>
    private static IReadOnlyList<Substitution> SettlingEveryReading(IReadOnlyList<(IntoleranceProfile? Profile, IReadOnlyList<Substitution> Swaps)> readings)
    {
        if (readings.Count == 1)
        {
            return readings[0].Swaps;
        }

        List<Substitution> settled = [.. readings
            .SelectMany(r => r.Swaps.Select(s => (Swap: s, Offered: r.Swaps)))
            // "vegetarisches/veganes Hack" is one alternative of its line, and no third and fourth one next to it.
            .Where(x => TwinIn(readings[0].Swaps, x.Swap, x.Offered) is not { } twin || IsNamedLike(twin, x.Swap))
            .DistinctBy(x => x.Swap.LabelCheck ? string.Empty : x.Swap.ToDisplay, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Swap.LabelCheck ? OfEveryLabel(x.Swap) : readings.Aggregate((Substitution?)x.Swap, (swap, r) => SettledIn(swap, r, TwinIn(r.Swaps, x.Swap, x.Offered)?.Fixes)))
            .OfType<Substitution>()];

        // A kind that is a swap of its own ("laktosefreie Brühe") is no product to check as well.
        return [.. settled.Where(s => !s.LabelCheck || !settled.Exists(other => !other.LabelCheck && IsNamedLike(other, s)))];

        // The label tells of every product in the line, but takes nothing away that is certainly in one of them.
        Substitution OfEveryLabel(Substitution check)
        {
            var load = readings.Select(r => r.Profile?.ToLoad() ?? IngredientLoad.Harmless).Aggregate((a, b) => a.Combine(b));
            return check with { Fixes = check.Fixes! with { Traits = load.MayContain } };
        }

        static Substitution? SettledIn(Substitution? swap, (IntoleranceProfile? Profile, IReadOnlyList<Substitution> Swaps) reading, SubstitutionFixes? twin)
        {
            if (swap?.Fixes is not { } fixes)
            {
                return swap;
            }

            var load = reading.Profile?.ToLoad() ?? IngredientLoad.Harmless;
            var settled = fixes with
            {
                Histamine = fixes.Histamine && (twin?.Histamine ?? (load.Histamine == ToleranceClass.WellTolerated)),
                Lactose = fixes.Lactose && (twin?.Lactose ?? (load.Lactose == LactoseLoad.None)),
                Traits = fixes.Traits & (twin?.Traits ?? ~load.AnyTraits),
                Brings = twin?.Brings is { } more ? more.Combine(fixes.Brings ?? IngredientLoad.Harmless) : fixes.Brings,
                KeptPollen = fixes.KeptPollen | (twin?.KeptPollen ?? (load.AnyTraits & PollenKinds.Kinds)),
            };
            return settled is { Histamine: false, Lactose: false, Traits: FoodTraits.None } && fixes != settled ? null : swap with { Fixes = settled };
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

    private static bool IsNamedLike(Substitution a, Substitution b) => string.Equals(a.ToDisplay, b.ToDisplay, StringComparison.OrdinalIgnoreCase);

    private static bool IsAlternativeOfLine(Substitution swap) => swap.Note == EitherOrNote;
}
