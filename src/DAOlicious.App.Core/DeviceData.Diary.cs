using DAOlicious.Domain;

namespace DAOlicious.App.Core;

/// <summary>Diary entries as a person makes them on this device: local times and typed texts.</summary>
public sealed partial class DeviceData
{
    /// <summary>Local time of a moment on this device.</summary>
    public DateTime ToLocal(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone).DateTime;

    /// <summary>A local time of this device as a moment, never later than now.</summary>
    public DateTimeOffset FromLocal(DateTime local)
    {
        // The hour a clock change skips does not exist: an hour later is what the person's clock showed.
        var time = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        time = _time.LocalTimeZone.IsInvalidTime(time) ? time.AddHours(1) : time;
        var at = new DateTimeOffset(time, _time.LocalTimeZone.GetUtcOffset(time));
        var now = _time.GetLocalNow();
        return at > now ? now : at;
    }

    /// <summary>
    /// Logs a meal from what somebody typed or tapped. A text that is exactly a recipe's title
    /// counts as that recipe with all its foods, as on the web.
    /// </summary>
    public void LogMeal(string personId, DateTime local, string? recipeId, string text)
    {
        var recipe = recipeId is null
            ? Recipes().FirstOrDefault(r => string.Equals(r.Recipe.Title.Trim(), text, StringComparison.OrdinalIgnoreCase))?.Recipe
            : Recipe(recipeId);
        LogMeal(personId, FromLocal(local), recipe, recipe is null ? text : null);
    }

    /// <summary>
    /// Logs that a day went without complaints: today now, an earlier day in its evening. A day
    /// that has an answer already keeps it, because a second one would repeat or contradict it.
    /// </summary>
    public void LogNoComplaints(string personId, DateOnly day)
    {
        if (Diary()?.Entries.Any(e => e.PersonId == personId && e.Kind is DiaryKind.Complaint or DiaryKind.NoComplaints
            && DateOnly.FromDateTime(ToLocal(e.At)) == day) != false)
        {
            return;
        }

        LogNoComplaints(personId, FromLocal(day == DateOnly.FromDateTime(_time.GetLocalNow().DateTime)
            ? _time.GetLocalNow().DateTime
            : day.ToDateTime(new TimeOnly(21, 0))));
    }
}
