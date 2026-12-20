using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DAOlicious.Web.Operations;

/// <summary>
/// Machine-readable operations endpoints for the scheduled ops check and the deploy
/// smoke test (<c>ops.yml</c> in the private DAOlicious-data repo, <c>deploy.yml</c>). Behind the site
/// password like every page except <c>/healthz</c>. Read-only on the recipe DB.
/// </summary>
public static class OpsEndpoints
{
    /// <summary>Maps <c>/ops/status</c> and <c>/ops/backup</c>.</summary>
    public static IEndpointRouteBuilder MapOpsEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // The paths come from the startup configuration and are resolved once here, not as a
        // handler parameter: code scanning treats every handler parameter as request input.
        var paths = app.ServiceProvider.GetRequiredService<OpsPaths>();
        _ = app.MapGet("/ops/status", async (
            ErrorJournal journal, RequestTimings timings, HealthCheckService health, TimeProvider time,
            Household.HouseholdRegistry households, Household.SignUpLimits limits, Reminders.PushKeys pushKeys,
            Reminders.ReminderHealth reminders, UsageCounters usage, EndpointDataSource endpoints, CancellationToken ct) =>
        {
            var now = time.GetUtcNow();
            var report = await health.CheckHealthAsync(ct).ConfigureAwait(false);
            var week = journal.Since(now.AddDays(-7));
            int Count(TimeSpan window)
            {
                return week.Count(e => e.Time >= now - window);
            }

            var disk = DiskOf(paths.DataDir);
            var further = households.Index?.All() ?? [];
            var capacity = new CapacityCheck(further.Count, limits.Households, disk?.AvailableFreeSpace, disk?.TotalSize);
            return Results.Ok(new
            {
                version = paths.Version,
                startedAt = paths.StartedAt,
                now,
                health = report.Status.ToString(),
                healthDetail = string.Join("; ", report.Entries.Select(e => $"{e.Key}: {e.Value.Description}")),
                errors = new
                {
                    lastHour = Count(TimeSpan.FromHours(1)),
                    last6Hours = Count(TimeSpan.FromHours(6)),
                    last24Hours = Count(TimeSpan.FromDays(1)),
                    last7Days = week.Count,
                },
                recentErrors = week.Take(20),
                // Server time of the last page requests per area, slowest first (RequestTimings).
                timings = new { lastRequestAt = timings.LastRequestAt, areas = timings.Areas(), slow = timings.Slow() },
                // Uses per route and month, no ids (UsageCounters); neverUsed = routes no kept month counted.
                usage = new { months = usage.Months(), neverUsed = usage.NeverUsed(UsageCounting.Known(endpoints)) },
                disk = disk is null ? null : new { freeBytes = disk.AvailableFreeSpace, totalBytes = disk.TotalSize },
                // Further households against the sign-up limit and the volume's use:
                // ids and sizes only, the largest first, never names or content.
                households = new
                {
                    count = further.Count,
                    limit = limits.Households,
                    accountsPerHousehold = limits.AccountsPerHousehold,
                    largest = further
                        .Select(e => new { id = e.Id, createdAt = e.CreatedAt, bytes = FolderSize.Of(households.Index!.DirectoryOf(e)) })
                        .OrderByDescending(h => h.bytes)
                        .Take(5),
                },
                capacity = new
                {
                    householdPercent = capacity.HouseholdPercent,
                    diskUsedPercent = capacity.DiskUsedPercent,
                    tight = capacity.Tight,
                },
                // The daily reminder's wake-ups (ADR 0049): if the workflow stops, lastRunAt falls behind.
                reminders = new { configured = pushKeys.IsConfigured, malformedKey = pushKeys.IsMalformed, lastRunAt = reminders.LastRunAt, last = reminders.LastResult },
                // Schema version stamped by the ingest vs. the newest one this app reads (docs/data-contract.md).
                schema = new { db = Data.RecipeDbSchema.ReadVersion(paths.DbPath), app = Data.RecipeDbSchema.KnownVersion },
                // Recipe lines no rating list knows, counted by the ingest (features/unknown-lines.md stage 1b):
                // canonical names and counts only; null until the first import or re-rate wrote it.
                knowledgeCoverage = Data.KnowledgeCoverage.Read(paths.DbPath),
            });
        });

        // Backup bundle (?images=1 includes the recipe images), built in a temp file so a failure returns 500 instead of a cut download.
        _ = app.MapGet("/ops/backup", (HttpContext ctx, TimeProvider time, Household.HouseholdRegistry households, string? images) =>
        {
            var file = Path.Combine(Path.GetTempPath(), $"dao-backup-{Guid.NewGuid():N}.tar.gz");
            long recipes;
            using (var output = File.Create(file))
            {
                recipes = BackupArchive.Write(paths, households.Kept.Select(HouseholdFiles.Of), images is "1" or "true", output);
            }

            ctx.Response.Headers["X-Recipe-Count"] = recipes.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var stream = new FileStream(
                file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920, FileOptions.DeleteOnClose);
            var name = $"daolicious-backup-{time.GetUtcNow():yyyyMMdd-HHmm}.tar.gz";
            return Results.File(stream, "application/gzip", name);
        });

        return app;
    }

    /// <summary>The mounted drive holding <paramref name="dir"/> (longest matching mount point).</summary>
    private static DriveInfo? DiskOf(string dir)
    {
        try
        {
            return DriveInfo.GetDrives()
                .Where(d => d.IsReady && dir.StartsWith(d.RootDirectory.FullName, StringComparison.Ordinal))
                .MaxBy(d => d.RootDirectory.FullName.Length);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
