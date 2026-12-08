using System.Globalization;

namespace DAOlicious.Web.Diary;

/// <summary>
/// The period of the doctor report and the nutrition export (ADR 0025): the last 2, 4 or 12
/// weeks up to today, chosen with the query value <c>wochen</c>; anything else means 4.
/// </summary>
public static class DiaryPeriod
{
    /// <summary>The periods offered, in weeks.</summary>
    public static readonly IReadOnlyList<int> Choices = [2, 4, 12];

    /// <summary>The period of a query value.</summary>
    public static int Weeks(string? value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var weeks) && Choices.Contains(weeks) ? weeks : 4;

    /// <summary>First day of a period of <paramref name="weeks"/> that ends <paramref name="today"/>.</summary>
    public static DateOnly From(DateOnly today, int weeks) => today.AddDays((-7 * weeks) + 1);
}
