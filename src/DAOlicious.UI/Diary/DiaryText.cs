using DAOlicious.Domain;
using DAOlicious.Web.Api;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Diary;

/// <summary>Names of complaint kinds and strengths in the reader's language (literal keys, so the locale tests see them).</summary>
public static class DiaryText
{
    /// <summary>Name of one complaint kind.</summary>
    public static string Complaint(Complaints kind, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return kind switch
        {
            Domain.Complaints.Headache => t["Diary.Complaint.Headache"],
            Complaints.Stomach => t["Diary.Complaint.Stomach"],
            Complaints.Bloating => t["Diary.Complaint.Bloating"],
            Complaints.Nausea => t["Diary.Complaint.Nausea"],
            Complaints.Skin => t["Diary.Complaint.Skin"],
            Complaints.Nose => t["Diary.Complaint.Nose"],
            Complaints.Heart => t["Diary.Complaint.Heart"],
            Complaints.Tired => t["Diary.Complaint.Tired"],
            Complaints.None or Complaints.Other or _ => t["Diary.Complaint.Other"],
        };
    }

    /// <summary>All kinds of an entry, comma separated, in display order.</summary>
    public static string ComplaintList(Complaints kinds, Texts t) =>
        string.Join(", ", DiaryEntry.ComplaintKinds.Where(k => kinds.HasFlag(k)).Select(k => Complaint(k, t)));

    /// <summary>Name of one day factor (docs/plans/diary-cofactors.md).</summary>
    public static string Factor(DayFactors factor, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return factor switch
        {
            DayFactors.Alcohol => t["Diary.Day.Alcohol"],
            DayFactors.Painkillers => t["Diary.Day.Painkillers"],
            DayFactors.Exercise => t["Diary.Day.Exercise"],
            DayFactors.Period => t["Diary.Day.Period"],
            DayFactors.Stress => t["Diary.Day.Stress"],
            DayFactors.Sick or DayFactors.None or _ => t["Diary.Day.Sick"],
        };
    }

    /// <summary>All factors of a day mark, joined with " · ", in display order.</summary>
    public static string FactorList(DayFactors factors, Texts t) =>
        string.Join(" · ", DiaryEntry.FactorKinds.Where(f => factors.HasFlag(f)).Select(f => Factor(f, t)));

    /// <summary>"Leicht", "Mittel", "Stark".</summary>
    public static string Strength(int strength, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return strength switch
        {
            1 => t["Diary.Strength.Mild"],
            3 => t["Diary.Strength.Strong"],
            _ => t["Diary.Strength.Medium"],
        };
    }

    /// <summary>Short label of an entry a device made, which the server may not have yet.</summary>
    /// <param name="add">The entry.</param>
    /// <param name="recipeTitle">Title of its recipe; null for a typed text or another kind.</param>
    /// <param name="t">The texts.</param>
    public static string Label(AppDiaryAdd add, string? recipeTitle, Texts t)
    {
        ArgumentNullException.ThrowIfNull(add);
        return Label(new DiaryEntry("", "", add.At, add.Kind, Title: recipeTitle ?? add.Text, Complaints: add.Complaints), t);
    }

