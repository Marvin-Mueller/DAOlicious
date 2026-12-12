namespace DAOlicious.Domain;

/// <summary>
/// The six FODMAP groups as they are reintroduced one at a time. Five are food traits
/// (<see cref="Fodmap.Traits"/>); lactose is its own axis (<see cref="IntoleranceSettings.LactoseActive"/>).
/// Persisted by name.
/// </summary>
public enum FodmapGroup
{
    /// <summary>No group (not a FODMAP test).</summary>
    None = 0,

    /// <summary>Excess fructose.</summary>
    Fructose = 1,

    /// <summary>Lactose.</summary>
    Lactose = 2,

    /// <summary>Sorbitol.</summary>
    Sorbitol = 3,

    /// <summary>Mannitol.</summary>
    Mannitol = 4,

    /// <summary>Galacto-oligosaccharides.</summary>
    Gos = 5,

    /// <summary>Fructans.</summary>
    Fructans = 6,
}

/// <summary>What the reintroduction of one FODMAP group showed so far.</summary>
/// <param name="Group">The group.</param>
/// <param name="Tests">Test meals for it since the low FODMAP diet started.</param>
/// <param name="WithComplaints">Of those, followed by complaints within <see cref="DiaryPatterns.Window"/>.</param>
/// <param name="Avoided">Whether the person's settings avoid the group right now (the personal result).</param>
public sealed record FodmapGroupResult(FodmapGroup Group, int Tests, int WithComplaints, bool Avoided);

/// <summary>
/// Low FODMAP in diary phases (wish 8b, on top of ADR 0025): avoid all six groups, reintroduce
/// one group at a time with test meals, and keep the personal result in the person's settings,
/// where it lives anyway: a group that went well is no longer avoided, one that did not stays.
/// Pure: reads entries and settings, returns new settings; guidance only, no diagnosis.
/// </summary>
public static class FodmapPhases
{
    /// <summary>The six groups in the order they are usually reintroduced in published leaflets.</summary>
    public static readonly IReadOnlyList<FodmapGroup> Groups =
    [
        FodmapGroup.Fructose, FodmapGroup.Lactose, FodmapGroup.Sorbitol,
        FodmapGroup.Mannitol, FodmapGroup.Gos, FodmapGroup.Fructans,
    ];

    /// <summary>Recommended length of the avoidance phase in weeks (from, to).</summary>
    public static readonly (int From, int To) AvoidanceWeeks = (2, 6);

    /// <summary>Test days per group (rising amounts), before a break of the same length.</summary>
    public const int DaysPerGroup = 3;

    /// <summary>The trait of a group; lactose has none (it is the lactose switch).</summary>
    public static FoodTraits Trait(FodmapGroup group) => group switch
    {
        FodmapGroup.Fructose => FoodTraits.Fructose,
        FodmapGroup.Sorbitol => FoodTraits.Sorbitol,
        FodmapGroup.Mannitol => FoodTraits.Mannitol,
        FodmapGroup.Gos => FoodTraits.Gos,
        FodmapGroup.Fructans => FoodTraits.Fructans,
        FodmapGroup.Lactose => FoodTraits.None,
        FodmapGroup.None => FoodTraits.None,
        _ => FoodTraits.None,
    };

    /// <summary>Whether the settings avoid a group.</summary>
    public static bool Avoids(IntoleranceSettings settings, FodmapGroup group)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return group switch
        {
            FodmapGroup.None => false,
            FodmapGroup.Lactose => settings.LactoseActive,
            FodmapGroup.Fructose or FodmapGroup.Sorbitol or FodmapGroup.Mannitol or FodmapGroup.Gos or FodmapGroup.Fructans => settings.Avoid.HasFlag(Trait(group)),
            _ => false,
        };
    }

    /// <summary>The settings for the avoidance phase: all six groups avoided, the rest unchanged.</summary>
    public static IntoleranceSettings AvoidAll(IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings with { LactoseActive = true, Avoid = settings.Avoid | Fodmap.Traits };
    }

    /// <summary>
    /// The settings after a group's result: tolerated means the group is no longer avoided,
    /// otherwise it stays avoided. Everything else stays as it is.
    /// </summary>
    public static IntoleranceSettings WithResult(IntoleranceSettings settings, FodmapGroup group, bool tolerated)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return group switch
        {
            FodmapGroup.None => settings,
            FodmapGroup.Lactose => settings with { LactoseActive = !tolerated },
            FodmapGroup.Fructose or FodmapGroup.Sorbitol or FodmapGroup.Mannitol or FodmapGroup.Gos or FodmapGroup.Fructans => settings with { Avoid = tolerated ? settings.Avoid & ~Trait(group) : settings.Avoid | Trait(group) },
            _ => settings,
        };
    }

    /// <summary>
    /// The latest low FODMAP avoidance start, to the minute (meal times are typed to the
    /// minute); <see cref="DateTimeOffset.MinValue"/> when there is none.
    /// </summary>
    public static DateTimeOffset CycleStart(IEnumerable<DiaryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return entries
            .Where(e => e is { Kind: DiaryKind.Phase, Phase: DietPhase.Avoidance, Diet: EliminationDiet.LowFodmap })
            .MaxBy(e => e.At)?.At is { } at
            ? at.AddTicks(-(at.Ticks % TimeSpan.TicksPerMinute))
            : DateTimeOffset.MinValue;
    }

    /// <summary>
    /// Every group with its test meals since the latest low FODMAP avoidance start (all test
    /// meals when there is none) and whether the settings avoid it now, in <see cref="Groups"/> order.
    /// </summary>
    public static IReadOnlyList<FodmapGroupResult> Results(IEnumerable<DiaryEntry> entries, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(settings);
        var all = entries.ToList();
        var start = CycleStart(all);
        var followed = DiaryPatterns.ComplaintsAfter(all);
        var tests = all.Where(e => e is { Kind: DiaryKind.Meal, IsTest: true } && e.TestGroup != FodmapGroup.None && e.At >= start).ToList();
        return
        [
            .. Groups.Select(group =>
            {
                var meals = tests.Where(e => e.TestGroup == group).ToList();
                return new FodmapGroupResult(group, meals.Count, meals.Count(m => followed(m.At)), Avoids(settings, group));
            }),
        ];
    }
}
