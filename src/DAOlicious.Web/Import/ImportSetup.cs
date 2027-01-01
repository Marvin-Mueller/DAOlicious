using DAOlicious.Web.Household;
using DAOlicious.Web.Reminders;

namespace DAOlicious.Web.Import;

/// <summary>
/// Registers the on-demand import (delegates to the Python ingest), its background queue and
/// the re-rating after an update.
/// </summary>
public static class ImportSetup
{
    /// <summary>Adds importer, draft reading, the job queue with its worker and the start-up re-rating.</summary>
    /// <param name="services">The app's services.</param>
    /// <param name="configuration">The app's configuration (<c>Daolicious:Ingest</c>, the Claude key).</param>
    /// <param name="dbConfigPath">The recipe DB as configured, so the importer writes the DB the app reads.</param>
    /// <param name="zone">The household's time zone: the nightly search follows its clock.</param>
    public static IServiceCollection AddImports(this IServiceCollection services, IConfiguration configuration, string dbConfigPath, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _ = services
            .Configure<RecipeImportOptions>(opts =>
            {
                opts.DbPath = dbConfigPath;
                configuration.GetSection("Daolicious:Ingest").Bind(opts);
            })
            .AddSingleton<WarmReader>()
            .AddScoped<IRecipeImporter, PythonRecipeImporter>()
            .AddScoped<ILinkPreview, PythonLinkPreview>();

        // Without a Claude key the app hides the draft sources (photos, PDFs, text and posts).
        // DAOLICIOUS_LLM_FIXTURE: a fixed answer for end-to-end tests (scripts/e2e.sh), no request leaves.
        _ = services.AddSingleton(new DraftReading(
            !string.IsNullOrWhiteSpace(configuration["ANTHROPIC_API_KEY"])
            || !string.IsNullOrWhiteSpace(configuration["DAOLICIOUS_LLM_FIXTURE"])));
        _ = services.AddSingleton(SpeechFiles.In(configuration["Daolicious:SpeechPath"]));
        // Daily cap of the iPhone image Shortcut's drafts per share key (ADR 0081).
        _ = services.AddSingleton<ShareImageQuota>();

        // Imports run in the background, one at a time: pages and the API only
        // enqueue a job and show its progress instead of blocking the request.
        _ = services.AddSingleton(TimeProvider.System);
        // Jobs import for the household of the request that started them (ADR 0036).
        // A background import reports back to the device that started it, if it has reminders on.
        _ = services.AddSingleton(sp => new ImportJobScheduler(
            sp.GetRequiredService<TimeProvider>(),
            () => sp.GetService<IHttpContextAccessor>()?.HttpContext is not null ? sp.CurrentHousehold().Id : null,
            () => sp.GetService<IHttpContextAccessor>()?.HttpContext is { } ctx
                && ctx.Request.Cookies[ReminderEndpoints.CookieName] is { Length: > 0 } subscription
                    ? new PushTarget(subscription, $"{ctx.Request.Scheme}://{ctx.Request.Host}")
                    : null));
        _ = services.AddSingleton<IImportJobScheduler>(sp => sp.GetRequiredService<ImportJobScheduler>());
        _ = services.AddHostedService<ImportJobWorker>();
        // After an update: re-rate recipes rated with older rules (from stored lines, no fetching).
        _ = services.AddHostedService<ReevaluateOnStartup>();
        _ = services.AddHostedService<DraftCleanup>();
        _ = services.AddSingleton<PrivatePortals>();
        _ = services.AddHostedService(sp => ActivatorUtilities.CreateInstance<DiscoverNightly>(sp, zone));
        return services;
    }
}
