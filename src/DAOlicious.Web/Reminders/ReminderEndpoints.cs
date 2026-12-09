using DAOlicious.Data;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Reminders;

/// <summary>
/// The daily reminder's routes (docs/plans/reminders.md, ADR 0049): the settings page's form
/// (switch, hour, kinds; sent by <c>js/reminders.js</c> together with the device's push
/// subscription, antiforgery-validated like every form post) and the wake-up
/// <c>POST /ops/erinnerungen</c> behind the machine's site password.
/// </summary>
public static class ReminderEndpoints
{
    /// <summary>The settings page.</summary>
    public const string PagePath = "/profile/erinnerungen";

    /// <summary>Saves the device's reminder (on with hour and kinds, or off).</summary>
    public const string SavePath = "/erinnerungen";

    /// <summary>The scheduled wake-up.</summary>
    public const string RunPath = "/ops/erinnerungen";

    /// <summary>Cookie holding this device's subscription id, so pages know its state without asking the browser.</summary>
    public const string CookieName = "dao-erinnerung";

    /// <summary>Maps the reminder routes.</summary>
    public static IEndpointRouteBuilder MapReminderEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        _ = app.MapPost(SavePath, (IFormCollection form, HttpContext ctx, ReminderStore store, PushKeys keys, TimeProvider time) =>
        {
            if (SignedIn.Account(ctx) is not { ProfileId.Length: > 0 } account)
            {
                return Results.Text("Reminders need a signed-in person.", statusCode: StatusCodes.Status403Forbidden);
            }

            if (!keys.IsConfigured)
            {
                return NotSetUp();
            }

            var current = ctx.Request.Cookies[CookieName];
            if (form["on"] != "true")
            {
                _ = store.Remove(current, account.Id);
                ctx.Response.Cookies.Delete(CookieName);
                return Results.Ok(new { on = false });
            }

            var device = PushEndpoint.From(form["endpoint"], form["p256dh"], form["auth"]);
            if (device is null)
            {
                return Results.Text("No valid push subscription.", statusCode: StatusCodes.Status400BadRequest);
            }

            var hour = int.TryParse(form["hour"], System.Globalization.CultureInfo.InvariantCulture, out var h) ? h : ReminderHours.Default;
            var saved = store.Save(account.Id, device, hour, Kinds(form["kind"]), LanguagePreference.Resolve(ctx).Code, time.GetUtcNow());
            ctx.Response.Cookies.Append(CookieName, saved.Id, new CookieOptions
            {
                HttpOnly = true,
                Secure = ctx.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                IsEssential = true,
                MaxAge = TimeSpan.FromDays(400),
            });
            return Results.Ok(new { on = true });
        });

        _ = app.MapPost(RunPath, async (HttpContext ctx, ReminderRun run, PushKeys keys, ReminderHealth health, TimeProvider time, CancellationToken ct) =>
        {
            if (!keys.IsConfigured)
            {
                return NotSetUp();
            }

            var result = await run.RunAsync(ctx, ct).ConfigureAwait(false);
            health.Record(time.GetUtcNow(), result);
            return Results.Ok(result);
        }).DisableAntiforgery();

        return app;
    }

    /// <summary>503 with a body, so the status code pages do not re-run the request as a page.</summary>
    private static IResult NotSetUp() => Results.Text("Reminders are not set up (no VAPID key).", statusCode: StatusCodes.Status503ServiceUnavailable);

    /// <summary>The kinds ticked on the form; unknown values are left out, none means none.</summary>
    public static IReadOnlyList<ReminderKind> Kinds(IEnumerable<string?> values) =>
        [.. values.Select(v => Enum.TryParse<ReminderKind>(v, ignoreCase: true, out var k) && Enum.IsDefined(k) ? k : (ReminderKind?)null)
            .OfType<ReminderKind>()
            .Distinct()];

    /// <summary>This device's subscription for the signed-in account, or null.</summary>
    public static ReminderSubscription? OfDevice(HttpContext? ctx, ReminderStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        return SignedIn.Account(ctx) is { } account ? store.Find(ctx!.Request.Cookies[CookieName], account.Id) : null;
    }
}

/// <summary>The last wake-up, for <c>/ops/status</c>: if the workflow stops, the ops check sees it.</summary>
public sealed class ReminderHealth
{
    private Last? _last;

    /// <summary>Remembers a wake-up.</summary>
    public void Record(DateTimeOffset at, ReminderRunResult result) => Volatile.Write(ref _last, new Last(at, result));

    /// <summary>When the last wake-up ran (since the app started), or null.</summary>
    public DateTimeOffset? LastRunAt => Volatile.Read(ref _last)?.At;

    /// <summary>What it did, or null.</summary>
    public ReminderRunResult? LastResult => Volatile.Read(ref _last)?.Result;

    private sealed record Last(DateTimeOffset At, ReminderRunResult Result);
}
