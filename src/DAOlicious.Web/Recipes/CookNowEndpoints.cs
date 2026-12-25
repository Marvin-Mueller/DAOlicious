using System.Globalization;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Security;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Going on with a cooking on another device (docs/features/cooking-on-another-device.md). The
/// cooking page says where the cook is (js/cook-move.js); the offer on another device is a plain
/// form post that takes it over.
/// </summary>
public static class CookNowEndpoints
{
    /// <summary>GET: what is being cooked. POST: where this device's cook is.</summary>
    public const string Path = "/cook-now";

    /// <summary>Goes on here.</summary>
    public const string TakePath = Path + "/take";

    /// <summary>Done on the device that has it.</summary>
    public const string EndPath = Path + "/end";

    /// <summary>Cookie that tells the household's devices apart; set with the first cooking.</summary>
    public const string DeviceCookie = "dao-device";

    /// <summary>More than anybody has on the go; a longer list is cut.</summary>
    private const int MaxTimers = 20;

    private const int MaxChecks = 200;

    private const int MaxText = 200;

    /// <summary>The longest a timer can be set to is four hours; a day leaves room for a wrong clock.</summary>
    private static readonly TimeSpan FarthestTimer = TimeSpan.FromDays(1);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>What a device needs to know about a cooking.</summary>
    /// <param name="Id">The cooking.</param>
    /// <param name="RecipeId">The recipe.</param>
    /// <param name="Here">The asking device has it.</param>
    /// <param name="Held">The device that has it also has its timers.</param>
    /// <param name="Place">Where the cook is.</param>
    internal sealed record State(string Id, string RecipeId, bool Here, bool Held, CookPlace Place)
    {
        /// <summary>The state as <paramref name="device"/> sees it.</summary>
        public static State Of(CookNow cooking, string? device) =>
            new(cooking.Id, cooking.RecipeId, cooking.Device == device, cooking.Held, cooking.Place);
    }

    /// <summary>Maps the routes; called from <see cref="RecipeSetup.MapRecipeArea"/>.</summary>
    public static IEndpointRouteBuilder MapCookNow(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet(Path, (HttpContext ctx, CookNowStore store, TimeProvider time) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            return Results.Json(store.Running(time.GetUtcNow()).Select(c => State.Of(c, DeviceOf(ctx))));
        });

        _ = app.MapPost(Path, (IFormCollection form, HttpContext ctx, CookNowStore store, AudienceResolver audiences, IRecipeQuery recipes, TimeProvider time) =>
        {
            var now = time.GetUtcNow();
            var recipeId = form["recipeId"].ToString();
            var place = new CookPlace(Number(form["screen"]), Number(form["step"]), Timers(form["timers"], recipeId, now), Checks(form["checks"]));
            var device = DeviceOf(ctx);
            // With an id it goes on; a late word of a cooking that is over must not begin it again.
            if (form["id"].ToString() is { Length: > 0 } id)
            {
                return device is not null && store.Keep(id, device, place, now) is { } kept
                    ? Results.Json(State.Of(kept, device))
                    : Results.StatusCode(StatusCodes.Status410Gone);
            }

            if (recipes.GetById(recipeId) is null)
            {
                return Results.NotFound();
            }

            device ??= NewDevice(ctx);
            var audience = audiences.Resolve(ctx);
            var started = store.Start(new CookNow(Guid.NewGuid().ToString("N"), recipeId, form["original"].ToString() == "1", RecipeVersion.Normalize(form["version"]),
                audience.Key, audience.Guests, SignedIn.PersonId(ctx), device, Kind(form["kind"]), true, [], place, now), now);
            return Results.Json(State.Of(started, device));
        });

        _ = app.MapPost(TakePath, (IFormCollection form, HttpContext ctx, CookNowStore store, AudienceResolver audiences, TimeProvider time) =>
        {
            var device = DeviceOf(ctx) ?? NewDevice(ctx);
            if (store.Take(form["id"].ToString(), device, Kind(form["kind"]), SignedIn.PersonId(ctx), time.GetUtcNow()) is not { } cooking)
            {
                return Results.LocalRedirect("/");
            }

            // The same people eat, so the same substitutes and amounts show here.
            ProfileEndpoints.Remember(ctx, audiences, cooking.Party);
            ProfileEndpoints.RememberGuests(ctx, audiences, cooking.Guests);
            return Results.LocalRedirect(Address(cooking));
        });

        _ = app.MapPost(EndPath, (IFormCollection form, HttpContext ctx, CookNowStore store, TimeProvider time) =>
        {
            if (DeviceOf(ctx) is { } device)
            {
                store.End(form["id"].ToString(), device, time.GetUtcNow());
            }

            return Results.NoContent();
        });

        return app;
    }

    /// <summary>The device that asks, or null when it has not cooked yet.</summary>
    public static string? DeviceOf(HttpContext? ctx) => ctx?.Request.Cookies[DeviceCookie] is { Length: 32 } id ? id : null;

    /// <summary>The cooking page at the cook's step.</summary>
    public static string Address(CookNow cooking)
    {
        ArgumentNullException.ThrowIfNull(cooking);
        return CookingAddress.For(cooking.RecipeId, cooking.Original ? "1" : null, cooking.Version, cooking.Place.Screen);
    }

    private static string NewDevice(HttpContext ctx)
    {
        var id = Guid.NewGuid().ToString("N");
        PreferenceCookie.Append(ctx, DeviceCookie, id);
        return id;
    }

    /// <summary>The recipe's own timers. Their addresses open from a notification, so only the recipe's pages count.</summary>
    internal static IReadOnlyList<CookTimer> Timers(string? json, string recipeId, DateTimeOffset now)
    {
        var from = $"/recipe/{Uri.EscapeDataString(recipeId)}";
        var latest = (now + FarthestTimer).ToUnixTimeMilliseconds();
        return [.. Read<CookTimer?>(json).OfType<CookTimer>()
            .Where(t => t is { Id.Length: > 0 and <= MaxText, Label.Length: <= MaxText, Url.Length: <= 2 * MaxText, Start: > 0 }
                && t.End >= t.Start && t.End <= latest
                && t.Url.StartsWith(from, StringComparison.Ordinal))
            .Take(MaxTimers)];
    }

    private static IReadOnlyList<string> Checks(string? json) =>
        [.. Read<string?>(json).OfType<string>().Where(c => c.Length <= MaxText).Take(MaxChecks)];

    private static List<T> Read<T>(string? json)
    {
        try
        {
            return string.IsNullOrEmpty(json) ? [] : JsonSerializer.Deserialize<List<T>>(json, Json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static CookDevice Kind(string? value) =>
        Enum.TryParse<CookDevice>(value, ignoreCase: true, out var kind) && Enum.IsDefined(kind) ? kind : CookDevice.Phone;

    private static int Number(string? value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;
}
