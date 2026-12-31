using DAOlicious.Web.Health;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Operations;

/// <summary>
/// Operations: the health check for Fly.io and the post-deploy smoke test, and the error
/// journal on the data volume that the scheduled ops check reads via <c>/ops/status</c>.
/// </summary>
public static class OperationsSetup
{
    /// <summary>Adds health checks, ops paths, error journal, request timings and feedback; JSON log lines outside development.</summary>
    public static WebApplicationBuilder AddOperations(this WebApplicationBuilder builder, DataLocations data)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(data);
        _ = builder.Services.AddHealthChecks()
            .AddCheck("database", new DatabaseHealthCheck(data.DbPath))
            .AddCheck("schema", new SchemaHealthCheck(data.DbPath));

        var opsPaths = new OpsPaths(
            data.DbPath,
            data.ProfilesPath,
            data.GroupsPath,
            Path.Combine(data.DataDir, "recipe-images"),
            builder.Configuration["DAOLICIOUS_VERSION"] is { Length: > 0 } version ? version : "dev",
            DateTimeOffset.UtcNow);
        _ = builder.Services.AddSingleton(opsPaths);
        _ = builder.Services.AddSingleton(new ErrorJournal(opsPaths.ErrorJournalPath, TimeProvider.System));
        _ = builder.Services.AddSingleton<RequestTimings>();
        _ = builder.Services.AddSingleton(new UsageCounters(opsPaths.UsageCountsPath, TimeProvider.System));
        _ = builder.Services.AddSingleton(new WebVitals(opsPaths.WebVitalsPath, TimeProvider.System));
        _ = builder.Services.AddSingleton<MachineWake>();
        _ = builder.Services.AddSingleton(new OutsideChecks(opsPaths.OutsideChecksPath, TimeProvider.System));
        _ = builder.Services.AddSingleton(static sp => new MemoryLows(
            sp.GetRequiredService<OpsPaths>().MemoryPath,
            Import.MemoryGuard.ReadAvailable,
            () => MemoryUse.OfMachine(sp.GetRequiredService<Import.IImportJobScheduler>().Recent(int.MaxValue)
                .FirstOrDefault(static j => j.State == Import.ImportJobState.Running)?.Kind.ToString()),
            TimeProvider.System));
        _ = builder.Services.AddHostedService(static sp => sp.GetRequiredService<MemoryLows>());
        _ = builder.Services.AddSingleton<AppLaunches>();
        _ = builder.Services.AddSingleton(new FeedbackStore(Path.Combine(opsPaths.DataDir, "ops"), TimeProvider.System));
        _ = builder.Services.AddSingleton<ILoggerProvider>(sp => new ErrorJournalLoggerProvider(sp.GetRequiredService<ErrorJournal>()));
        if (!builder.Environment.IsDevelopment())
        {
            _ = builder.Logging.AddJsonConsole(o =>
            {
                o.UseUtcTimestamp = true;
                o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
            });
        }

        return builder;
    }

    /// <summary>
    /// Answers <c>/alive</c> for <c>deploy/watchdog.sh</c>: the process still handles requests. Not
    /// <c>/healthz</c>, whose calls tell <see cref="MachineWake"/> whether the machine slept.
    /// </summary>
    public static IApplicationBuilder UseAliveProbe(this IApplicationBuilder app) =>
        app.Use(static (context, next) => context.Request.Path == "/alive" ? Task.CompletedTask : next(context));

    /// <summary>Maps the machine-readable status, backups, export, restore and feedback.</summary>
    public static WebApplication MapOperationsArea(this WebApplication app)
    {
        _ = app.MapOpsEndpoints();
        _ = app.MapDataExportEndpoints();
        _ = app.MapDataRestoreEndpoints();
        _ = app.MapFeedbackEndpoints();
        return app;
    }
}
