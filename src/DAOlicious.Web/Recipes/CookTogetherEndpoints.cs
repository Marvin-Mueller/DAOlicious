using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Security;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Cooking together (docs/features/cooking-together.md): start, whose phone this is and end are plain
/// form posts of the cooking page; done screens and handed-over ones are posted by
/// js/cook-together.js, which reads the state again whenever the household's stamp changes.
/// </summary>
public static class CookTogetherEndpoints
{
    /// <summary>GET: the state as JSON (204 when nobody cooks together). POST: starts.</summary>
    public const string Path = "/cook-together";

    /// <summary>Marks a screen as done or open again.</summary>
    public const string DonePath = Path + "/done";

    /// <summary>Gives a screen to one of the two.</summary>
    public const string GivePath = Path + "/give";

    /// <summary>Says whose phone this is.</summary>
    public const string MePath = Path + "/me";

    /// <summary>Ends it for both.</summary>
    public const string EndPath = Path + "/end";

    /// <summary>Cookie with the person cooking at this phone, when it is not the one signed in.</summary>
    public const string MeCookie = "dao-cook-me";

    /// <summary>Query key of the cooking page: the cooking together that has just ended, so its end counts for the same party.</summary>
    public const string EndedParam = "ended";

    /// <summary>What a phone needs to know after a change.</summary>
    /// <param name="Id">The cooking it belongs to.</param>
    /// <param name="RecipeId">The recipe.</param>
    /// <param name="Owners">Who has each screen.</param>
    /// <param name="Done">Numbers of the done screens.</param>
    internal sealed record State(string Id, string RecipeId, IReadOnlyList<int> Owners, IReadOnlyList<int> Done)
    {
        /// <summary>The state of a running cooking.</summary>
        public static State Of(CookTogether cooking) => new(cooking.Id, cooking.RecipeId, cooking.Owners, cooking.Done);
    }

    /// <summary>Maps the routes; called from <see cref="RecipeSetup.MapRecipeArea"/>.</summary>
    public static IEndpointRouteBuilder MapCookTogether(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet(Path, (HttpContext ctx, CookTogetherStore store, TimeProvider time) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            return store.Running(time.GetUtcNow()) is { } running ? Results.Json(State.Of(running)) : Results.NoContent();
        });

        _ = app.MapPost(Path, (IFormCollection form, HttpContext ctx, CookTogetherStore store, CookNowStore alone, AudienceResolver audiences, IRecipeQuery recipes, Texts texts, TimeProvider time) =>
        {
            var recipeId = form["recipeId"].ToString();
            var original = form["original"].ToString() == "1";
            var version = RecipeVersion.Normalize(form["version"]);
            // The page has divided the steps it shows; which text that is depends on more than the id.
            if (recipes.GetById(recipeId) is not null
                && Pair(form["stove"], form["beside"], audiences.People) is { } pair
                && ParseOwners(form["owners"]) is { } owners)
            {
                var now = time.GetUtcNow();
                // Joining somebody who already cooks: it stays their meal, for the people they chose.
                var with = form["with"].ToString();
                var cook = alone.Running(now).FirstOrDefault(c => c.Id == with);
                var audience = cook is not null
                    ? audiences.Resolve(cook.Party) with { Guests = cook.Guests }
                    : audiences.Resolve(ctx);
                alone.EndRecipe(recipeId, now);
                store.Start(new CookTogether(now, recipeId, original, version,
                    original ? ContentLanguage.Original : texts.Language.Content, audience.Key, audience.Guests, pair, owners, Before(owners.Count, cook, form["steps"])));
            }

            return Results.LocalRedirect(CookingAddress.For(recipeId, original ? "1" : null, version, 0));
        });

        _ = app.MapPost(DonePath, (IFormCollection form, CookTogetherStore store, TimeProvider time) =>
        {
            store.Mark(form["id"].ToString(), Number(form["screen"]), form["done"].ToString() == "1", time.GetUtcNow());
            return Results.NoContent();
        });

