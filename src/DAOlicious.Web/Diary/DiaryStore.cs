using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Diary;

/// <summary>
/// Every person's food and symptom diary in <c>food-diary.json</c> next to the profiles
/// (ADR 0025). Health data: read through <see cref="DiaryAccess"/> only. All changes are
/// serialised (under the household's gate when one is given, ADR 0027); entries older than
/// <see cref="DiaryEntry.KeepDays"/> are dropped on the next change.
/// </summary>
public sealed class DiaryStore(string filePath, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>File name next to the profiles.</summary>
    public const string FileName = "food-diary.json";

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<DiaryEntry> _file = new(filePath, stamp);
    private readonly UndoBin<DiaryEntry> _removed = new(e => e.Id);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>One person's entries, newest first (meals, complaints, phases; no "Not now" answers).</summary>
    public IReadOnlyList<DiaryEntry> For(string? personId) =>
        [.. Of(personId).Where(e => e.Kind is not (DiaryKind.ThresholdDismissed or DiaryKind.Test))];

    /// <summary>
    /// The person's guided tests (docs/features/reintroduction.md), newest first. Kept out of
    /// <see cref="For"/> so the timeline, report and exports show only meals and complaints.
    /// </summary>
    public IReadOnlyList<DiaryEntry> Tests(string? personId) =>
        [.. Of(personId).Where(e => e.Kind == DiaryKind.Test)];

    /// <summary>Ends the person's test early ("Test beenden"); false when there is no such running test.</summary>
    public bool EndTest(string? id, string? personId, DateTimeOffset now)
    {
        var ended = false;
        Change(now, all =>
        {
            var index = all.FindIndex(e => e is { Kind: DiaryKind.Test, EndedAt: null } && e.Id == id && string.Equals(e.PersonId, personId, StringComparison.Ordinal));
            if (index >= 0)
            {
                all[index] = all[index] with { EndedAt = now };
                ended = true;
            }
        });
        return ended;
    }

    /// <summary>
    /// Stores the result the person chose for a test, with what it replaces in the settings;
    /// only when the test has no result yet (checked under the store's lock, so a double tap or
    /// a second device cannot store two). Returns the test as it was before, null otherwise.
    /// </summary>
    public DiaryEntry? SetTestResult(string? id, string? personId, TestChoice choice, TestPrior prior, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(prior);
        return choice.Outcome == TestOutcome.None
            ? null
            : ChangeTest(id, personId, now, e => e.Outcome == TestOutcome.None, e => e with
            {
                Outcome = choice.Outcome,
                ResultGrams = choice.Outcome == TestOutcome.UpTo ? choice.Grams : null,
                ResultAt = now,
                Prior = prior,
            });
    }

    /// <summary>
    /// Takes a test's result back ("Rückgängig", or a failed settings save), only when it still is
    /// <paramref name="outcome"/> (any result when null); returns the test as it was before, null otherwise.
    /// </summary>
    public DiaryEntry? ClearTestResult(string? id, string? personId, DateTimeOffset now, TestOutcome? outcome = null) =>
        ChangeTest(id, personId, now, e => e.Outcome != TestOutcome.None && (outcome is null || e.Outcome == outcome), e => e with
        {
            Outcome = TestOutcome.None,
            ResultGrams = null,
            ResultAt = null,
            Prior = null,
        });

    /// <summary>Puts a taken-back result back (a failed settings save after "Rückgängig"), only while the test has none.</summary>
    public bool PutBackTestResult(DiaryEntry before, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(before);
        return ChangeTest(before.Id, before.PersonId, now, e => e.Outcome == TestOutcome.None, _ => before) is not null;
    }

    private DiaryEntry? ChangeTest(string? id, string? personId, DateTimeOffset now, Func<DiaryEntry, bool> when, Func<DiaryEntry, DiaryEntry> change)
    {
        DiaryEntry? before = null;
        Change(now, all =>
        {
            var index = all.FindIndex(e => e is { Kind: DiaryKind.Test } && e.Id == id && string.Equals(e.PersonId, personId, StringComparison.Ordinal));
            if (index >= 0 && when(all[index]))
            {
                before = all[index];
                all[index] = change(before);
            }
        });
        return before;
    }

    /// <summary>One person's "Not now" answers on threshold offers (docs/features/personal-thresholds.md).</summary>
    public IReadOnlyList<ThresholdDismissal> Dismissals(string? personId) =>
        ThresholdSuggestions.Dismissals(Of(personId));

    private List<DiaryEntry> Of(string? personId)
    {
        lock (_gate)
        {
            return [.. Load().Where(e => string.Equals(e.PersonId, personId, StringComparison.Ordinal)).OrderByDescending(e => e.At)];
        }
    }

    /// <summary>Adds an entry (cleaned); returns false when it is incomplete.</summary>
    public bool Add(DiaryEntry entry, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var clean = Cleaned(entry);
        if (!clean.IsValid)
        {
            return false;
        }

        Change(now, all => all.Add(clean));
        return true;
    }

    /// <summary>
    /// Sets what else played a part on one local day (docs/features/day-marks.md): at most one
    /// mark per person and day, so it replaces an earlier mark of that day; no factors remove it.
    /// </summary>
    /// <param name="at">The moment the mark is stored at (noon of the day).</param>
    /// <param name="factors">The marked factors; <see cref="DayFactors.None"/> removes the mark.</param>
    /// <param name="localDate">Day of a moment in the household's zone.</param>
    /// <param name="now">Now, for the retention.</param>
    public void SetDayMark(string personId, DateTimeOffset at, DayFactors factors, Func<DateTimeOffset, DateOnly> localDate, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(localDate);
        var day = localDate(at);
        var mark = Cleaned(new DiaryEntry("", personId, at, DiaryKind.DayMark, Factors: factors));
        Change(now, all =>
        {
            _ = all.RemoveAll(e => e.Kind == DiaryKind.DayMark && string.Equals(e.PersonId, personId, StringComparison.Ordinal) && localDate(e.At) == day);
            if (mark.IsValid)
            {
                all.Add(mark);
            }
        });
    }

    /// <summary>
    /// Sets or clears single chips of one day's mark and keeps the others. The day's current mark
    /// is read inside the same change, so two posts at once (two devices, a queued tap) both count.
    /// </summary>
    /// <param name="at">The moment the mark is stored at (noon of the day).</param>
    /// <param name="change">The day's marks before, to the marks after.</param>
    /// <param name="localDate">Day of a moment in the household's zone.</param>
    /// <param name="now">Now, for the retention.</param>
    public void ChangeDayMark(string personId, DateTimeOffset at, Func<DayFactors, DayFactors> change, Func<DateTimeOffset, DateOnly> localDate, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(localDate);
        var day = localDate(at);
        Change(now, all =>
        {
            bool OfDay(DiaryEntry e)
            {
                return e.Kind == DiaryKind.DayMark && string.Equals(e.PersonId, personId, StringComparison.Ordinal) && localDate(e.At) == day;
            }

            var current = DiaryDays.Marked(all.Where(OfDay), localDate).GetValueOrDefault(day);
            var mark = Cleaned(new DiaryEntry("", personId, at, DiaryKind.DayMark, Factors: change(current)));
            _ = all.RemoveAll(OfDay);
            if (mark.IsValid)
            {
                all.Add(mark);
            }
        });
    }

    /// <summary>
    /// Adds the entries of a restored ZIP: only those of <paramref name="people"/> (whose diary
    /// the restoring account may see, <see cref="DiaryAccess"/>), cleaned like new entries, and
    /// only ones not already there (same id), so a restore never removes or doubles an entry.
    /// Entries older than <see cref="DiaryEntry.KeepDays"/> are not taken. Returns how many were added.
    /// </summary>
    public int Restore(IEnumerable<DiaryEntry> entries, IReadOnlySet<string> people, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(people);
        var candidates = entries
            .Where(e => !string.IsNullOrWhiteSpace(e.Id) && people.Contains(e.PersonId) && e.At >= now.AddDays(-DiaryEntry.KeepDays))
            .Select(Cleaned)
            .Where(e => e.IsValid)
            .ToList();
        if (candidates.Count == 0)
        {
            return 0;
        }

        var added = 0;
        Change(now, all =>
        {
            var known = all.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var entry in candidates.Where(e => known.Add(e.Id)))
            {
                all.Add(entry);
                added++;
            }
        });
        return added;
    }

    private static DiaryEntry Cleaned(DiaryEntry entry) => entry with
    {
        Id = string.IsNullOrWhiteSpace(entry.Id) ? StoreText.NewId() : entry.Id,
        Title = DiaryEntry.Clean(entry.Title),
        Note = DiaryEntry.Clean(entry.Note),
        Foods = entry.Kind == DiaryKind.Meal && entry.Foods is { Count: > 0 } foods ? foods : null,
        IsTest = entry.Kind == DiaryKind.Meal && entry.IsTest,
        Diet = entry.Kind == DiaryKind.Phase && Enum.IsDefined(entry.Diet) ? entry.Diet : EliminationDiet.Histamine,
        TestGroup = (entry.Kind == DiaryKind.Test || (entry.Kind == DiaryKind.Meal && entry.IsTest)) && FodmapPhases.Groups.Contains(entry.TestGroup) ? entry.TestGroup : FodmapGroup.None,
        DayGrams = entry.Kind == DiaryKind.Test ? entry.DayGrams : null,
        TestId = entry.Kind == DiaryKind.Meal && entry.IsTest ? DiaryEntry.Clean(entry.TestId) : null,
        EndedAt = entry.Kind == DiaryKind.Test ? entry.EndedAt : null,
        Nutrition = entry.Kind == DiaryKind.Meal ? entry.Nutrition : null,
        Factors = entry.Kind == DiaryKind.DayMark ? entry.Factors & DiaryEntry.AllFactors : DayFactors.None,
    };

    /// <summary>Removes one of the person's entries.</summary>
    public void Remove(string? id, string? personId, DateTimeOffset now) =>
        Change(now, all => _removed.Remove(all, id ?? "", e => e.Id == id && string.Equals(e.PersonId, personId, StringComparison.Ordinal)));

    /// <summary>Takes a <see cref="Remove"/> of this person back. True when the entry is in the diary afterwards.</summary>
    public bool Restore(string? id, string? personId, DateTimeOffset now)
    {
        var there = false;
        Change(now, all => there = _removed.Restore(all, id ?? "", e => string.Equals(e.PersonId, personId, StringComparison.Ordinal))
            || all.Exists(e => e.Id == id && string.Equals(e.PersonId, personId, StringComparison.Ordinal)));
        return there;
    }

    /// <summary>Whether <see cref="Restore(string?, string?, DateTimeOffset)"/> can still bring a removed entry back.</summary>
    public bool CanRestore(string? id, string? personId)
    {
        lock (_gate)
        {
            return _removed.Holds(id ?? "", e => string.Equals(e.PersonId, personId, StringComparison.Ordinal));
        }
    }

    /// <summary>Removes the whole diary of a person (the person was deleted).</summary>
    public void RemovePerson(string? personId, DateTimeOffset now) =>
        Change(now, all =>
        {
            _ = all.RemoveAll(e => string.Equals(e.PersonId, personId, StringComparison.Ordinal));
            _removed.Forget(e => string.Equals(e.PersonId, personId, StringComparison.Ordinal));
        });

    private void Change(DateTimeOffset now, Action<List<DiaryEntry>> change)
    {
        lock (_gate)
        {
            var all = Load().ToList();
            change(all);
            _ = all.RemoveAll(e => e.At < now.AddDays(-DiaryEntry.KeepDays));
            _file.Save(all);
        }
    }

    private List<DiaryEntry> Load() => _file.Load(e => e.IsValid) ?? [];
}
