using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Diary;

/// <summary>
/// "Cooked" on the Today card (feature map, diary row): one tap logs today's planned dish
/// as a meal in the diary of everyone in its party whose diary the request may see
/// (<see cref="DiaryAccess"/>), the same entry the diary's meal sheet writes for a recipe.
/// Nobody gets the same dish twice on one day, so a second tap changes nothing.
/// </summary>
public static class DiaryCooked
{
    /// <summary>The form post of the "Cooked" button.</summary>
    public const string Path = "/tagebuch/gekocht";

    /// <summary>Where the post returns: the recipe list with the Today card.</summary>
    public const string Back = "/#today-card";

    /// <summary>
    /// The people of <paramref name="party"/> who have no meal of <paramref name="recipeId"/> on
    /// <paramref name="day"/> yet, in party order.
    /// </summary>
    /// <param name="party">The planned meal's people the request may see.</param>
    /// <param name="entriesOf">A person's diary entries.</param>
    /// <param name="recipeId">The planned recipe.</param>
    /// <param name="day">The local day.</param>
    /// <param name="localDate">Local day of a stored time.</param>
    public static IReadOnlyList<PersonProfile> Open(
        IEnumerable<PersonProfile> party,
        Func<string, IReadOnlyList<DiaryEntry>> entriesOf,
        string recipeId,
        DateOnly day,
        Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(entriesOf);
        ArgumentNullException.ThrowIfNull(localDate);
        return [.. party.Where(p => !entriesOf(p.Id).Any(e =>
            e.Kind == DiaryKind.Meal
            && string.Equals(e.RecipeId, recipeId, StringComparison.Ordinal)
            && localDate(e.At) == day))];
    }

    /// <summary>The planned meal's people whose diary this request may see.</summary>
    public static IReadOnlyList<PersonProfile> Party(HttpContext? context, AudienceResolver audiences, PlannedMeal meal)
    {
        ArgumentNullException.ThrowIfNull(audiences);
        ArgumentNullException.ThrowIfNull(meal);
        var party = audiences.Resolve(meal.AudienceKey).People;
        return [.. DiaryAccess.Visible(context, audiences.People).Where(p => party.Any(q => q.Id == p.Id))];
    }

    /// <summary>Maps the "Cooked" post.</summary>
    public static IEndpointRouteBuilder MapDiaryCooked(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, (HttpContext ctx, IFormCollection form, AudienceResolver audiences, MealPlanStore plan, TimeProvider time) =>
        {
            var today = audiences.Today();
            var id = form["mealId"].ToString();
            if (plan.GetAll().FirstOrDefault(m => m.Id == id && m.Day == today) is { } meal)
            {
                Log(ctx, audiences, meal, today, time.GetUtcNow());
            }

            return Results.LocalRedirect(Back);
        });
        return app;
    }

    private static void Log(HttpContext ctx, AudienceResolver audiences, PlannedMeal meal, DateOnly today, DateTimeOffset now)
    {
        var services = ctx.RequestServices;
        var diary = services.GetRequiredService<DiaryStore>();
        var open = Open(Party(ctx, audiences, meal), diary.For, meal.RecipeId, today, audiences.LocalDate);
        if (open.Count == 0)
        {
            return;
        }

        var recipes = new FailSafeRecipeQuery(
            services.GetRequiredService<IRecipeQuery>(),
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DiaryCooked)));
        var language = services.GetRequiredService<Localization.Texts>().Language.Content;
        // An unreadable recipe DB never loses the entry: the plan's title, as free text.
        var entry = DiaryEndpoints.MealFrom(meal.RecipeId, null, recipes, language)
            ?? (DiaryEntry.Clean(meal.RecipeTitle) is { } title ? new DiaryEntry("", "", default, DiaryKind.Meal, Title: title) : null);
        if (entry is null)
        {
            return;
        }

        var extras = services.GetRequiredService<RecipeExtrasStore>();
        foreach (var person in open)
        {
            _ = diary.Add(entry with
            {
                PersonId = person.Id,
                At = now,
                Nutrition = DiaryEndpoints.NutritionOf(entry.RecipeId, person.Settings, recipes, extras),
            }, now);
        }
    }
}
