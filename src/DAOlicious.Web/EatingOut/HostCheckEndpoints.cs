using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// What a host can do without sign-in (docs/features/host-guide.md, ADR 0092): have a plan checked, and
/// give a checked recipe to the household. Everything is counted per link.
/// </summary>
internal static class HostCheckEndpoints
{
    /// <summary>One PDF as large as elsewhere, or six photos, which js/app.js has made small.</summary>
    private const long MaxRequestBytes = DraftEndpoints.MaxFileBytes + (10 * 1024 * 1024);

    /// <summary>Where the host's form and photos go.</summary>
    public static string CheckPath(string token) => $"{HostGuideEndpoints.PageUrl(token)}/check";

    /// <summary>Where the host gives the recipe to the household.</summary>
    public static string SharePath(string token) => $"{HostGuideEndpoints.PageUrl(token)}/share";

    /// <summary>Maps the open posts.</summary>
    public static IEndpointRouteBuilder MapHostCheckEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost($"{HostGuideEndpoints.GuidePath}/{{token}}/check", static (string token, IFormCollection form, HttpContext ctx, IImportJobScheduler jobs) =>
            ForLinkAsync(token, ctx, (household, link) => CheckAsync(token, HostPlan.Of(form["text"], form.Files), form.Files, household, link, ctx, jobs)))
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes)).AllowAnonymous();

        _ = app.MapPost($"{HostGuideEndpoints.GuidePath}/{{token}}/share", static (string token, IFormCollection form, HttpContext ctx, IImportJobScheduler jobs) =>
            ForLinkAsync(token, ctx, (household, _) => Task.FromResult(Share(token, form[HostGuideEndpoints.ListParam], household, jobs)))).AllowAnonymous();
        return app;
    }

    /// <summary>Runs <paramref name="act"/> for the household behind the link and goes where it says.</summary>
    private static async Task<IResult> ForLinkAsync(string token, HttpContext ctx, Func<HouseholdStores, HostGuideLink, Task<string>> act)
    {
        GuestEndpoints.NoTrace(ctx);
        var services = ctx.RequestServices;
        var throttle = services.GetRequiredService<LoginThrottle>();
        var client = LoginThrottle.ClientKey(ctx);
        if (throttle.RetryAfterSeconds(client) is not null)
        {
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        }

        if (services.GetRequiredService<HouseholdRegistry>().OwnerOfHostLink(token, services.GetRequiredService<AudienceResolver>().Today()) is not var (household, link))
        {
            throttle.RecordFailure(client);
            return Results.LocalRedirect(HostGuideEndpoints.PageUrl(token));
        }

        // The job and its folder belong to the household behind the link, also for a visitor signed in to another one.
        HouseholdRegistry.Pin(ctx, household);
        return Results.LocalRedirect(await act(household, link).ConfigureAwait(false));
    }

    private static async Task<string> CheckAsync(
        string token, HostPlan plan, IFormFileCollection files, HouseholdStores household, HostGuideLink link, HttpContext ctx, IImportJobScheduler jobs)
    {
        // The refused text stays in the field to be shortened. It counts like a list, so nobody can fill the disk with it.
        async Task<string> ProblemAsync(string why)
        {
            var problem = (HostGuideEndpoints.ProblemParam, why);
            return plan.Kind != HostPlanKind.Photos && plan.Text.Length <= DraftEndpoints.MaxTextChars + 1 && household.HostGuides.TakeCheck(link.Id)
                ? HostGuideEndpoints.CheckUrl(token, problem,
                    (HostGuideEndpoints.KeptParam, await household.Drafts.CreateHostListAsync(plan.Text, ctx.RequestAborted).ConfigureAwait(false)))
                : HostGuideEndpoints.CheckUrl(token, problem);
        }

        var isName = plan.Kind == HostPlanKind.Name;
        if (plan.Kind == HostPlanKind.Empty)
        {
            return HostGuideEndpoints.CheckUrl(token);
        }

        if (isName && (!HostCheck.IsSingleWord(plan.Text) || IsKnown(plan.Text, ctx, HostGuide.PeopleOf(link, household.People) ?? [])))
        {
            return HostGuideEndpoints.CheckUrl(token, (HostGuideEndpoints.NameParam, plan.Text));
        }

        var canRead = ctx.RequestServices.GetRequiredService<DraftReading>().Enabled;
        var uploads = files.Where(static f => f.Length > 0).ToList();
        var refused = plan.Kind switch
        {
            HostPlanKind.Link when DraftEndpoints.IsSocial(plan.Link) => canRead ? null : HostGuideEndpoints.NoReading,
            HostPlanKind.Link => RecipeImportHelper.ValidateRecipeAddress(plan.Link) is null ? null : HostGuideEndpoints.BadLink,
            HostPlanKind.Whole when !canRead && !HostCheck.IsTooLong(plan.Text) => HostGuideEndpoints.WithSteps,
            HostPlanKind.Whole => canRead && plan.Text.Length <= DraftEndpoints.MaxTextChars ? null : HostGuideEndpoints.TooLong,
            HostPlanKind.Photos when !canRead => HostGuideEndpoints.NoReading,
            HostPlanKind.Photos => DraftEndpoints.Check(uploads, text: null, link: null, new DraftReading(true)),
            HostPlanKind.Empty or HostPlanKind.Name or HostPlanKind.List => null,
            _ => null,
        };
        if (refused is not null)
        {
            return await ProblemAsync(refused).ConfigureAwait(false);
        }

        if (plan.Kind is HostPlanKind.Name or HostPlanKind.List)
        {
            if (!household.HostGuides.TakeCheck(link.Id))
            {
                return await ProblemAsync(HostGuideEndpoints.UsedUp).ConfigureAwait(false);
            }
        }
        // A used-up link must not use up the household's day, nor the day the link.
        else if (link.Readings >= HostGuideStore.MaxReadings || !household.Drafts.CountHostReading() || !household.HostGuides.TakeReading(link.Id))
        {
            return await ProblemAsync(HostGuideEndpoints.ReadingUsedUp).ConfigureAwait(false);
        }

        var draft = await CreateAsync(plan, uploads, household.Drafts, ctx.RequestAborted).ConfigureAwait(false);
        var list = (HostGuideEndpoints.ListParam, jobs.EnqueueHostList(draft).Id.ToString("N"));
        return isName ? HostGuideEndpoints.CheckUrl(token, (HostGuideEndpoints.NameParam, plan.Text), list) : HostGuideEndpoints.CheckUrl(token, list);
    }

    private static async Task<string> CreateAsync(HostPlan plan, List<IFormFile> uploads, DraftStore drafts, CancellationToken ct)
    {
        var files = plan.Kind == HostPlanKind.Photos
            ? uploads.ConvertAll(static f => new DraftFile(f.FileName, f.ContentType, f.OpenReadStream()))
            : [];
        try
        {
            return await drafts.CreateHostPlanAsync(
                files, plan.Kind is HostPlanKind.Link or HostPlanKind.Photos ? null : plan.Text, plan.Link, plan.Kind == HostPlanKind.Whole, ct).ConfigureAwait(false);
        }
        finally
        {
            foreach (var file in files)
            {
                await file.Content.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// A web page is imported like any link. What was read from a photo or text waits for the household to
    /// check it: a misread line could hide an allergen.
    /// </summary>
    private static string Share(string token, string? list, HouseholdStores household, IImportJobScheduler jobs)
    {
        if (HostListJob(jobs, list, household) is not { DraftId: { } checkedId } job)
        {
            return HostGuideEndpoints.CheckUrl(token);
        }

        var recipe = household.Drafts.HostRecipeOf(checkedId);
        if (household.Drafts.ShareHostRecipe(checkedId, out var draft))
        {
            _ = jobs.RunInBackground(draft is null ? jobs.EnqueueRecipe(recipe!.Link!) : jobs.EnqueueExtractDraft(draft));
        }

        return HostGuideEndpoints.CheckUrl(token, (HostGuideEndpoints.ListParam, job.Id.ToString("N")));
    }

    /// <summary>The household's job behind the page's address, or null.</summary>
    public static ImportJob? HostListJob(IImportJobScheduler jobs, string? list, HouseholdStores household) =>
        Guid.TryParse(list, out var id) && jobs.Find(id) is { Kind: ImportJobKind.HostList } job && job.IsFor(household.Id) ? job : null;

    private static bool IsKnown(string name, HttpContext ctx, IReadOnlyList<PersonProfile> people) =>
        HostCheck.ForName(name, ctx.RequestServices, HostCheck.TableOf(people, ctx.RequestServices, Texts.For(LanguagePreference.Resolve(ctx)))).Count > 0;
}
