using DAOlicious.Data;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DAOlicious.Web.Import;

/// <summary>What the round button beside the tabs says about the household's imports.</summary>
public enum ImportActivityState
{
    /// <summary>Nothing runs and nothing waits to be looked at.</summary>
    None = 0,

    /// <summary>A recipe is being added.</summary>
    Adding = 1,

    /// <summary>A recipe was read and waits to be checked.</summary>
    Check = 2,

    /// <summary>An import failed and nobody has looked at it yet.</summary>
    Failed = 3,
}

/// <summary>The state of a job for the page that waits for it (<c>js/import-activity.js</c>).</summary>
/// <param name="Stage">Changes whenever the page has something new to show.</param>
/// <param name="Done">The job has ended.</param>
/// <param name="Verdict">How the added recipe fits today's party; null while unknown.</param>
public sealed record ImportStage(string Stage, bool Done, CheckedRecipe? Verdict = null);

/// <summary>
/// The household's background imports, most urgent first: one still running, then one that failed or
/// waits to be checked. The round button shows it on every page (<c>ScanButton.razor</c>) and leads to
/// the job's status page; when a job ends, <c>ImportEnded.razor</c> says so once on each device that showed it.
/// </summary>
/// <param name="State">What the button shows.</param>
/// <param name="Job">The import it is about.</param>
public sealed record ImportActivity(ImportActivityState State, ImportJob? Job)
{
    /// <summary>Where the script asks while something runs.</summary>
    public const string Path = "/import/activity";

    private const string Cookie = "dao-adding";
    private const int Looked = 50;
    private const int Remembered = 5;

    /// <summary>The status page of a job.</summary>
    public static string StatusHref(Guid job) => $"/import/status/{job}";

    /// <summary>What <paramref name="household"/>'s imports are doing.</summary>
    public static ImportActivity Of(IImportJobScheduler jobs, DraftStore drafts, string household)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        var mine = Mine(jobs, household);
        if (mine.Find(static j => !j.IsFinished) is { } running)
        {
            return new ImportActivity(ImportActivityState.Adding, running);
        }

        // An added recipe needs nothing more: it is in the list, and the message said so.
        var waiting = mine.Find(j => !j.Seen && (j.State == ImportJobState.Failed || j.Kind == ImportJobKind.ExtractDraft) && !IsSettled(j, jobs, drafts));
        return waiting is null ? new ImportActivity(ImportActivityState.None, null)
            : new ImportActivity(waiting.State == ImportJobState.Failed ? ImportActivityState.Failed : ImportActivityState.Check, waiting);
    }

    /// <summary>
    /// The import that has ended since this device last showed it running, once; null = none.
    /// The device remembers what it showed in a cookie, so in a household with several phones each
    /// one that was waiting is told. The cookie also keeps pages stored by the service worker from
    /// showing an old button (<see cref="Pwa.DeviceLook"/>).
    /// </summary>
    public static ImportJob? TakeEnded(IImportJobScheduler jobs, HttpContext ctx)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(ctx);
        var drafts = ctx.RequestServices.GetRequiredService<DraftStore>();
        var shown = Shown(ctx);
        // Not Seen: that is the household's, and whoever looked first must not take the message from the others.
        var waiting = Mine(jobs, ctx.RequestServices.CurrentHousehold().Id)
            .FindAll(j => !j.IsFinished || (shown.Contains(Key(j)) && !IsSettled(j, jobs, drafts)));
        var ended = waiting.Find(static j => j.IsFinished);

        // Others that ended meanwhile wait for the next page: one message at a time.
        Remember(ctx, waiting.Where(j => j != ended).Take(Remembered).Select(Key));
        return ended;
    }

    /// <summary>The person looks at how <paramref name="job"/> ended: this device needs no message, the button no mark.</summary>
    public static void See(IImportJobScheduler jobs, Guid job, HttpContext? ctx)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        jobs.MarkSeen(job);
        if (ctx is { Response.HasStarted: false })
        {
            Remember(ctx, Shown(ctx).Where(key => key != job.ToString("N")));
        }
    }

    /// <summary>A read draft that was saved or discarded meanwhile, on whichever device: nothing is left to check.</summary>
    private static bool IsSettled(ImportJob job, IImportJobScheduler jobs, DraftStore drafts) =>
        job is { State: ImportJobState.Succeeded, Kind: ImportJobKind.ExtractDraft, DraftId: { } draft }
        && (drafts.IsSaved(draft) || jobs.IsSaving(draft) || drafts.Read(draft) is null);

    /// <summary>What the device shows as running; what this answer has already changed comes before what it sent.</summary>
    private static string[] Shown(HttpContext ctx) =>
        (ctx.Items[Cookie] as string ?? ctx.Request.Cookies[Cookie] ?? string.Empty).Split('.', StringSplitOptions.RemoveEmptyEntries);

    private static void Remember(HttpContext ctx, IEnumerable<string> keys)
    {
        var after = string.Join('.', keys);
        if (string.Equals(after, string.Join('.', Shown(ctx)), StringComparison.Ordinal))
        {
            return;
        }

        ctx.Items[Cookie] = after;
        Security.PreferenceCookie.Append(ctx, Cookie, after, after.Length == 0 ? TimeSpan.Zero : TimeSpan.FromDays(1));
    }

    private static string Key(ImportJob job) => job.Id.ToString("N");

    /// <summary>Only what a person started: restoring a backup queues one job per missing recipe.</summary>
    private static List<ImportJob> Mine(IImportJobScheduler jobs, string household) =>
        [.. jobs.Recent(Looked).Where(j => j.IsBackgroundImport && j.IsFor(household))];

    /// <summary>The person opened the draft a job read, by whichever way: nothing to tell any more.</summary>
    public static void SeeDraft(IImportJobScheduler jobs, string draftId, HttpContext? ctx)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        foreach (var job in jobs.Recent(Looked).Where(j => j.Kind == ImportJobKind.ExtractDraft && string.Equals(j.DraftId, draftId, StringComparison.Ordinal)))
        {
            See(jobs, job.Id, ctx);
        }
    }

    /// <summary>What a page waiting for <paramref name="job"/> compares.</summary>
    public static ImportStage StageOf(ImportJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        var known = job.Sketch is { } sketch ? (sketch.Title is null ? 0 : 1) + (sketch.Image is null ? 0 : 2) + (sketch.Ingredients is null ? 0 : 4) : 0;
        return new ImportStage($"{job.State}-{known}", job.IsFinished);
    }
}

