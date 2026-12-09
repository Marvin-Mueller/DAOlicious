using System.Globalization;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Occasions on <c>/woche</c> (wish 33b, docs/features/occasions.md): name a day's slot with a serving time,
/// or remove the name (the dishes stay). Plain form posts, antiforgery checked by the form
/// binding; the week page shows the block and the timeline.
/// </summary>
public static class OccasionEndpoints
{
    /// <summary>Route that names a slot.</summary>
    public const string SetPath = "/woche/anlass";

    /// <summary>Route that removes an occasion.</summary>
    public const string RemovePath = "/woche/anlass/entfernen";

    /// <summary>Serving time when none is typed.</summary>
    public static readonly TimeOnly DefaultServeAt = new(18, 30);

    /// <summary>Reads a typed time ("18:30", "1830" is not accepted); null when malformed.</summary>
    public static TimeOnly? ParseTime(string? value) =>
        TimeOnly.TryParseExact((value ?? "").Trim(), ["HH:mm", "H:mm", "HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;

    /// <summary>Maps the occasion routes.</summary>
    public static IEndpointRouteBuilder MapOccasionEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(SetPath, (IFormCollection form, OccasionStore occasions, Profiles.AudienceResolver audiences) =>
            Results.LocalRedirect(Save(form, occasions, audiences.Today())));

        _ = app.MapPost(RemovePath, (IFormCollection form, OccasionStore occasions, Profiles.AudienceResolver audiences) =>
        {
            var today = audiences.Today();
            var id = form["id"].ToString();
            var day = occasions.GetAll().FirstOrDefault(o => o.Id == id)?.Day ?? today;
            occasions.Remove(id, today);
            return Results.LocalRedirect(MealPlanEndpoints.WeekUrl(day));
        });

        return app;
    }

    /// <summary>Names the posted slot; returns the week to go back to.</summary>
    private static string Save(IFormCollection form, OccasionStore occasions, DateOnly today)
    {
        if (MealPlanEndpoints.PlannableSlot(form, today) is not (var day, var meal))
        {
            return MealPlanEndpoints.WeekUrl(today);
        }

        _ = occasions.Set(day, meal, form["name"], ParseTime(form["time"]) ?? DefaultServeAt, today);
        return MealPlanEndpoints.WeekUrl(day);
    }
}
