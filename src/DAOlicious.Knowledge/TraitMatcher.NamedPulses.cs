using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Dishes that are made of one pulse unless their name says another: "Dal" is lentils, but
/// "Kichererbsen-Dal" is chickpeas.
/// </summary>
public sealed partial class TraitMatcher
{
    private const string AnyPulseDish = "dal";

    /// <summary>
    /// Made of chickpeas by definition: with another pulse in the name they are often only stretched
    /// with it, so the chickpea stays possible.
    /// </summary>
    private static readonly string[] ChickpeaDishes = ["hummus", "falafel"];

    /// <summary>Takes the usual pulse from a dish that stands right behind the one it is made of.</summary>
    private static List<(TraitEntry Entry, int End)> WithNamedPulses(
        List<(TraitEntry Entry, int End)> found, string text, string written, string canonicalContent)
    {
        if (!found.Exists(f => IsPulseDish(f.Entry)))
        {
            return found;
        }

        // The name and the line are two texts: the last word of one does not describe the first of the other.
        List<int> gaps = [.. LooseGaps(written), Fold(canonicalContent).Length];
        return found.ConvertAll(dish =>
            IsPulseDish(dish.Entry) && found.Exists(pulse => NamesPulseOf(pulse, dish, text, gaps))
                ? (dish.Entry with
                {
                    Contains = dish.Entry.Contains & ~LegumeKinds.Pulses,
                    MayContain = dish.Entry.Key == AnyPulseDish
                        ? dish.Entry.MayContain & ~LegumeKinds.Pulses
                        : dish.Entry.MayContain | (dish.Entry.Contains & LegumeKinds.Pulses),
                }, dish.End)
                : dish);
    }

    private static bool IsPulseDish(TraitEntry entry) =>
        entry.Key == AnyPulseDish || ChickpeaDishes.Contains(entry.Key, StringComparer.Ordinal);

    /// <summary>
    /// "linse|n dal", "linse|nhummus". Only dried pulses, which are the ones rich in GOS: green beans
    /// or snow peas in front are a vegetable in the dish ("Zuckerschoten-Dal").
    /// </summary>
    private static bool NamesPulseOf((TraitEntry Entry, int End) pulse, (TraitEntry Entry, int End) dish, string text, List<int> gaps)
    {
        var start = dish.End - dish.Entry.Key.Length;
        return !IsPulseDish(pulse.Entry)
            && (pulse.Entry.Contains & LegumeKinds.Pulses) != FoodTraits.None
            && pulse.Entry.Contains.HasFlag(FoodTraits.Gos)
            && pulse.End <= start
            && text[pulse.End..start] is "" or " " or "n" or "n "
            && !gaps.Exists(g => pulse.End <= g && g < start);
    }
}