    /// <summary>Short label of an entry (for the delete button).</summary>
    public static string Label(DiaryEntry entry, Texts t)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(t);
        return entry.Kind switch
        {
            DiaryKind.Complaint => ComplaintList(entry.Complaints, t),
            DiaryKind.Phase => entry.Phase == DietPhase.None ? t["Diary.Phase.Ended"] : Phase(entry.Phase, t, entry.Diet),
            DiaryKind.NoComplaints => t["Diary.NoComplaints.State"],
            DiaryKind.DayMark => FactorList(entry.Factors, t),
            DiaryKind.Meal or DiaryKind.ThresholdDismissed or DiaryKind.Test or _ => entry.Title ?? "",
        };
    }

    /// <summary>Name of an elimination diet phase (low FODMAP phases say so).</summary>
    public static string Phase(DietPhase phase, Texts t, EliminationDiet diet = EliminationDiet.Histamine)
    {
        ArgumentNullException.ThrowIfNull(t);
        var name = phase switch
        {
            DietPhase.Avoidance => t["Diary.Phase.Avoidance"],
            DietPhase.Testing => t["Diary.Phase.Testing"],
            DietPhase.LongTerm or DietPhase.None or _ => diet == EliminationDiet.LowFodmap ? t["Diary.Fodmap.LongTerm"] : t["Diary.Phase.LongTerm"],
        };
        return diet == EliminationDiet.LowFodmap ? t["Diary.Fodmap.Phase", name] : name;
    }

    /// <summary>What to do in a phase.</summary>
    public static string PhaseText(DietPhase phase, Texts t, EliminationDiet diet = EliminationDiet.Histamine)
    {
        ArgumentNullException.ThrowIfNull(t);
        return (diet, phase) switch
        {
            (EliminationDiet.LowFodmap, DietPhase.Avoidance) => t["Diary.Fodmap.Avoidance.Text"],
            (EliminationDiet.LowFodmap, DietPhase.Testing) => t["Diary.Fodmap.Testing.Text", FodmapPhases.DaysPerGroup],
            (EliminationDiet.LowFodmap, _) => t["Diary.Fodmap.LongTerm.Text"],
            (_, DietPhase.Avoidance) => t["Diary.Phase.Avoidance.Text"],
            (_, DietPhase.Testing) => t["Diary.Phase.Testing.Text"],
            _ => t["Diary.Phase.LongTerm.Text"],
        };
    }

    /// <summary>Name of a FODMAP group: the trait's name, lactose its own word.</summary>
    public static string Group(FodmapGroup group, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return group == FodmapGroup.Lactose ? t["Diary.Fodmap.Lactose"] : t.TraitName(FodmapPhases.Trait(group));
    }

    /// <summary>A test result as a choice label: "Vertragen", "Bis 250 g Milch", ...</summary>
    public static string Outcome(TestOutcome outcome, int? grams, string food, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return outcome switch
        {
            TestOutcome.Tolerated => t["Diary.Test.Outcome.Tolerated"],
            TestOutcome.UpTo => t["Diary.Test.Outcome.UpTo", grams ?? 0, food],
            TestOutcome.SmallAmounts => t["Diary.Test.Outcome.SmallAmounts"],
            TestOutcome.NotTolerated => t["Diary.Test.Outcome.NotTolerated"],
            TestOutcome.Retest => t["Diary.Test.Outcome.Retest"],
            TestOutcome.None => "",
            _ => "",
        };
    }

    /// <summary>A finished test's result for the list of finished tests: "bis 250 g", "Vertragen", ...</summary>
    public static string FinishedOutcome(FinishedTest test, Texts t)
    {
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(t);
        return test.Outcome == TestOutcome.UpTo ? t["Diary.Test.Finished.UpTo", test.Grams ?? 0] : Outcome(test.Outcome, test.Grams, test.Food, t);
    }

    /// <summary>A suggested test food (<see cref="Reintroduction.Foods"/>) in the UI language; typed foods capitalized.</summary>
    public static string TestFood(string name, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return name switch
        {
            "Mango" => t["Diary.Test.Food.Mango"],
            "Honig" => t["Diary.Test.Food.Honey"],
            "Milch" => t["Diary.Test.Food.Milk"],
            "Joghurt" => t["Diary.Test.Food.Yogurt"],
            "Avocado" => t["Diary.Test.Food.Avocado"],
            "S\u00fcsskartoffel" => t["Diary.Test.Food.SweetPotato"],
            "Blumenkohl" => t["Diary.Test.Food.Cauliflower"],
            "Kichererbsen" => t["Diary.Test.Food.Chickpeas"],
            "Brot" => t["Diary.Test.Food.Bread"],
            "Zwiebel" => t["Diary.Test.Food.Onion"],
            // A typed food of a histamine test: the canonical name, capitalized like a German noun.
            { Length: > 0 } => char.ToUpper(name[0], t.Language.Culture) + name[1..],
            _ => name,
        };
    }

    /// <summary>How many foods of a meal carry a histamine or lactose load.</summary>
    public static int LoadedCount(DiaryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Foods?.Count(f => f.Loads != FoodLoads.None) ?? 0;
    }

    /// <summary>Name of a load class in the hints.</summary>
    public static string Load(FoodLoads load, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return load switch
        {
            FoodLoads.Histamine => t["Diary.Load.Histamine"],
            FoodLoads.Amines => t["Diary.Load.Amines"],
            FoodLoads.Liberator => t["Diary.Load.Liberator"],
            FoodLoads.DaoBlocker => t["Diary.Load.DaoBlocker"],
            FoodLoads.Freshness => t["Diary.Load.Freshness"],
            FoodLoads.Lactose => t["Diary.Load.Lactose"],
            FoodLoads.None or _ => t["Diary.Load.Histamine"],
        };
    }

    /// <summary>A canonical food name as shown: first letter upper case (German nouns; older rows store lower case).</summary>
    public static string FoodName(string name) =>
        string.IsNullOrEmpty(name) ? "" : string.Concat(name[..1].ToUpper(System.Globalization.CultureInfo.GetCultureInfo("de-CH")), name.AsSpan(1));
}
