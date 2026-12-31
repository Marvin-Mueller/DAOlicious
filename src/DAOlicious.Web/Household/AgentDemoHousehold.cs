using System.Diagnostics;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Household;

/// <summary>Options of the agent's demo household (config section <c>Daolicious:AgentDemo</c>).</summary>
public sealed class AgentDemoOptions
{
    /// <summary>Set up the demo household; null = in production only.</summary>
    public bool? Enabled { get; set; }

    /// <summary>Seconds after the start before the demo household is built (the app answers first).</summary>
    public int DelaySeconds { get; set; } = 20;

    /// <summary>Folder with the demo recipes already rated (the image brings one); without it they are rated after every start.</summary>
    public string? ReadyMade { get; set; }
}

/// <summary>
/// The agent's demo household (ADR 0038 stage 2): after every start a fresh folder
/// <c>households/agent-demo/</c> next to the data, with the demo recipes in a recipe DB of its
/// own (<c>ingest/seed_demo.py</c>, the same seed as E2E and screenshots; the image has run it
/// while it was built) and two made-up people. The agent key works on this household only; nothing in it is real, and a restart
/// throws away whatever an agent changed.
/// </summary>
public sealed partial class AgentDemoHousehold(
    HouseholdRegistry households,
    ImportJobScheduler jobs,
    IOptions<RecipeImportOptions> import,
    IOptions<AgentDemoOptions> options,
    IHostEnvironment environment,
    TimeProvider time,
    ILogger<AgentDemoHousehold> logger) : BackgroundService
{
    /// <summary>How often the setup is tried when memory runs low; the next start tries again anyway.</summary>
    internal const int MaxAttempts = 3;

    /// <summary>Watches the setup; tests set their own.</summary>
    internal MemoryGuard Memory { get; init; } = MemoryGuard.ForMachine;

    /// <summary>The wait after a stop for low memory, so that what filled it can end first.</summary>
    internal TimeSpan RetryAfter { get; init; } = TimeSpan.FromMinutes(1);

    [LoggerMessage(Level = LogLevel.Information, Message = "Agent demo household ready ({Recipes} demo recipes)")]
    private static partial void LogReady(ILogger logger, int recipes);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Agent demo household not set up: {Reason}")]
    private static partial void LogFailed(ILogger logger, string reason);

    /// <summary>True when the demo household is built: configured, or by default in production only.</summary>
    public bool Enabled => options.Value.Enabled ?? environment.IsProduction();

    /// <summary>The demo household's directory inside the folder of household one.</summary>
    public static string DirectoryOf(HouseholdFolder home)
    {
        ArgumentNullException.ThrowIfNull(home);
        return Path.Combine(home.Directory, "households", HouseholdRegistry.DemoId);
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!Enabled)
        {
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Max(0, options.Value.DelaySeconds)), time, stoppingToken).ConfigureAwait(false);
            var setup = await PrepareAsync(stoppingToken).ConfigureAwait(false);
            for (var attempt = 1; setup is null; attempt++)
            {
                LogFailed(logger, $"stopped, the machine was short of memory (attempt {attempt} of {MaxAttempts})");
                if (attempt == MaxAttempts)
                {
                    return;
                }

                await Task.Delay(RetryAfter, time, stoppingToken).ConfigureAwait(false);
                setup = await PrepareAsync(stoppingToken).ConfigureAwait(false);
            }

            Fill(setup);
            households.UseDemo(setup);
            var recipes = setup.Recipes!.Query.Query(new DAOlicious.Data.RecipeFilter(HideRed: false)).Count;
            LogReady(logger, recipes);
        }
        catch (OperationCanceledException)
        {
            // Shutting down.
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException
            or System.ComponentModel.Win32Exception or System.Data.Common.DbException)
        {
            LogFailed(logger, ex.Message);
        }
    }

    /// <summary>A fresh folder with the seeded demo recipe DB; null when it was stopped for low memory.</summary>
    private async Task<HouseholdStores?> PrepareAsync(CancellationToken ct)
    {
        var dir = DirectoryOf(households.Home.Folder);
        if (Directory.Exists(dir))
        {
            Directory.Delete(dir, recursive: true);
        }

        _ = Directory.CreateDirectory(dir);
        var db = Path.Combine(dir, "recipes.db");
        if (options.Value.ReadyMade is { } ready && File.Exists(Path.Combine(ready, "recipes.db")))
        {
            CopyFolder(ready, dir);
            return Stores(dir, db);
        }

        var (python, workingDir, _) = PythonRecipeImporter.ResolvePaths(import.Value);
        var psi = new ProcessStartInfo(python)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = workingDir,
        };
        foreach (var arg in new[] { Path.Combine("ingest", "seed_demo.py"), "--db", db })
        {
            psi.ArgumentList.Add(arg);
        }

        using var turn = await jobs.TakeTurnAsync(ct).ConfigureAwait(false);
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("seed_demo.py did not start");
        PythonRecipeImporter.LowerPriority(process);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var memory = Memory.Watch(timeout);
        await using var watching = memory.ConfigureAwait(false);
        var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        string errors;
        try
        {
            _ = await stdout.ConfigureAwait(false);
            errors = await stderr.ConfigureAwait(false);
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            process.Kill(entireProcessTree: true);
            return memory.Stopped ? null : throw new InvalidOperationException("seed_demo.py timed out");
        }

        return process.ExitCode == 0
            ? Stores(dir, db)
            : throw new InvalidOperationException($"seed_demo.py exit {process.ExitCode}: {errors.Trim()}");
    }

    private HouseholdStores Stores(string dir, string db) => new(
        HouseholdRegistry.DemoId,
        new HouseholdFolder(dir),
        time,
        recipes: HouseholdRecipes.At(db, Path.Combine(dir, RecipePhotoStore.FolderName)));

    private static void CopyFolder(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            _ = Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    /// <summary>Two made-up people (the README's Alex and Sam) in the household group.</summary>
    internal static void Fill(HouseholdStores demo)
    {
        ArgumentNullException.ThrowIfNull(demo);
        var people = demo.People;
        var alex = people.Save(null, "Alex", IntoleranceSettings.Default with { HistamineActive = true, LactoseActive = false });
        var sam = people.Save(null, "Sam", IntoleranceSettings.Default with { HistamineActive = false, LactoseActive = true });
        _ = demo.Groups.Save(null, "Haushalt", [alex.Id, sam.Id], isDefault: true);
    }
}