/// <summary>The questions the pages ask while an import runs.</summary>
public static class ImportActivityEndpoints
{
    /// <summary>Maps the routes.</summary>
    public static IEndpointRouteBuilder MapImportActivity(this IEndpointRouteBuilder app)
    {
        // The button as it is now and, once, the message that an import has ended.
        _ = app.MapGet(ImportActivity.Path, static (HttpContext ctx) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            return new RazorComponentResult<ImportNow>();
        });
        _ = app.MapGet(ImportActivity.Path + "/{id:guid}", static Results<JsonHttpResult<ImportStage>, NotFound> (Guid id, HttpContext ctx, IImportJobScheduler jobs, IRecipeQuery recipes, AudienceResolver audiences, Texts t) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            return jobs.Find(id) is { } job && job.IsFor(ctx.RequestServices.CurrentHousehold().Id)
                ? TypedResults.Json(ImportActivity.StageOf(job) with { Verdict = VerdictOf(job, recipes, audiences.Resolve(ctx), t) })
                : TypedResults.NotFound();
        });
        // What was read, for a page that missed it because the job ended first; its own page leads on to the recipe by then.
        _ = app.MapGet(ImportActivity.Path + "/{id:guid}/forming", static Results<RazorComponentResult<RecipeForming>, NoContent> (Guid id, HttpContext ctx, IImportJobScheduler jobs, Texts t) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            return jobs.Find(id) is { Sketch: { } sketch } job && job.IsFor(ctx.RequestServices.CurrentHousehold().Id)
                ? new RazorComponentResult<RecipeForming>(new { Sketch = sketch, Fallback = t["Import.Title"], State = t["Import.Activity.Adding"] })
                : TypedResults.NoContent();
        });
        return app;
    }

    private static CheckedRecipe? VerdictOf(ImportJob job, IRecipeQuery recipes, ActiveAudience audience, Texts t) =>
        job is { State: ImportJobState.Succeeded, RecipeId: { } id } && recipes.GetById(id)?.EvaluatedFor(audience.Settings) is { } recipe
            ? CheckedRecipe.Of(recipe, t)
            : null;
}
