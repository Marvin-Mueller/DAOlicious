using System.Text;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Diary;

/// <summary>
/// Nutrition CSV export from the doctor report (wish 12g): the diary's stored values per meal
/// or per day for the report's person and period, for spreadsheets and other tracking apps.
/// A plain GET behind the site password and sign-in like every page; only a diary visible to
/// the request (<see cref="DiaryAccess"/>), and never cached.
/// </summary>
public static class DiaryExportEndpoints
{
    /// <summary>Path of the download.</summary>
    public const string Path = "/tagebuch/naehrwerte.csv";

    /// <summary>Query value of <c>je</c> for one row per day; anything else gives one row per meal.</summary>
    public const string PerDay = "tag";

    /// <summary>Link to the download for a person, period and kind of row.</summary>
    public static string Href(string personId, int weeks, bool perDay) =>
        $"{Path}?person={Uri.EscapeDataString(personId)}&wochen={weeks}" + (perDay ? $"&je={PerDay}" : "");

    /// <summary>Maps <see cref="Path"/>.</summary>
    public static IEndpointRouteBuilder MapDiaryExportEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet(Path, (HttpContext ctx, AudienceResolver audiences, DiaryStore diary, Texts t,
            string? person, string? wochen, string? je) =>
        {
            if (DiaryAccess.Find(ctx, audiences.People, person) is not { } who)
            {
                return Results.NotFound();
            }

            var today = audiences.Today();
            var from = DiaryPeriod.From(today, DiaryPeriod.Weeks(wochen));
            var entries = diary.For(who.Id).Where(e => audiences.LocalDate(e.At) >= from).ToList();
            var perDay = je == PerDay;
            var csv = perDay
                ? DiaryNutritionExport.DaysCsv(DiaryNutritionExport.Days(entries, audiences.LocalDate), DayHeader(t))
                : DiaryNutritionExport.MealsCsv(DiaryNutritionExport.Meals(entries, audiences.ToLocal), MealHeader(t));
            ctx.Response.Headers.CacheControl = "no-store";
            // With a byte order mark, so spreadsheet apps read umlauts in titles correctly.
            byte[] bytes = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv)];
            var name = $"{(perDay ? t["Diary.Export.File.Days"] : t["Diary.Export.File.Meals"])}-{from:yyyy-MM-dd}-{today:yyyy-MM-dd}.csv";
            return Results.File(bytes, "text/csv; charset=utf-8", name);
        });

        return app;
    }

    /// <summary>The eight value columns with their units, in contract order.</summary>
    private static IEnumerable<string> ValueColumns(Texts t) =>
    [
        $"{t["Nutrition.Energy"]} (kcal)",
        $"{t["Nutrition.Fat"]} (g)",
        $"{t["Diary.Export.Saturates"]} (g)",
        $"{t["Nutrition.Carbohydrate"]} (g)",
        $"{t["Diary.Export.Sugars"]} (g)",
        $"{t["Nutrition.Fibre"]} (g)",
        $"{t["Nutrition.Protein"]} (g)",
        $"{t["Nutrition.Salt"]} (g)",
    ];

    private static IReadOnlyList<string> MealHeader(Texts t) =>
        [t["Diary.Report.Day"], t["Diary.Export.Time"], t["Diary.Export.Meal"], .. ValueColumns(t), t["Diary.Export.Rough"]];

    private static IReadOnlyList<string> DayHeader(Texts t) =>
        [t["Diary.Report.Day"], t["Diary.Export.Meals"], t["Diary.Export.Counted"], .. ValueColumns(t)];
}
