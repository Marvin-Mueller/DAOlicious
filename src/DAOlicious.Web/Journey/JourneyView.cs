using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Journey;

/// <summary>One country of the journey with its dish.</summary>
/// <param name="Country">The country on the map.</param>
/// <param name="Recipe">Its dish, rated for "Today for".</param>
/// <param name="Cooked">When the household first cooked it; null = not yet.</param>
public sealed record JourneyStop(MapCountry Country, RecipeListItem Recipe, DateOnly? Cooked);

/// <summary>
/// The culinary journey for the request's household: every stop, what was cooked and this
/// week's dish. Reads stored rows and the household's own answers, writes nothing.
/// </summary>
public sealed class JourneyView
{
    /// <summary>Where the journey lives.</summary>
    public const string Path = "/journey";

    private JourneyView(IReadOnlyList<JourneyStop> stops, JourneyStop? thisWeek)
    {
        Stops = stops;
        ThisWeek = thisWeek;
    }

    /// <summary>The stops, in the map's order; without dishes the household deleted.</summary>
    public IReadOnlyList<JourneyStop> Stops { get; }

    /// <summary>This week's dish; null when none is left that suits.</summary>
    public JourneyStop? ThisWeek { get; }

    /// <summary>Codes of the countries the household cooked.</summary>
    public IReadOnlyList<string> Cooked => [.. Stops.Where(s => s.Cooked is not null).Select(s => s.Country.Code)];

    /// <summary>The journey for the request; without stops when the household has none or its recipes cannot be read.</summary>
    /// <param name="context">The request, which decides whose diaries may be read; null = no one is signed in.</param>
    /// <param name="services">The request's services.</param>
    /// <param name="audience">Who eats ("Today for").</param>
    /// <param name="language">Language of the titles.</param>
    public static JourneyView For(HttpContext? context, IServiceProvider services, ActiveAudience audience, ContentLanguage? language)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(audience);
        if (services.CurrentJourney() is not { } journey)
        {
            return new([], null);
        }

        var household = services.CurrentHousehold();
        var audiences = services.GetRequiredService<AudienceResolver>();
        var logger = services.GetRequiredService<ILogger<JourneyView>>();
        var untaken = new FailSafeRecipeQuery(journey.Query, logger);
        var own = new FailSafeRecipeQuery(services.GetRequiredService<IRecipeQuery>(), logger);
        var extras = household.Extras.GetAll();
        var meals = DiaryAccess.Visible(context, household.People.GetAll()).SelectMany(p => household.Diary.For(p.Id)).ToList();
        List<JourneyStop> stops = [.. Dishes(new RecipeFilter(HideRed: false, Audience: audience.Settings, Language: language))
            .Select(r => (Recipe: r, Country: WorldMap.Shared.Find(JourneyRecipes.CountryOf(r.Id)), Extras: extras.GetValueOrDefault(r.Id)))
            .Where(r => r.Country is not null)
            .Select(r => new JourneyStop(
                r.Country!,
                r.Recipe with { ImagePath = RecipeImage.For(r.Recipe.ImagePath, r.Extras) },
                FirstCooked(r.Recipe.Id, r.Extras, meals, audiences.LocalDate)))];

        // Rated for the usual party, not for "Today for": a guest tonight must not change the week's dish.
        // A dish in the trash is still one of the countries: without it every later week would move.
        var unsuitable = Dishes(new RecipeFilter(HideRed: false, Audience: audiences.Resolve(null, null).Settings))
            .Where(r => r.Verdict == Verdict.Red || Deleted(r.Id))
            .Select(r => JourneyRecipes.CountryOf(r.Id))
            .ToHashSet(StringComparer.Ordinal);
        var pick = JourneyWeek.Pick(
            stops.Select(s => s.Country.Code),
            stops.Where(s => s.Cooked is not null).ToDictionary(s => s.Country.Code, s => s.Cooked!.Value, StringComparer.Ordinal),
            c => !unsuitable.Contains(c),
            audiences.Today());
        return new([.. stops.Where(s => !Deleted(s.Recipe.Id))], stops.FirstOrDefault(s => s.Country.Code == pick));

        bool Deleted(string recipeId)
        {
            return extras.GetValueOrDefault(recipeId)?.DeletedAt is not null;
        }

        // A taken dish as the household reads it: its own version and homemade parts can change the title and the rating.
        IEnumerable<RecipeListItem> Dishes(RecipeFilter filter)
        {
            var taken = own.Query(filter).Where(r => JourneyRecipes.Is(r.Id)).ToDictionary(r => r.Id, StringComparer.Ordinal);
            return untaken.Query(filter).Where(r => JourneyRecipes.Is(r.Id)).Select(r => taken.GetValueOrDefault(r.Id, r));
        }
    }

    /// <summary>
    /// The first day a recipe counts as cooked: someone answered "How was it?", gave it stars or
    /// noted it in the diary. A changed answer keeps its first day. Planning it is not enough.
    /// </summary>
    public static DateOnly? FirstCooked(
        string recipeId, RecipeExtras? extras, IEnumerable<DiaryEntry> meals, Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(meals);
        List<DateOnly> days =
        [
            .. extras?.Tried?.Select(t => t.First ?? t.On) ?? [],
            .. extras?.Ratings?.Select(r => r.First ?? r.On) ?? [],
            .. meals.Where(m => m.Kind == DiaryKind.Meal && m.RecipeId == recipeId).Select(m => localDate(m.At)),
        ];
        return days.Count == 0 ? null : days.Min();
    }
}
