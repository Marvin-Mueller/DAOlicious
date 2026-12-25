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
            var ate = false;

            foreach (var (recipeId, what) in form["planned"].Select(id => (id, (string?)null)).Append((null, form["what"].ToString())))
            {
                ate |= DiaryEndpoints.LogMeal(services, person, recipeId, what, ateAt, now) != DiaryEndpoints.NothingSaved;
            }

            var complaint = DiaryEndpoints.ComplaintFrom(form, person.Id, at);
            var saved = diary.Add(complaint, now) || ate;

            if (form["good"] == "true" && complaint.Complaints == Complaints.None
                && !DiaryEndpoints.HasComplaints(diary, person.Id, audiences.LocalDate(at), audiences))
            {
                saved |= DiaryEndpoints.MarkNoComplaints(diary, person.Id, at, audiences, now);
            }

            // Only adds: the sheet shows what the sentence named, not the day's other marks.
            var factors = DiaryDayEndpoints.Factors(form);
            // Wine with last night's dinner marks that day, not the morning of the headache.
            var withMeal = ate ? factors & DayFactors.Alcohol : DayFactors.None;
            saved |= Mark(withMeal, ateAt);
            saved |= Mark(factors & ~withMeal, at);

            bool Mark(DayFactors marked, DateTimeOffset when)
            {
                var day = audiences.LocalDate(when).ToString(DiaryEndpoints.DayFormat, CultureInfo.InvariantCulture);
                if (marked == DayFactors.None || DiaryDayEndpoints.MarkAt(day, audiences, now) is not { } noon)
                {
                    return false;
                }

                diary.ChangeDayMark(person.Id, noon, marks => marks | marked, audiences.LocalDate, now);
                return true;
            }

            return saved ? Saved : DiaryEndpoints.NothingSaved;
        });
}
