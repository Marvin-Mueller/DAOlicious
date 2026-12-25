using System.Globalization;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Diary;

/// <summary>
/// Stores what the person confirmed in the sheet of the one-sentence entry
/// (docs/features/diary-sentence.md): ordinary diary entries, the same as from the other sheets.
/// The sentence itself is read while the page is drawn and is only kept as the complaint's note.
/// </summary>
public static class DiarySentenceEndpoints
{
    /// <summary>The form post of the sheet.</summary>
    public const string Path = "/diary/sentence";

    /// <summary>The confirmation.</summary>
    internal const string Saved = "eintrag";

    /// <summary>The confirmation a page shows: none when the page only answers a sentence, it was shown before.</summary>
    internal static string? Shown(HttpContext? context, string? saved) =>
        context is { } c && HttpMethods.IsPost(c.Request.Method) ? null : saved;

    /// <summary>Maps the post.</summary>
    internal static void Map(IEndpointRouteBuilder app) =>
        DiaryEndpoints.MapPost(app, Path, (ctx, form, person, now) =>
        {
            var services = ctx.RequestServices;
            var audiences = services.GetRequiredService<AudienceResolver>();
            var diary = services.GetRequiredService<DiaryStore>();
            var at = DiaryEndpoints.ParseTime(form["at"].ToString(), audiences, now);
            var ateAt = DiaryEndpoints.ParseTime(form["mealAt"].ToString(), audiences, now);
            var saved = false;

            foreach (var (recipeId, what) in form["planned"].Select(id => (id, (string?)null)).Append((null, form["what"].ToString())))
            {
                saved |= DiaryEndpoints.LogMeal(services, person, recipeId, what, ateAt, now) != DiaryEndpoints.NothingSaved;
            }

            var complaint = DiaryEndpoints.ComplaintFrom(form, person.Id, at);
            saved |= diary.Add(complaint, now);

            if (form["good"] == "true" && complaint.Complaints == Complaints.None
                && !DiaryEndpoints.HasComplaints(diary, person.Id, audiences.LocalDate(at), audiences))
            {
                saved |= DiaryEndpoints.MarkNoComplaints(diary, person.Id, at, audiences, now);
            }

            // Only adds: the sheet shows what the sentence named, not the day's other marks.
            var day = audiences.LocalDate(at).ToString(DiaryEndpoints.DayFormat, CultureInfo.InvariantCulture);
            if (DiaryDayEndpoints.Factors(form) is not DayFactors.None and var factors && DiaryDayEndpoints.MarkAt(day, audiences, now) is { } noon)
            {
                diary.ChangeDayMark(person.Id, noon, marks => marks | factors, audiences.LocalDate, now);
                saved = true;
            }

            return saved ? Saved : DiaryEndpoints.NothingSaved;
        });
}
