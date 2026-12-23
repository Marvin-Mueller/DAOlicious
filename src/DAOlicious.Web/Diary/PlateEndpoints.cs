using DAOlicious.Data;
using DAOlicious.Web.Import;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Diary;

/// <summary>
/// "Foto vom Teller" in the diary's meal sheet and "Gericht fotografieren" under eating out
/// (docs/features/plate-photo.md): the photo becomes a plate folder of the draft store, from the diary
/// together with the household's recipes it may match (a plain read of stored data), and the
/// ingest reads it as a background job. The meal sheet then offers up to three of those recipes;
/// the guessed dish is checked on its own page (<see cref="PlateDishEndpoints"/>). Antiforgery is
/// checked by the form binding.
/// </summary>
public static class PlateEndpoints
{
    /// <summary>Upload route.</summary>
    public const string Path = "/diary/plate";

    /// <summary>Query parameter with the plate folder's id.</summary>
    public const string PlateParam = "plate";

    /// <summary>Query parameter with the matching job's id.</summary>
    public const string JobParam = "job";

    /// <summary>Query parameter with a problem code of the upload (empty, type, large).</summary>
    public const string ProblemParam = "plate-problem";

    /// <summary>Form field and query parameter: where the photo was taken from, <see cref="FromEatingOut"/> or nothing (diary).</summary>
    public const string FromParam = "from";

    /// <summary>The photo comes from the eating-out page: a restaurant's dish, so no own recipe is searched.</summary>
    public const string FromEatingOut = "eating-out";

    /// <summary>Maps the upload route.</summary>
    public static IEndpointRouteBuilder MapPlateEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, async (HttpContext ctx, IFormCollection form, AudienceResolver audiences, DraftReading reading,
            DraftStore drafts, IImportJobScheduler jobs, CancellationToken ct) =>
        {
            if (!reading.Enabled || DiaryAccess.Find(ctx, audiences.People, form["personId"].ToString()) is not { } person)
            {
                return Results.LocalRedirect(DiaryEndpoints.PagePath);
            }

            var eatingOut = form[FromParam] == FromEatingOut;
            var page = eatingOut ? $"{EatingOut.MenuEndpoints.PagePath}?new=1" : DiaryEndpoints.PageHref(person.Id);
            var file = form.Files.GetFile("file");
            if (Problem(file) is { } problem)
            {
                return Results.LocalRedirect($"{page}&{ProblemParam}={problem}");
            }

            var recipes = eatingOut ? [] : ForPhoto(ctx.RequestServices, person.Id);
            var language = ctx.RequestServices.GetRequiredService<Localization.Texts>().Language.BaseLanguage;
            var photo = new DraftFile(file!.FileName, file.ContentType, file.OpenReadStream());
            await using (photo.Content.ConfigureAwait(false))
            {
                var id = await drafts.CreatePlateAsync(photo, person.Id, recipes, language, ct).ConfigureAwait(false);
                var job = jobs.EnqueueMatchPlate(id);
                return Results.LocalRedirect(eatingOut
                    ? PlateDishEndpoints.PageHref(id, FromEatingOut, job.Id)
                    : $"{page}&{PlateParam}={id}&{JobParam}={job.Id}");
            }
        }).WithMetadata(new RequestSizeLimitAttribute(DraftEndpoints.MaxFileBytes + (1024 * 1024)));

        return app.MapPlateDishEndpoints();
    }

    /// <summary>What to do about a problem code of the last upload; null without one.</summary>
    public static string? ProblemText(string? problem, Localization.Texts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return problem switch
        {
            null or "" => null,
            "large" => texts["Diary.Plate.Large"],
            "type" => texts["Diary.Plate.Type"],
            _ => texts["Diary.Plate.Empty"],
        };
    }

    /// <summary>Problem code of an upload, or null when it is a photo that can be read.</summary>
    internal static string? Problem(IFormFile? file) => file switch
    {
        null or { Length: 0 } => "empty",
        { Length: > DraftEndpoints.MaxFileBytes } => "large",
        _ when !(file.ContentType ?? "").StartsWith("image/", StringComparison.OrdinalIgnoreCase)
            || !DraftStore.IsSupported(new DraftFile(file.FileName, file.ContentType, Stream.Null)) => "type",
        _ => null,
    };

    /// <summary>
    /// Today's dishes for the meal sheet's first chips: planned today, then cooked today (a
    /// "Tolerated it?" answer or stars from today), each once, with the title in the shown language.
    /// </summary>
    public static IReadOnlyList<(string Id, string Title)> TodayDishes(
        MealPlanStore plan, RecipeExtrasStore extras, IRecipeQuery recipes, DateOnly today, ContentLanguage? language)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(recipes);
        var planned = plan.GetAll()
            .Where(m => m.Day == today)
            .Select(m => (m.RecipeId, Title: recipes.GetById(m.RecipeId, language)?.Title ?? m.RecipeTitle));
        var cooked = PlateCandidates.CookedOn(extras.GetAll(), today)
            .Select(id => (RecipeId: id, recipes.GetById(id, language)?.Title))
            .Where(c => c.Title is not null)
            .Select(c => (c.RecipeId, c.Title!));
        return [.. planned.Concat(cooked).DistinctBy(m => m.RecipeId)];
    }

    /// <summary>The recipes a photo is matched against, in <see cref="PlateCandidates.Order"/> order, with a few ingredient names.</summary>
    internal static IReadOnlyList<PlateRecipe> ForPhoto(IServiceProvider services, string personId)
    {
        var audiences = services.GetRequiredService<AudienceResolver>();
        var extras = services.GetRequiredService<RecipeExtrasStore>();
        var language = services.GetRequiredService<Localization.Texts>().Language.Content;
        var recipes = new FailSafeRecipeQuery(
            services.GetRequiredService<IRecipeQuery>(),
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(PlateEndpoints)));
        var today = audiences.Today();
        var all = recipes.Query(new RecipeFilter(HideRed: false, Language: language)).Select(r => (r.Id, r.Title)).ToList();
        var titles = all.DistinctBy(r => r.Id).ToDictionary(r => r.Id, r => r.Title, StringComparer.Ordinal);
        var stored = extras.GetAll();
        var order = PlateCandidates.Order(
            services.GetRequiredService<MealPlanStore>().GetAll().Where(m => m.Day == today).Select(m => m.RecipeId),
            PlateCandidates.CookedOn(stored, today),
            stored.Values.Where(e => e.Favorite && e.DeletedAt is null).Select(e => e.RecipeId),
            PlateCandidates.LoggedSince(services.GetRequiredService<DiaryStore>().For(personId), today.AddDays(-PlateCandidates.RecentDays), audiences.LocalDate),
            all);
        return [.. order.Select(id => new PlateRecipe(
            id,
            titles[id],
            PlateCandidates.Ingredients(recipes.GetById(id)?.Ingredients.Where(i => !i.Basic).Select(i => i.CanonicalName) ?? [])))];
    }
}
