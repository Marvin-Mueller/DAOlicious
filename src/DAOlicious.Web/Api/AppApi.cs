using System.Security.Claims;
using DAOlicious.Data;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Api;

/// <summary>
/// The API of the native app (ADR 0037 points 4 and 5). The app signs in with the
/// household's passkeys and gets a token per device; every other route needs that token as
/// <c>Authorization: Bearer</c>. The routes only read stored data: recipes with the flags the
/// ingest stored (the app rates on the device with the same domain code), people and groups.
/// No import, no scoring, no network on this path (CLAUDE.md, ADR 0001); an unknown product is
/// only queued for the ingest (<see cref="AppApiProducts"/>).
/// </summary>
public static class AppApi
{
    /// <summary>Route prefix of contract version 1.</summary>
    public const string Prefix = AppApiContract.Prefix;

    private const string DeviceItem = "dao-app-device";

    /// <summary>Maps the app API.</summary>
    public static IEndpointRouteBuilder MapAppApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup(Prefix).DisableAntiforgery();
        ((IEndpointConventionBuilder)api).Add(MarkAnswers);

        // Signing in: the same discoverable-passkey options as the web sign-in. The app keeps
        // the cookie of this answer for the next call, which carries the assertion.
        _ = api.MapPost("/sign-in/options", async (SignInManager<Account> signIn) =>
            Results.Content(await signIn.MakePasskeyRequestOptionsAsync(user: null).ConfigureAwait(false), "application/json"))
            .AllowAnonymous();

        _ = api.MapPost("/sign-in", SignInAsync).AllowAnonymous();

        var signedIn = api.MapGroup(string.Empty).AddEndpointFilter(RequireDevice);

        _ = signedIn.MapPost("/sign-out", (HttpContext ctx, AccountStore accounts) =>
        {
            var (account, device) = Device(ctx);
            accounts.RevokeDevice(account.Id, device.Id);
            return Results.NoContent();
        });

        _ = signedIn.MapGet("/me", (HttpContext ctx, ProfileStore people) =>
        {
            var (account, device) = Device(ctx);
            return Results.Ok(new AppMeResponse(AccountInfo(account, people), DeviceInfo(device)));
        });

        // Household stores are taken after the token check (never as handler parameters, which
        // are bound before it), so they are the device account's household.
        _ = signedIn.MapGet("/household", (HttpContext ctx) =>
        {
            var people = ctx.RequestServices.GetRequiredService<ProfileStore>();
            var groups = ctx.RequestServices.GetRequiredService<GroupStore>();
            return Results.Ok(new AppHouseholdResponse(AccountInfo(Device(ctx).Account, people), people.GetAll(), groups.GetAll()));
        });

        _ = signedIn.MapGet("/recipes", (IRecipeQuery query) =>
            Results.Ok(new AppRecipeListResponse([.. query.Query(RecipeFilter.Default with { HideRed = false }).Select(Summary)])));

        // The stored recipe as the ingest wrote it, not rated for anyone: the app rates it for
        // its party with the domain's rule, the same code the server runs.
        _ = signedIn.MapGet("/recipes/{id}", (string id, IRecipeQuery query) =>
            id.Length <= 100 && query.GetById(id) is { } recipe
                ? Results.Ok(recipe)
                : Results.Json(new ErrorResponse("not_found"), statusCode: StatusCodes.Status404NotFound));

        _ = signedIn.MapAppStoredRecipes();

        _ = signedIn.MapAppProducts();

        // Shopping list, week plan, diary and the household's additions to recipes with the outbox sync (18b part 2, 18c-4f).
        _ = signedIn.MapAppShopping().MapAppWeekPlan().MapAppDiary().MapAppRecipeSync().MapAppPhotos();

