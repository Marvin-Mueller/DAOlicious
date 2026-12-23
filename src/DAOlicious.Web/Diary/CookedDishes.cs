using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Diary;

/// <summary>
/// How many of the app's dishes a person has cooked and eaten, for the chef's hat on their
/// avatar. The diary is the only record of it: "Cooked" on the Today card writes it there.
/// </summary>
public static class CookedDishes
{
    /// <summary>From this many dishes on the avatar wears the hat.</summary>
    public const int ForHat = 100;

    /// <summary>Dishes from recipes in the diary; the same recipe twice on one day is one cooking.</summary>
    public static int Count(IEnumerable<DiaryEntry> entries, Func<DateTimeOffset, DateOnly> localDate) =>
        entries
            .Where(e => e is { Kind: DiaryKind.Meal, RecipeId: not null })
            .Select(e => (e.RecipeId, localDate(e.At)))
            .Distinct()
            .Count();

    /// <summary>Whether this request may see the person's diary and it holds enough dishes.</summary>
    public static bool EarnedHat(HttpContext? context, AudienceResolver audiences, string? personId)
    {
        ArgumentNullException.ThrowIfNull(audiences);
        return context is not null
            && SignedIn.CanOpenApp(context)
            && DiaryAccess.Find(context, audiences.People, personId) is { } person
            && Count(context.RequestServices.GetRequiredService<DiaryStore>().For(person.Id), audiences.LocalDate) >= ForHat;
    }
}