        _ = app.MapPost(GivePath, (IFormCollection form, CookTogetherStore store, TimeProvider time) =>
        {
            store.Give(form["id"].ToString(), Number(form["screen"]), Number(form["person"]), time.GetUtcNow());
            return Results.NoContent();
        });

        _ = app.MapPost(MePath, (IFormCollection form, HttpContext ctx, CookTogetherStore store, TimeProvider time) =>
        {
            if (store.Running(time.GetUtcNow()) is not { } running)
            {
                return Results.LocalRedirect("/");
            }

            if (running.People.Contains(form["person"].ToString(), StringComparer.Ordinal))
            {
                PreferenceCookie.Append(ctx, MeCookie, form["person"].ToString(), CookTogetherStore.Lifetime);
            }

            return Results.LocalRedirect(Address(running));
        });

        _ = app.MapPost(EndPath, (IFormCollection form, CookTogetherStore store, TimeProvider time) =>
        {
            var now = time.GetUtcNow();
            var id = form["id"].ToString();
            var back = store.Running(now) is { } running ? Address(running, ended: running.Id == id) : "/";
            store.End(id, now);
            return Results.LocalRedirect(back);
        });

        return app;
    }

    /// <summary>The cooking page both open.</summary>
    /// <param name="cooking">The cooking.</param>
    /// <param name="ended">It ends now: the page goes on alone with the same party.</param>
    public static string Address(CookTogether cooking, bool ended = false)
    {
        ArgumentNullException.ThrowIfNull(cooking);
        return CookingAddress.For(cooking.RecipeId, cooking.Original ? "1" : null, cooking.Version, 0, (EndedParam, ended ? cooking.Id : null));
    }

    /// <summary>
    /// Whose phone asks, as a position in <see cref="CookTogether.People"/>: the person picked on it,
    /// else the one signed in; null when neither cooks along.
    /// </summary>
    public static int? Me(HttpContext? ctx, CookTogether cooking)
    {
        ArgumentNullException.ThrowIfNull(cooking);
        foreach (var person in (string?[])[ctx?.Request.Cookies[MeCookie], SignedIn.PersonId(ctx)])
        {
            if (cooking.People.Index().FirstOrDefault(p => p.Item == person) is { Item: not null } found)
            {
                return found.Index;
            }
        }

        return null;
    }

    /// <summary>
    /// The people who can cook together: the household's own, in display order (guests of a meal
    /// have no phone in this app).
    /// </summary>
    public static IReadOnlyList<PersonProfile> Cooks(IEnumerable<PersonProfile> people)
    {
        ArgumentNullException.ThrowIfNull(people);
        return [.. people.Where(p => p.Guest is null)];
    }

    /// <summary>Two different people of the household, or null; the same one picked twice gets the next one beside them.</summary>
    internal static IReadOnlyList<string>? Pair(string? stove, string? beside, IEnumerable<PersonProfile> people)
    {
        var ids = Cooks(people).Select(p => p.Id).ToList();
        return ids.Count < 2 || stove is null || !ids.Contains(stove)
            ? null
            : [stove, ids.Find(id => id == beside && id != stove) ?? ids.First(id => id != stove)];
    }

    /// <summary>The division as the page sends it, one digit per screen ("0110"), or null when it is none.</summary>
    internal static IReadOnlyList<int>? ParseOwners(string? digits) =>
        digits is { Length: >= CookDivision.MinScreens and <= MaxScreens } && digits.All(c => c is '0' or '1') ? [.. digits.Select(c => c - '0')] : null;

    /// <summary>
    /// The screens the cook had done before the other person joined, never all of them. The page sends
    /// the recipe's step of each screen, because the cook goes on while it is open.
    /// </summary>
    private static IReadOnlyList<int> Before(int screens, CookNow? cook, string? steps) =>
        cook is null ? [] : [.. Enumerable.Range(1, Math.Min(screens - 1, (steps ?? "").Split(',').Count(s => Number(s) is > 0 and var step && step < cook.Place.Step)))];

    /// <summary>More screens than any recipe has.</summary>
    private const int MaxScreens = 500;

    private static int Number(string? value) =>
        int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : -1;
}
