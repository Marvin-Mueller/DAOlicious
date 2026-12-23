namespace DAOlicious.Domain;

/// <summary>
/// What made a food worth noting in the diary, read from the stored flags when the meal is
/// logged (ADR 0025). A food without any of these still counts as eaten (own thresholds:
/// the list may call it fine).
/// </summary>
[Flags]
public enum FoodLoads
{
    /// <summary>Nothing the list knows of.</summary>
    None = 0,

    /// <summary>Rich in histamine (or to avoid on the list for another histamine reason).</summary>
    Histamine = 1 << 0,

    /// <summary>Other biogenic amines.</summary>
    Amines = 1 << 1,

    /// <summary>Histamine liberator.</summary>
    Liberator = 1 << 2,

    /// <summary>Blocks the enzyme DAO.</summary>
    DaoBlocker = 1 << 3,

    /// <summary>Only fine when very fresh (fish, minced meat).</summary>
    Freshness = 1 << 4,

    /// <summary>Contains lactose (more than residual amounts).</summary>
    Lactose = 1 << 5,
}

/// <summary>Kinds of complaints a person can note (several at once).</summary>
[Flags]
public enum Complaints
{
    /// <summary>None (a meal entry).</summary>
    None = 0,

    /// <summary>Headache or migraine.</summary>
    Headache = 1 << 0,

    /// <summary>Stomach ache, cramps, diarrhoea.</summary>
    Stomach = 1 << 1,

    /// <summary>Bloating, wind.</summary>
    Bloating = 1 << 2,

    /// <summary>Nausea.</summary>
    Nausea = 1 << 3,

    /// <summary>Skin: flush, itching, hives.</summary>
    Skin = 1 << 4,

    /// <summary>Runny or blocked nose, sneezing.</summary>
    Nose = 1 << 5,

    /// <summary>Racing heart, dizziness, low blood pressure.</summary>
    Heart = 1 << 6,

    /// <summary>Tiredness.</summary>
    Tired = 1 << 7,

    /// <summary>Anything else (described in the note).</summary>
    Other = 1 << 8,
}

/// <summary>Kind of a diary entry.</summary>
public enum DiaryKind
{
    /// <summary>Something eaten.</summary>
    Meal = 0,

    /// <summary>Complaints felt.</summary>
    Complaint = 1,

    /// <summary>A phase of the elimination diet starts (or the diet ends).</summary>
    Phase = 2,

    /// <summary>
    /// "Not now" on a threshold offer (docs/features/personal-thresholds.md): <see cref="DiaryEntry.Title"/> names the
    /// offer, <see cref="DiaryEntry.Count"/> the tolerated meals at that time. Not shown in the
    /// timeline; only <see cref="ThresholdSuggestions"/> reads it.
    /// </summary>
    ThresholdDismissed = 3,

    /// <summary>
    /// "Without complaints": the person confirms that a day went without complaints. Only on such
    /// a day, or a day with a complaint entry, does a meal without complaints afterwards count as
    /// tolerated (<see cref="DiaryPatterns.Known"/>); a day without either stays unknown.
    /// </summary>
    NoComplaints = 4,

    /// <summary>
    /// "Spielte noch etwas mit?": what else played a part on a day (<see cref="DiaryEntry.Factors"/>,
    /// docs/plans/diary-cofactors.md). At most one per person and day, stored at noon; meals of a
    /// marked day are left out of the hints and threshold offers (<see cref="DiaryDays"/>).
    /// </summary>
    DayMark = 5,

    /// <summary>
    /// A guided test of one food over three days in rising amounts (docs/features/reintroduction.md):
    /// <see cref="DiaryEntry.Title"/> is the food, <see cref="DiaryEntry.TestGroup"/> the FODMAP
    /// group, <see cref="DiaryEntry.DayGrams"/> the three amounts and <see cref="DiaryEntry.At"/>
    /// the first test day. Not shown in the timeline; only <see cref="Reintroduction"/> reads it.
    /// </summary>
    Test = 6,
}

/// <summary>
/// What else played a part on a day (docs/plans/diary-cofactors.md): the factors the histamine
/// guideline and the FODMAP and alpha-gal sources name. Several at once.
/// </summary>
[Flags]
public enum DayFactors
{
    /// <summary>Nothing marked.</summary>
    None = 0,

    /// <summary>Alcohol.</summary>
    Alcohol = 1 << 0,

    /// <summary>Painkillers (ASA, other NSAIDs) or other medication.</summary>
    Painkillers = 1 << 1,

