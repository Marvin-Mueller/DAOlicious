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

    /// <summary>All stops, in the map's order.</summary>
    public IReadOnlyList<JourneyStop> Stops { get; }

    /// <summary>This week's dish; null when none is left that suits.</summary>
    public JourneyStop? ThisWeek { get; }

    /// <summary>Codes of the countries the household cooked.</summary>
    public IReadOnlyList<string> Cooked => [.. Stops.Where(s => s.Cooked is not null).Select(s => s.Country.Code)];

    /// <summary>The journey for the request; without stops when the household has none or its recipes cannot be read.</summary>
    public static JourneyView For(IServiceProvider services, ActiveAudience audience, ContentLanguage? language)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(audience);
        if (services.CurrentJourney() is not { } journey)
        {
            return new([], null);
        }

        var household = services.CurrentHousehold();
        var audiences = services.GetRequiredService<AudienceResolver>();
        var recipes = new FailSafeRecipeQuery(journey.Query, services.GetRequiredService<ILogger<JourneyView>>());
        var extras = household.Extras.GetAll();
        var meals = household.People.GetAll().SelectMany(p => household.Diary.For(p.Id)).ToList();
        List<JourneyStop> stops = [.. recipes.Query(new RecipeFilter(HideRed: false, Audience: audience.Settings, Language: language))
            .Where(r => JourneyRecipes.Is(r.Id))
            .Select(r => (Recipe: r, Country: WorldMap.Shared.Find(JourneyRecipes.CountryOf(r.Id)), Extras: extras.GetValueOrDefault(r.Id)))
            .Where(r => r.Country is not null)
            .Select(r => new JourneyStop(
                r.Country!,
                r.Recipe with { ImagePath = RecipeImage.For(r.Recipe.ImagePath, r.Extras) },
                FirstCooked(r.Recipe.Id, r.Extras, meals, audiences.LocalDate)))];

        // Rated for the usual party, not for "Today for": a guest tonight must not change the week's dish.
        var unsuitable = recipes.Query(new RecipeFilter(HideRed: false, Audience: audiences.Resolve(null, null).Settings))
            .Where(r => r.Verdict == Verdict.Red && JourneyRecipes.Is(r.Id))
            .Select(r => JourneyRecipes.CountryOf(r.Id))
            .ToHashSet(StringComparer.Ordinal);
        var pick = JourneyWeek.Pick(
            stops.Select(s => s.Country.Code),
            stops.Where(s => s.Cooked is not null).ToDictionary(s => s.Country.Code, s => s.Cooked!.Value, StringComparer.Ordinal),
            c => !unsuitable.Contains(c),
            audiences.Today());
        return new(stops, stops.FirstOrDefault(s => s.Country.Code == pick));
    }

    /// <summary>
    /// The first day a recipe counts as cooked: someone answered "How was it?", gave it stars or
    /// noted it in the diary. Planning it is not enough.
    /// </summary>
    public static DateOnly? FirstCooked(
        string recipeId, RecipeExtras? extras, IEnumerable<DiaryEntry> meals, Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(meals);
        List<DateOnly> days =
        [
            .. extras?.Tried?.Select(t => t.On) ?? [],
            .. extras?.Ratings?.Select(r => r.On) ?? [],
            .. meals.Where(m => m.Kind == DiaryKind.Meal && m.RecipeId == recipeId).Select(m => localDate(m.At)),
        ];
        return days.Count == 0 ? null : days.Min();
    }
}
