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

            ctx.RequestServices.GetRequiredService<DiaryStore>().SetDayMark(person.Id, at, Factors(form), audiences.LocalDate, now);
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
            ctx.RequestServices.GetRequiredService<DiaryStore>().SetDayMark(person.Id, noon, Factors(form), audiences.LocalDate, now);
        }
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