    /// <summary>Exercise.</summary>
    Exercise = 1 << 2,

    /// <summary>Period, including the days before it.</summary>
    Period = 1 << 3,

    /// <summary>Stress.</summary>
    Stress = 1 << 4,

    /// <summary>A cold or a stomach bug.</summary>
    Sick = 1 << 5,
}

/// <summary>
/// Phases of a guided elimination diet, after the published three-step approach for
/// histamine intolerance (avoid, test, long-term diet). Guidance only: the traffic light
/// stays what the list and the profile say.
/// </summary>
public enum DietPhase
{
    /// <summary>No phase (the diet was ended).</summary>
    None = 0,

    /// <summary>Strict avoidance, about 10 to 14 days.</summary>
    Avoidance = 1,

    /// <summary>Re-introduce one food at a time, up to about six weeks.</summary>
    Testing = 2,

    /// <summary>Long-term diet after the tests.</summary>
    LongTerm = 3,
}

/// <summary>
/// Which elimination diet the phases guide: the histamine one (avoid, test, long-term) or low
/// FODMAP (avoid all six groups, reintroduce one group at a time, personalise).
/// </summary>
public enum EliminationDiet
{
    /// <summary>Histamine intolerance (the default, older entries).</summary>
    Histamine = 0,

    /// <summary>Low FODMAP for irritable bowel.</summary>
    LowFodmap = 1,
}

/// <summary>One food of a logged meal: canonical name as stored by the ingest and its loads.</summary>
/// <param name="Name">Canonical name (German, as in the recipe lines and the profile lists).</param>
/// <param name="Loads">What the list says about it.</param>
/// <param name="Doses">
/// Amount class per serving of each dose-sensitive trait the food has (ADR 0028), as stored
/// when the meal was logged; a trait the food has without a decided class is
/// <see cref="DoseClass.Unknown"/>. Null for older entries and foods without such a trait.
/// </param>
/// <param name="Grams">
/// Grams of the food per serving as stored when the meal was logged (docs/features/personal-thresholds.md rule 7; the
/// flagged lines of that name added up). Null when unknown, for unflagged foods and older entries.
/// </param>
public sealed record DiaryFood(
    string Name, FoodLoads Loads = FoodLoads.None, IReadOnlyDictionary<FoodTraits, DoseClass>? Doses = null, decimal? Grams = null);

