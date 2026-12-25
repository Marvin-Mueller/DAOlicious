namespace DAOlicious.Domain;

/// <summary>
/// Grains with gluten other than wheat that a "may contain" statement names. Unless <see cref="Open"/>
/// stands next to them the statement means no further grain, so any of them rules wheat out.
/// </summary>
[Flags]
public enum GlutenGrains
{
    /// <summary>No grain is named, or the statement leaves open which others it means.</summary>
    None = 0,

    /// <summary>Rye.</summary>
    Rye = 1,

    /// <summary>Barley.</summary>
    Barley = 2,

    /// <summary>Oats.</summary>
    Oats = 4,

    /// <summary>The statement names a grain and leaves open which others it means ("rye and other cereals").</summary>
    Open = 8,
}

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

            var covers = TraitFamilies.CouldBe(trace);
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
    /// True when the label names gluten but no grain and someone avoids wheat but not gluten: the
    /// gluten may be wheat, which only the producer knows. A note, it never changes the light.
    /// </summary>
    /// <param name="traces">Traits of the "may contain" list.</param>
    /// <param name="grains">Grains the gluten is from, as the label names them.</param>
    /// <param name="audience">The settings of the people of "Today for".</param>
    public static bool GlutenMayBeWheat(FoodTraits traces, GlutenGrains grains, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(audience);
        return traces.HasFlag(FoodTraits.Gluten) && !traces.HasFlag(FoodTraits.Wheat) && (grains == GlutenGrains.None || grains.HasFlag(GlutenGrains.Open))
            && audience.Any(s => (s.EffectiveAvoid & (FoodTraits.Wheat | FoodTraits.Gluten)) == FoodTraits.Wheat);
    }

    /// <summary>
    /// The same for someone who avoids rye but not gluten. A label that names wheat, barley or oats
    /// alone means that grain.
    /// </summary>
    /// <param name="traces">Traits of the "may contain" list.</param>
    /// <param name="grains">Grains the gluten is from, as the label names them.</param>
    /// <param name="audience">The settings of the people of "Today for".</param>
    public static bool GlutenMayBeRye(FoodTraits traces, GlutenGrains grains, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(audience);
        var namesNoGrain = grains == GlutenGrains.None && !traces.HasFlag(FoodTraits.Wheat);
        return traces.HasFlag(FoodTraits.Gluten) && !traces.HasFlag(FoodTraits.Rye)
            && (namesNoGrain || grains.HasFlag(GlutenGrains.Open))
            && audience.Any(s => (s.EffectiveAvoid & (FoodTraits.Rye | FoodTraits.Gluten)) == FoodTraits.Rye);
    }

    /// <summary>The same for a group: a trace concerns the group when it concerns anyone in it.</summary>
    public static (FoodTraits Avoided, FoodTraits Counted) For(FoodTraits traces, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(audience);
        return audience.Select(s => For(traces, s))
            .Aggregate((FoodTraits.None, FoodTraits.None), (all, one) => (all.Item1 | one.Avoided, all.Item2 | one.Counted));
    }
}
