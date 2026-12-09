using System.Text.RegularExpressions;
using DAOlicious.Web.Guests;

namespace DAOlicious.Web.Planning;

/// <summary>One dish of an occasion as the timeline needs it: stored data only.</summary>
/// <param name="RecipeId">Recipe id (for the link to its time fields).</param>
/// <param name="Title">Title in the shown language.</param>
/// <param name="Course">Course from the recipe's categories (<see cref="GuestMenu.CourseOf"/>).</param>
/// <param name="TotalMinutes">Stored total time, else preparation plus cooking; null when unknown.</param>
/// <param name="Steps">The stored steps in the shown language.</param>
public sealed record TimelineCourse(string RecipeId, string Title, MenuCourse Course, int? TotalMinutes, IReadOnlyList<string> Steps);

/// <summary>Where a line of the timeline belongs.</summary>
public enum TimelineGroup
{
    /// <summary>The day before ("über Nacht", "am Vortag" in the recipe's own steps).</summary>
    DayBefore = 0,

    /// <summary>On the day, before the first course is served.</summary>
    Day = 1,

    /// <summary>While eating: a later course that starts after the first one is served.</summary>
    AtTable = 2,
}

/// <summary>One line: start cooking a dish (with its time and when it is ready), or a step for the day before.</summary>
/// <param name="Group">Where the line belongs.</param>
/// <param name="Course">The dish.</param>
/// <param name="Start">When to start; null for a step of the day before (no clock time is guessed).</param>
/// <param name="Ready">When the dish is ready; null for a step of the day before.</param>
/// <param name="Step">The recipe step that asks for the day before; null for a start line.</param>
public sealed record TimelineLine(TimelineGroup Group, TimelineCourse Course, DateTime? Start, DateTime? Ready, string? Step);

/// <summary>The timeline of one occasion.</summary>
/// <param name="MissingTime">Dishes without any stored time ("Zeit fehlt"), left out of the clock.</param>
/// <param name="Lines">Lines in order: the day before first, then by start time.</param>
public sealed record PrepTimelinePlan(IReadOnlyList<TimelineCourse> MissingTime, IReadOnlyList<TimelineLine> Lines)
{
    /// <summary>Nothing to show: no dish has a time and none asks for the day before.</summary>
    public bool IsEmpty => MissingTime.Count == 0 && Lines.Count == 0;
}

/// <summary>
/// The prep timeline of an occasion (docs/features/occasions.md point 3), counted back from the serving time.
/// Pure arithmetic over stored data: the first course is ready at the serving time, every
/// later course after the occasion's gaps, each dish starts its total time before it is
/// ready. No time, no guess: a dish without one is listed as missing. Steps that ask for the
/// day before ("über Nacht", "am Vortag" and their en/es forms) go to the day before as they
/// are written; nothing else is moved ahead (docs/features/occasions.md point 4, storage rules in a later stage).
/// Same input, same timeline.
/// </summary>
public static partial class PrepTimeline
{
    /// <summary>Builds the timeline; dishes keep their course, several dishes of one course are ready together.</summary>
    public static PrepTimelinePlan For(IReadOnlyList<TimelineCourse> courses, DateOnly day, Occasion occasion)
    {
        ArgumentNullException.ThrowIfNull(courses);
        ArgumentNullException.ThrowIfNull(occasion);
        var serveAt = day.ToDateTime(occasion.ServeAt);
        var ready = ReadyTimes(courses, serveAt, occasion);
        var lines = new List<TimelineLine>();
        foreach (var course in courses)
        {
            if (AheadStep(course.Steps) is { } step)
            {
                lines.Add(new TimelineLine(TimelineGroup.DayBefore, course, null, null, step));
            }

            if (course.TotalMinutes is > 0 and var minutes)
            {
                var done = ready[course.Course];
                var start = done.AddMinutes(-minutes);
                lines.Add(new TimelineLine(start >= serveAt ? TimelineGroup.AtTable : TimelineGroup.Day, course, start, done, null));
            }
        }

        var missing = courses.Where(c => c.TotalMinutes is not > 0).ToList();
        return new PrepTimelinePlan(
            missing,
            [.. lines.OrderBy(l => l.Group).ThenBy(l => l.Start ?? DateTime.MinValue).ThenBy(l => l.Course.Course).ThenBy(l => l.Course.Title, StringComparer.CurrentCulture)]);
    }

    /// <summary>
    /// Ready time per course: the first course on the table at the serving time, the main dish
    /// <see cref="Occasion.MainGap"/> later, the dessert <see cref="Occasion.DessertGap"/> after
    /// the main dish. A menu without a starter serves the main dish first.
    /// </summary>
    public static IReadOnlyDictionary<MenuCourse, DateTime> ReadyTimes(IReadOnlyList<TimelineCourse> courses, DateTime serveAt, Occasion occasion)
    {
        ArgumentNullException.ThrowIfNull(courses);
        ArgumentNullException.ThrowIfNull(occasion);
        var has = courses.Select(c => c.Course).ToHashSet();
        var main = has.Contains(MenuCourse.Starter) ? serveAt.AddMinutes(occasion.MainGap) : serveAt;
        var dessert = has.Contains(MenuCourse.Starter) || has.Contains(MenuCourse.Main) ? main.AddMinutes(occasion.DessertGap) : serveAt;
        return new Dictionary<MenuCourse, DateTime>
        {
            [MenuCourse.Starter] = serveAt,
            [MenuCourse.Main] = main,
            [MenuCourse.Dessert] = dessert,
        };
    }

    /// <summary>The first step that asks for the day before, or null.</summary>
    public static string? AheadStep(IReadOnlyList<string> steps) =>
        steps?.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s) && DayBefore().IsMatch(s))?.Trim();

    // German, English and Spanish steps (stored translations, as StepTimers).
    [GeneratedRegex(@"\b(\u00fcber\s+nacht|am\s+vortag|vom\s+vortag|einen\s+tag\s+(vorher|zuvor)|overnight|the\s+(day|night)\s+before|a\s+day\s+ahead|toda\s+la\s+noche|el\s+d[i\u00ed]a\s+anterior|la\s+noche\s+anterior)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DayBefore();
}