        return app;
    }

    /// <summary>
    /// Every answer of a matched route names the contract version. Around the whole route instead
    /// of in an endpoint filter: a body the server cannot parse is answered (400) before any
    /// filter runs, and without the header the app would take it for "offline" and send the same
    /// change forever.
    /// </summary>
    private static void MarkAnswers(EndpointBuilder endpoint)
    {
        if (endpoint.RequestDelegate is not { } answer)
        {
            return;
        }

        endpoint.RequestDelegate = context =>
        {
            context.Response.Headers["X-DAO-Api"] = AppApiContract.Version.ToString(System.Globalization.CultureInfo.InvariantCulture);
            context.Response.Headers.CacheControl = "no-store";
            return answer(context);
        };
    }

    private static async Task<IResult> SignInAsync(
        HttpContext ctx,
        AppSignInRequest? request,
        SignInManager<Account> signIn,
        UserManager<Account> users,
        AccountStore accounts,
        ProfileStore people,
        LoginThrottle throttle)
    {
        var client = LoginThrottle.ClientKey(ctx);
        if (VerdictEndpoints.TooManyAttempts(ctx, throttle, client) is { } tooMany)
        {
            return tooMany;
        }

        if (request?.Credential is not { Length: > 0 and <= 16_384 } credential)
        {
            return Results.Json(new ErrorResponse("bad_request"), statusCode: StatusCodes.Status400BadRequest);
        }

        var result = await signIn.PerformPasskeyAssertionAsync(credential).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throttle.RecordFailure(client);
            return Unauthorized();
        }

        // Keeps the passkey's sign count current, like the web sign-in; no cookie is set.
        _ = await users.AddOrUpdatePasskeyAsync(result.User, result.Passkey).ConfigureAwait(false);
        if (accounts.CreateDeviceToken(result.User.Id, request.Device) is not { } created)
        {
            return Unauthorized();
        }

        var (token, device) = created;
        throttle.RecordSuccess(client);
        var account = accounts.Find(result.User.Id) ?? result.User;
        return Results.Ok(new AppSignInResponse(token, DeviceInfo(device), AccountInfo(account, people)));
    }

    /// <summary>Lets a request through only with a valid app token; counts wrong tokens like wrong sign-ins.</summary>
    private static async ValueTask<object?> RequireDevice(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var http = ctx.HttpContext;
        var throttle = http.RequestServices.GetRequiredService<LoginThrottle>();
        var client = LoginThrottle.ClientKey(http);
        if (VerdictEndpoints.TooManyAttempts(http, throttle, client) is { } tooMany)
        {
            return tooMany;
        }

        var header = http.Request.Headers.Authorization.FirstOrDefault();
        var token = header?.StartsWith("Bearer ", StringComparison.Ordinal) == true ? header["Bearer ".Length..].Trim() : null;
        if (http.RequestServices.GetRequiredService<AccountStore>().FindByDeviceToken(token) is not { } found)
        {
            if (!string.IsNullOrEmpty(token))
            {
                throttle.RecordFailure(client);
            }

            return Unauthorized();
        }

        // From here on the request counts as the account's (who added a line, whose diaries are
        // visible) and reads the account's household.
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, found.Account.Id)], "AppDevice"));
        _ = http.RequestServices.GetRequiredService<HouseholdRegistry>().Pin(http, found.Account);
        http.Items[DeviceItem] = found;
        return await next(ctx).ConfigureAwait(false);
    }

    /// <summary>The account and device of a request that passed the token check.</summary>
    internal static (Account Account, AppDevice Device) Device(HttpContext ctx) =>
        ctx.Items[DeviceItem] is ValueTuple<Account, AppDevice> found
            ? found
            : throw new InvalidOperationException("App route without the device filter.");

    private static AppAccountInfo AccountInfo(Account account, ProfileStore people) =>
        new(account.Id, account.Name, AccountEndpoints.KnownPerson(account, people));

    private static AppDeviceInfo DeviceInfo(AppDevice device) => new(device.Id, device.Name, device.CreatedAt);

    private static AppRecipeSummary Summary(RecipeListItem item) =>
        new(item.Id, item.Title, item.Verdict, item.ImagePath, item.TotalTimeMinutes, item.Tags ?? [], item.AddedAt);

    /// <summary>The API's error answer for a request it does not accept.</summary>
    internal static IResult BadRequest() =>
        Results.Json(new ErrorResponse("bad_request"), statusCode: StatusCodes.Status400BadRequest);

    private static IResult Unauthorized() =>
        Results.Json(new ErrorResponse("unauthorized"), statusCode: StatusCodes.Status401Unauthorized);
}
