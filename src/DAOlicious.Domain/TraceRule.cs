namespace DAOlicious.Domain;

/// <summary>
/// "May contain" statements of a scanned product (ADR 0032 item 6): which traces concern a
/// person, and which of those count for the light because the person avoids traces too
/// (<see cref="IntoleranceSettings.TracesToo"/>). Pure; recipes have no traces.
/// </summary>
public static class TraceRule
{
    /// <summary>
    /// Which of the product's "may contain" traits this person avoids, and which of those count
    /// because they avoid traces too. A trace of a family ("nuts") concerns everyone who avoids
    /// one of its members ("hazelnut"); the result keeps the traits as the label names them.
    /// </summary>
    /// <param name="traces">Traits of the "may contain" list.</param>
    /// <param name="settings">The person's settings.</param>
    public static (FoodTraits Avoided, FoodTraits Counted) For(FoodTraits traces, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var avoid = settings.EffectiveAvoid;
        var strict = TraitFamilies.Expand(settings.TracesToo) & avoid;
        var avoided = FoodTraits.None;
        var counted = FoodTraits.None;
        foreach (var trace in Enum.GetValues<FoodTraits>())
        {
            if (trace == FoodTraits.None || !traces.HasFlag(trace))
            {
                continue;
            }

            var covers = TraitFamilies.Expand(trace);
            if ((covers & avoid) != FoodTraits.None)
            {
                avoided |= trace;
            }

            if ((covers & strict) != FoodTraits.None)
            {
                counted |= trace;
            }
        }

        return (avoided, counted);
    }

    /// <summary>
    /// True when the label names gluten but not wheat and someone avoids wheat but not gluten: the
    /// gluten may be wheat, which only the producer knows. A note, it never changes the light.
    /// </summary>
    public static bool GlutenMayBeWheat(FoodTraits traces, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(audience);
        return traces.HasFlag(FoodTraits.Gluten) && !traces.HasFlag(FoodTraits.Wheat)
            && audience.Any(s => (s.EffectiveAvoid & (FoodTraits.Wheat | FoodTraits.Gluten)) == FoodTraits.Wheat);
    }

    /// <summary>The same for a group: a trace concerns the group when it concerns anyone in it.</summary>
    public static (FoodTraits Avoided, FoodTraits Counted) For(FoodTraits traces, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(audience);
        return audience.Select(s => For(traces, s))
            .Aggregate((FoodTraits.None, FoodTraits.None), (all, one) => (all.Item1 | one.Avoided, all.Item2 | one.Counted));
    }
}
