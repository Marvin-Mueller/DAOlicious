using DAOlicious.Domain;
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

    /// <summary>Short label of an entry (for the delete button).</summary>
    public static string Label(DiaryEntry entry, Texts t)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(t);
        return entry.Kind switch
        {
            DiaryKind.Complaint => ComplaintList(entry.Complaints, t),
            DiaryKind.Phase => entry.Phase == DietPhase.None ? t["Diary.Phase.Ended"] : Phase(entry.Phase, t),
            DiaryKind.Meal or DiaryKind.ThresholdDismissed or _ => entry.Title ?? "",
        };
    }

    /// <summary>Name of an elimination diet phase.</summary>
    public static string Phase(DietPhase phase, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return phase switch
        {
            DietPhase.Avoidance => t["Diary.Phase.Avoidance"],
            DietPhase.Testing => t["Diary.Phase.Testing"],
            DietPhase.LongTerm or DietPhase.None or _ => t["Diary.Phase.LongTerm"],
        };
    }

    /// <summary>What to do in a phase.</summary>
    public static string PhaseText(DietPhase phase, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return phase switch
        {
            DietPhase.Avoidance => t["Diary.Phase.Avoidance.Text"],
            DietPhase.Testing => t["Diary.Phase.Testing.Text"],
            DietPhase.LongTerm or DietPhase.None or _ => t["Diary.Phase.LongTerm.Text"],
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