/// <summary>
/// One entry of a person's food and symptom diary (ADR 0025). A meal names a recipe (with a
/// snapshot of its foods) or free text; complaints carry their kinds and a strength.
/// </summary>
/// <param name="Id">Short id.</param>
/// <param name="PersonId">Person in <c>profiles.json</c>.</param>
/// <param name="At">When it was eaten or felt (local time with offset).</param>
/// <param name="Kind">Meal or complaint.</param>
/// <param name="RecipeId">Recipe of the collection that was eaten; null for free text and complaints.</param>
/// <param name="Title">What was eaten: the recipe title at logging time or the free text.</param>
/// <param name="Foods">Foods of the recipe at logging time; null for free text and complaints.</param>
/// <param name="Complaints">Kinds of complaints (complaint entries only).</param>
/// <param name="Strength">1 mild, 2 medium, 3 strong (complaint entries only).</param>
/// <param name="Note">Short note.</param>
/// <param name="Phase">The phase that starts (phase entries only; <see cref="DietPhase.None"/> ends the diet).</param>
/// <param name="IsTest">The meal tests one food in the test phase (meal entries only).</param>
/// <param name="Nutrition">Values of the eaten serving at logging time (meals from the collection only, ADR 0031).</param>
/// <param name="Count">Tolerated meals when a threshold offer was dismissed (dismissals only).</param>
/// <param name="Diet">Which elimination diet a phase entry belongs to (phase entries only).</param>
/// <param name="TestGroup">The FODMAP group a test meal or a test tests (low FODMAP test phase only).</param>
/// <param name="DayGrams">The amount of each test day in grams (test entries only).</param>
/// <param name="TestId">The test a test meal belongs to (meal entries of a guided test only).</param>
/// <param name="EndedAt">When the person ended a test early (test entries only).</param>
/// <param name="Factors">What else played a part that day (day marks only).</param>
/// <param name="Outcome">The result the person chose at the end of a test (test entries only).</param>
/// <param name="ResultGrams">The amount of an "up to" result (test entries only).</param>
/// <param name="ResultAt">When the person chose the result (test entries only).</param>
/// <param name="Prior">What the result replaced in the settings, for "Rückgängig" (test entries only).</param>
public sealed record DiaryEntry(
    string Id,
    string PersonId,
    DateTimeOffset At,
    DiaryKind Kind,
    string? RecipeId = null,
    string? Title = null,
    IReadOnlyList<DiaryFood>? Foods = null,
    Complaints Complaints = Complaints.None,
    int Strength = 0,
    string? Note = null,
    DietPhase Phase = DietPhase.None,
    bool IsTest = false,
    MealNutrition? Nutrition = null,
    int Count = 0,
    EliminationDiet Diet = EliminationDiet.Histamine,
    FodmapGroup TestGroup = FodmapGroup.None,
    IReadOnlyList<int>? DayGrams = null,
    string? TestId = null,
    DateTimeOffset? EndedAt = null,
    DayFactors Factors = DayFactors.None,
    TestOutcome Outcome = TestOutcome.None,
    int? ResultGrams = null,
    DateTimeOffset? ResultAt = null,
    TestPrior? Prior = null)
{
    /// <summary>Longest note and meal text that is kept.</summary>
    public const int MaxTextLength = 300;

    /// <summary>
    /// How many days entries are kept (two years: enough for the doctor, not forever). After that
    /// they leave the diary on their own, which is no deletion by the person.
    /// </summary>
    public const int KeepDays = 730;

    /// <summary>Strength values: mild, medium, strong.</summary>
    public static readonly IReadOnlyList<int> Strengths = [1, 2, 3];

    /// <summary>Every single complaint kind, in display order.</summary>
    public static readonly IReadOnlyList<Complaints> ComplaintKinds =
    [
        Complaints.Headache, Complaints.Stomach, Complaints.Bloating, Complaints.Nausea, Complaints.Skin,
        Complaints.Nose, Complaints.Heart, Complaints.Tired, Complaints.Other,
    ];

    /// <summary>Every single day factor, in display order.</summary>
    public static readonly IReadOnlyList<DayFactors> FactorKinds =
        [DayFactors.Alcohol, DayFactors.Painkillers, DayFactors.Exercise, DayFactors.Period, DayFactors.Stress, DayFactors.Sick];

    /// <summary>All day factors together.</summary>
    public static readonly DayFactors AllFactors = FactorKinds.Aggregate(DayFactors.None, (all, f) => all | f);

    /// <summary>Whether the entry is complete enough to keep.</summary>
    public bool IsValid =>
        !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(PersonId)
        && Kind switch
        {
            DiaryKind.Meal => !string.IsNullOrWhiteSpace(Title),
            DiaryKind.Complaint => Complaints != Complaints.None && Strengths.Contains(Strength),
            DiaryKind.Phase => Enum.IsDefined(Phase) && Enum.IsDefined(Diet),
            DiaryKind.ThresholdDismissed => !string.IsNullOrWhiteSpace(Title) && Count >= 0,
            DiaryKind.NoComplaints => true,
            DiaryKind.Test => !string.IsNullOrWhiteSpace(Title) && (TestGroup == FodmapGroup.None || FodmapPhases.Groups.Contains(TestGroup)) && Reintroduction.ValidAmounts(DayGrams),
            DiaryKind.DayMark => Factors != DayFactors.None && (Factors & ~AllFactors) == DayFactors.None,
            _ => false,
        };

    /// <summary>Trims text, folds line breaks into spaces and cuts it to <see cref="MaxTextLength"/>; empty is null.</summary>
    public static string? Clean(string? text)
    {
        var value = string.Join(' ', (text ?? "").Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Trim();
        if (value.Length > MaxTextLength)
        {
            value = value[..MaxTextLength].TrimEnd();
        }

        return value.Length == 0 ? null : value;
    }
}

/// <summary>Turns a recipe's stored lines and flags into the foods of a meal (pure, no knowledge base).</summary>
public static class DiaryFoods
{
    /// <summary>
    /// One food per canonical name, in recipe order: every line, with the loads of the flags
    /// on that name; flags whose name is on no line (older rows) are added at the end.
    /// </summary>
    /// <param name="lineNames">Canonical names of the recipe lines.</param>
    /// <param name="flags">Stored flags of the recipe (all of them, not evaluated for anyone).</param>
    public static IReadOnlyList<DiaryFood> Snapshot(IEnumerable<string?> lineNames, IEnumerable<FlaggedIngredient> flags)
    {
        ArgumentNullException.ThrowIfNull(lineNames);
        ArgumentNullException.ThrowIfNull(flags);
        var loads = new Dictionary<string, FoodLoads>(StringComparer.OrdinalIgnoreCase);
        var doses = new Dictionary<string, Dictionary<FoodTraits, DoseClass>>(StringComparer.OrdinalIgnoreCase);
        var grams = new Dictionary<string, decimal?>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        foreach (var name in lineNames)
        {
            _ = Add(name, FoodLoads.None);
        }

        foreach (var flag in flags)
        {
            if (Add(flag.CanonicalName, LoadsOf(flag)) is { } key)
            {
                AddDoses(doses, key, DosesOf(flag));
                // Two lines of one food add up; one unknown line makes the sum unknown.
                grams[key] = grams.TryGetValue(key, out var sum) ? sum + flag.Grams : flag.Grams;
            }
        }

        return [.. order.Select(n => new DiaryFood(n, loads[n], doses.GetValueOrDefault(n), grams.GetValueOrDefault(n)))];

        string? Add(string? name, FoodLoads load)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            var key = name.Trim();
            if (loads.TryGetValue(key, out var known))
            {
                loads[key] = known | load;
                return order.First(n => string.Equals(n, key, StringComparison.OrdinalIgnoreCase));
            }

            loads[key] = load;
            order.Add(key);
            return key;
        }
    }

    /// <summary>
    /// The amount class per dose-sensitive trait of one flag: the stored classes, and
    /// <see cref="DoseClass.Unknown"/> for a dose-sensitive trait the flag has (or may have)
    /// without a class. Null when it has none.
    /// </summary>
    public static IReadOnlyDictionary<FoodTraits, DoseClass>? DosesOf(FlaggedIngredient flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        var doses = new Dictionary<FoodTraits, DoseClass>(flag.Doses ?? new Dictionary<FoodTraits, DoseClass>());
        foreach (var trait in Enum.GetValues<FoodTraits>().Where(t => t != FoodTraits.None && (t & TraitDoseRule.Dosable) == t))
        {
            if (((flag.Contains | flag.MayContain) & trait) == trait)
            {
                _ = doses.TryAdd(trait, DoseClass.Unknown);
            }
        }

        return doses.Count == 0 ? null : doses;
    }

    /// <summary>Large wins, then unknown; small only when both say small.</summary>
    private static DoseClass Worse(DoseClass a, DoseClass b) => (a, b) switch
    {
        (DoseClass.Large, _) or (_, DoseClass.Large) => DoseClass.Large,
        _ when a == b => a,
        _ => DoseClass.Unknown,
    };

    /// <summary>Two flags on one name: a trait stays small only when both say small.</summary>
    private static void AddDoses(Dictionary<string, Dictionary<FoodTraits, DoseClass>> all, string name, IReadOnlyDictionary<FoodTraits, DoseClass>? doses)
    {
        if (doses is null)
        {
            return;
        }

        var known = all.TryGetValue(name, out var existing) ? existing : all[name] = [];
        foreach (var (trait, dose) in doses)
        {
            known[trait] = known.TryGetValue(trait, out var before) ? Worse(before, dose) : dose;
        }
    }

    /// <summary>The loads of one flag; histamine counts when its class says to avoid it without a named mechanism.</summary>
    public static FoodLoads LoadsOf(FlaggedIngredient flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        var loads = FoodLoads.None;
        var m = flag.Mechanisms;
        if (m.HasFlag(HistamineMechanisms.HighHistamineContent)
            || (flag.HistamineClass == ToleranceClass.Avoid && (m & ~HistamineMechanisms.GutPermeability) == HistamineMechanisms.None && !flag.FreshnessDependent))
        {
            loads |= FoodLoads.Histamine;
        }

        if (m.HasFlag(HistamineMechanisms.OtherBiogenicAmines))
        {
            loads |= FoodLoads.Amines;
        }

        if (m.HasFlag(HistamineMechanisms.HistamineLiberator))
        {
            loads |= FoodLoads.Liberator;
        }

        if (m.HasFlag(HistamineMechanisms.DaoInhibitor))
        {
            loads |= FoodLoads.DaoBlocker;
        }

        if (flag.FreshnessDependent)
        {
            loads |= FoodLoads.Freshness;
        }

        if (flag.Lactose == LactoseLoad.High)
        {
            loads |= FoodLoads.Lactose;
        }

        return loads;
    }
}
