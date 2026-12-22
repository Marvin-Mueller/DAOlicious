using System.Globalization;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Diary;

/// <summary>
/// Day marks of the diary (docs/plans/diary-cofactors.md): "Spielte noch etwas mit?" for one day,
/// from the day sheet, the complaint sheet or the day check of a guided test. One mark per person and day; saving no chip removes
/// it. Visibility as every diary post (<see cref="DiaryAccess"/>).
/// </summary>
public static class DiaryDayEndpoints
{
    /// <summary>The form post of the day sheet.</summary>
    public const string Path = "/diary/day";

    /// <summary>Name of the chip fields.</summary>
    public const string FactorField = "factor";

    /// <summary>
    /// The chips that changed (js/day-chips.js), each with its <see cref="OnField"/> at the same
    /// position: only they are set or cleared, the others stay.
    /// </summary>
    public const string ToggleField = "toggle";

    /// <summary>Whether each <see cref="ToggleField"/> chip is now on.</summary>
    public const string OnField = "on";

    /// <summary>Hidden field of the complaint sheet: its day chips were shown, so their state counts.</summary>
    public const string ShownField = "dayFactors";

    /// <summary>Maps the day sheet post.</summary>
    internal static void Map(IEndpointRouteBuilder app) =>
        DiaryEndpoints.MapPost(app, Path, (ctx, form, person, now) =>
        {
            var audiences = ctx.RequestServices.GetRequiredService<AudienceResolver>();
            if (MarkAt(form["day"].ToString(), audiences, now) is not { } at)
            {
                return DiaryEndpoints.NothingSaved;
            }

            Save(ctx, form, person, at, now);
            return "tag";
        });

    /// <summary>
    /// The chips of another form (the complaint sheet, the test's day check) set the mark of the day
    /// of <paramref name="at"/>, only when the form showed them.
    /// </summary>
    internal static void FromForm(HttpContext ctx, IFormCollection form, PersonProfile person, DateTimeOffset at, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(form[ShownField].ToString()))
        {
            return;
        }

        var audiences = ctx.RequestServices.GetRequiredService<AudienceResolver>();
        var day = audiences.LocalDate(at).ToString(DiaryEndpoints.DayFormat, CultureInfo.InvariantCulture);
        if (MarkAt(day, audiences, now) is { } noon)
        {
            Save(ctx, form, person, noon, now);
        }
    }

    private static void Save(HttpContext ctx, IFormCollection form, PersonProfile person, DateTimeOffset noon, DateTimeOffset now)
    {
        var audiences = ctx.RequestServices.GetRequiredService<AudienceResolver>();
        var store = ctx.RequestServices.GetRequiredService<DiaryStore>();
        if (form.ContainsKey(ToggleField))
        {
            store.ChangeDayMark(person.Id, noon, current => Toggled(current, form), audiences.LocalDate, now);
        }
        else
        {
            store.SetDayMark(person.Id, noon, Factors(form), audiences.LocalDate, now);
        }
    }

    /// <summary>The day's marks with the changed chips set or cleared; an unknown chip changes nothing.</summary>
    public static DayFactors Toggled(DayFactors current, IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(form);
        var ons = form[OnField];
        var result = current;
        for (var i = 0; i < form[ToggleField].Count; i++)
        {
            if (!Enum.TryParse<DayFactors>(form[ToggleField][i], out var factor) || !DiaryEntry.FactorKinds.Contains(factor))
            {
                continue;
            }

            result = string.Equals(i < ons.Count ? ons[i] : null, "true", StringComparison.Ordinal) ? result | factor : result & ~factor;
        }

        return result;
    }

    /// <summary>The chips of a form; unknown values are ignored.</summary>
    public static DayFactors Factors(IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(form);
        var factors = DayFactors.None;
        foreach (var value in form[FactorField])
        {
            if (Enum.TryParse<DayFactors>(value, out var factor) && DiaryEntry.FactorKinds.Contains(factor))
            {
                factors |= factor;
            }
        }

        return factors;
    }

    /// <summary>
    /// The moment a day mark is stored at: noon of the day; null for a broken day, a future day or
    /// one older than the diary keeps.
    /// </summary>
    public static DateTimeOffset? MarkAt(string? day, AudienceResolver audiences, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(audiences);
        return DiaryEndpoints.NoComplaintsAt(day, audiences, now) is { } at
            ? audiences.FromLocal(audiences.LocalDate(at).ToDateTime(new TimeOnly(12, 0)))
            : null;
    }
}
