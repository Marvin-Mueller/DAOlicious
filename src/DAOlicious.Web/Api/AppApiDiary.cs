using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Api;

/// <summary>
/// The food diary of the app API: only the diaries the account may see
/// (ADR 0025, <see cref="DiaryAccess"/>), meals and complaints logged on the device through
/// the outbox, and days confirmed as without complaints. Phases, tests and threshold answers stay on the web page for now.
/// </summary>
internal static class AppApiDiary
{
    /// <summary>Most diary changes one sync may carry.</summary>
    public const int MaxChanges = 200;

    /// <summary>Maps <c>/diary</c> and <c>/diary/sync</c>.</summary>
    public static RouteGroupBuilder MapAppDiary(this RouteGroupBuilder signedIn)
    {
        _ = signedIn.MapGet("/diary", (HttpContext ctx) => Results.Ok(State(ctx)));

        _ = signedIn.MapPost("/diary/sync", (HttpContext ctx, AppDiarySyncRequest? request) =>
        {
            IReadOnlyList<AppDiaryAdd> add = request?.Add ?? [];
            IReadOnlyList<string> remove = request?.Remove ?? [];
            if (request is null || add.Count + remove.Count > MaxChanges)
            {
                return AppApi.BadRequest();
            }

            var services = ctx.RequestServices;
            var diary = services.GetRequiredService<DiaryStore>();
            var visible = Visible(ctx);
            var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
            var entries = add
                .Select(a => Entry(a, visible, now, services))
                .OfType<DiaryEntry>()
                .ToList();
            var known = entries.Select(e => e.PersonId).Distinct().SelectMany(diary.For).Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
            // Restore adds each id once and only for the visible people: a replay changes nothing.
            _ = diary.Restore(entries, visible.Select(p => p.Id).ToHashSet(StringComparer.Ordinal), now);

            var wanted = remove.ToHashSet(StringComparer.Ordinal);
            foreach (var person in visible)
            {
                foreach (var entry in diary.For(person.Id).Where(e => wanted.Contains(e.Id)))
                {
                    diary.Remove(entry.Id, person.Id, now);
                }
            }

            // Only complaints that are new and still there: a replay, or one taken back in the same sync, doubts nothing.
            foreach (var complaints in entries.Where(e => e.Kind == DiaryKind.Complaint && !known.Contains(e.Id)
                && diary.For(e.PersonId).Any(stored => stored.Id == e.Id)))
            {
                services.GetRequiredService<RecipeExtrasStore>().WithdrawEarly(complaints.PersonId, complaints.At);
            }

            return Results.Ok(State(ctx));
        });

        return signedIn;
    }

    /// <summary>
    /// The stored form of an entry from the device, or null when it is incomplete or not
    /// allowed: a meal takes the recipe's foods and the person's nutrition like the web diary,
    /// a time in the future counts as now.
    /// </summary>
    private static DiaryEntry? Entry(AppDiaryAdd? add, IReadOnlyList<PersonProfile> visible, DateTimeOffset now, IServiceProvider services)
    {
        if (add is null || !StoreText.IsDeviceId(add.Id)
            || visible.FirstOrDefault(p => string.Equals(p.Id, add.PersonId, StringComparison.Ordinal)) is not { } person)
        {
            return null;
        }

        var at = add.At > now || add.At == default ? now : add.At;
        var id = AppApiContract.DiaryIdPrefix + add.Id;
        return add.Kind switch
        {
            DiaryKind.Meal => Meal(add, person, id, at, services),
            DiaryKind.Complaint => new DiaryEntry(
                id, person.Id, at, DiaryKind.Complaint,
                Complaints: DiaryEntry.ComplaintKinds.Where(k => add.Complaints.HasFlag(k)).Aggregate(Complaints.None, (all, k) => all | k),
                Strength: add.Strength, Note: add.Note),
            DiaryKind.NoComplaints => new DiaryEntry(id, person.Id, at, DiaryKind.NoComplaints),
            DiaryKind.Phase or DiaryKind.ThresholdDismissed or DiaryKind.DayMark or DiaryKind.Test or _ => null,
        };
    }

    private static DiaryEntry? Meal(AppDiaryAdd add, PersonProfile person, string id, DateTimeOffset at, IServiceProvider services)
    {
        var recipes = services.GetRequiredService<IRecipeQuery>();
        var meal = DiaryEndpoints.MealFrom(add.RecipeId, add.Text, recipes, language: null);
        return meal is null ? null : meal with
        {
            Id = id,
            PersonId = person.Id,
            At = at,
            Note = add.Note,
            Nutrition = DiaryEndpoints.NutritionOf(meal.RecipeId, person.Settings, recipes, services.GetRequiredService<RecipeExtrasStore>()),
        };
    }

    private static AppDiaryResponse State(HttpContext ctx)
    {
        var visible = Visible(ctx);
        var diary = ctx.RequestServices.GetRequiredService<DiaryStore>();
        return new AppDiaryResponse(
            [.. visible.Select(p => new AppDiaryPerson(p.Id, p.Name))],
            [.. visible.SelectMany(p => diary.For(p.Id)).OrderByDescending(e => e.At)]);
    }

    private static IReadOnlyList<PersonProfile> Visible(HttpContext ctx) =>
        DiaryAccess.Visible(ctx, ctx.RequestServices.GetRequiredService<ProfileStore>().GetAll());
}
