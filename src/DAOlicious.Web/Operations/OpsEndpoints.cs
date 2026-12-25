using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DAOlicious.Web.Operations;

/// <summary>
/// Machine-readable operations endpoints for the scheduled ops check and the deploy
/// smoke test (<c>ops.yml</c> in the private DAOlicious-data repo, <c>deploy.yml</c>). Behind the site
/// password like every page except <c>/healthz</c>. Read-only on the recipe DB.
/// </summary>
public static class OpsEndpoints
{
    /// <summary>A vitals report is a path and three numbers; anything larger is not one.</summary>
    private const int MaxVitalsBytes = 1024;

    /// <summary>Maps <c>/ops/status</c>, <c>/ops/vitals</c> and <c>/ops/backup</c>.</summary>
    public static IEndpointRouteBuilder MapOpsEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // The paths come from the startup configuration and are resolved once here, not as a
        // handler parameter: code scanning treats every handler parameter as request input.
        var paths = app.ServiceProvider.GetRequiredService<OpsPaths>();
        _ = app.MapGet("/ops/status", async (
            ErrorJournal journal, RequestTimings timings, WebVitals vitals, AppLaunches launches, HealthCheckService health, TimeProvider time,
            Household.HouseholdRegistry households, Household.SignUpLimits limits, Reminders.PushKeys pushKeys,
            Reminders.ReminderHealth reminders, UsageCounters usage, EndpointDataSource endpoints,
            MemoryLows memory, OutsideChecks outside, Import.IImportJobScheduler jobs, CancellationToken ct) =>
        {
            var now = time.GetUtcNow();
            var report = await health.CheckHealthAsync(ct).ConfigureAwait(false);
            var week = journal.Since(now.AddDays(-7));
            int Count(TimeSpan window)
            {
                return week.Count(e => e.Time >= now - window);
            }

            var disk = DiskOf(paths.DataDir);
            var lowest = memory.Lowest();
            var restarts = OutsideChecks.RestartsSince(paths.RestartsPath, now.AddDays(-1));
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
                // What the browser measured per area (LCP, INP, CLS at the 75th percentile, WebVitals);
                // slow = over the good limit with enough views, the ops check's alarm list.
                // coldLcp = loads that had to wait for the machine or were answered from the device's
                // copy because the server took too long, never counted as slow.
                vitals = new
                {
                    limits = new { minViews = WebVitals.MinViews, lcpMs = WebVitals.GoodLcpMs, inpMs = WebVitals.GoodInpMs },
                    areas = vitals.Areas(),
                    slow = vitals.Slow(),
                    // The last openings of the installed app: first byte, first paint, ready (ms).
                    launches = launches.Recent(),
                },
                // low: an import nearly used it up in the last 24 hours, the watch raises its alarm.
                memory = new
                {
                    availableBytes = Import.MemoryGuard.ReadAvailable(),
                    lowestLast24Hours = lowest,
                    warnBelowBytes = MemoryLows.WarnBelowBytes,
                    low = lowest < MemoryLows.WarnBelowBytes,
                    lastLowAt = memory.LastWarningAt(),
                    // Taken back by the host right now; it counts as used although no process holds it.
                    balloonBytes = MemoryUse.ReadBalloon(),
                    // What held the memory at the lowest moment of each hour under the mark.
                    lows = memory.Warnings(),
                },
                // How often the watchdog had to restart a hanging app (deploy/watchdog.sh).
                restarts = new { last24Hours = restarts.Count, lastAt = restarts.Count == 0 ? (DateTimeOffset?)null : restarts[^1] },
                // Whether the scheduled check of the data repo still comes.
                outsideChecks = outside.State(),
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
                // The nightly search for new recipes: whether it reached the portal and what is stored.
                discover = DiscoverStatus.Read(jobs, paths.DbPath),
                // Schema version stamped by the ingest vs. the newest one this app reads (docs/data-contract.md).
                schema = new { db = Data.RecipeDbSchema.ReadVersion(paths.DbPath), app = Data.RecipeDbSchema.KnownVersion },
                // Recipe lines no rating list knows, counted by the ingest (features/unknown-lines.md stage 1b):
                // canonical names and counts only; null until the first import or re-rate wrote it.
                knowledgeCoverage = Data.KnowledgeCoverage.Read(paths.DbPath),
            });
        });

        // One page view's browser measures (js/connection.js), sent once the page is left or hidden,
        // or the start times of the installed app, sent once it is open.
        _ = app.MapPost("/ops/vitals", async (HttpContext ctx, WebVitals vitals, AppLaunches launches, EndpointDataSource endpoints, CancellationToken ct) =>
        {
            // Checked before the body is read, so a large post is never parsed. Errors carry a
            // short body, so the status code pages do not re-execute them as a page.
            if (ctx.Request.ContentLength is null or > MaxVitalsBytes)
            {
                return Results.Text("too large", statusCode: StatusCodes.Status413PayloadTooLarge);
            }

            VitalsReport? report;
            try
            {
                report = await ctx.Request.ReadFromJsonAsync<VitalsReport>(ct).ConfigureAwait(false);
            }
            catch (System.Text.Json.JsonException)
            {
                return Results.Text("not a report", statusCode: StatusCodes.Status400BadRequest);
            }
            catch (InvalidOperationException)
            {
                // Not JSON at all (wrong content type).
                return Results.Text("not JSON", statusCode: StatusCodes.Status415UnsupportedMediaType);
            }

            var area = report?.Path is ['/', ..] path ? RequestTimings.AreaOf(new PathString(path)) : null;
            if (area is not null && report!.Launch is { } launch)
            {
                launches.Record(area, launch);
            }
            else if (area is not null && UsageCounting.HasPage(endpoints, area))
            {
                vitals.Record(area, report!.Lcp, report.Inp, report.Cls, report.Cold);
            }

            return Results.NoContent();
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
