using System.Diagnostics;
using System.Globalization;
using DAOlicious.Web.Import;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Shopping;

/// <summary>Loads supermarkets near a location into <see cref="MarketStore.MarketsPath"/>.</summary>
public interface IMarketLoader
{
    /// <summary>Loads the markets of a search.</summary>
    Task<MarketLoad> LoadAsync(MarketSearch search, CancellationToken ct);
}

/// <summary>Outcome of a load.</summary>
public enum MarketLoad
{
    /// <summary>The markets file was written.</summary>
    Loaded = 0,

    /// <summary>Invalid location, or no Overpass instance answered.</summary>
    Failed = 1,

    /// <summary>Too soon after the last request (or one is running): try again shortly.</summary>
    TooSoon = 2,
}

/// <summary>A search for markets.</summary>
/// <param name="Lat">Latitude of the centre.</param>
/// <param name="Lon">Longitude of the centre.</param>
/// <param name="RadiusM">Radius in metres (clamped to <see cref="MarketRadius"/>).</param>
/// <param name="FromMap">Centred on the map, not on the person (no distances then).</param>
/// <param name="MarketsPath">
/// The household's <c>markets.json</c> the result is written to (ADR 0036: the loader serves
/// every household, the file belongs to the one that searched); none means nothing is loaded.
/// </param>
public sealed record MarketSearch(
    double Lat, double Lon, int RadiusM = MarketRadius.DefaultM, bool FromMap = false, string? MarketsPath = null)
{
    /// <summary>Rounded as sent (about 1 km), radius clamped: equal searches compare equal.</summary>
    public MarketSearch Normalized() => this with
    {
        Lat = Math.Round(Lat, 2),
        Lon = Math.Round(Lon, 2),
        RadiusM = MarketRadius.Clamp(RadiusM),
    };
}

/// <summary>Search radius bounds, the same as in the ingest module.</summary>
public static class MarketRadius
{
    /// <summary>Radius around the person's own location.</summary>
    public const int DefaultM = 3000;

    /// <summary>Smallest radius.</summary>
    public const int MinM = 500;

    /// <summary>Largest radius (a zoomed-out map searches this far).</summary>
    public const int MaxM = 25000;

    /// <summary>Clamps a requested radius into the bounds.</summary>
    public static int Clamp(int radiusM) => Math.Clamp(radiusM, MinM, MaxM);
}

/// <summary>
/// Starts the ingest module <c>daolicious_ingest.markets</c> (OpenStreetMap via Overpass),
/// on demand like an import. The only network access is there; the app reads the file.
/// </summary>
public sealed partial class PythonMarketLoader(
    IOptions<RecipeImportOptions> options, WarmReader reader, ILogger<PythonMarketLoader> log) : IMarketLoader
{
    /// <summary>Above the module's own deadline (75 s over several Overpass instances).</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(85);

    /// <inheritdoc/>
    public async Task<MarketLoad> LoadAsync(MarketSearch search, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(search);
        if (!IsValidLocation(search.Lat, search.Lon) || string.IsNullOrWhiteSpace(search.MarketsPath))
        {
            return MarketLoad.Failed;
        }

        var (pythonPath, workingDir, _) = PythonRecipeImporter.ResolvePaths(options.Value);
        var psi = new ProcessStartInfo(pythonPath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = workingDir,
        };
        foreach (var arg in Arguments(search, search.MarketsPath))
        {
            psi.ArgumentList.Add(arg);
        }

        await reader.MakeRoomAsync().ConfigureAwait(false);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(Timeout);
        var memory = MemoryGuard.ForMachine.Watch(cts);
        await using var watching = memory.ConfigureAwait(false);
        Process? process = null;
        try
        {
            process = Process.Start(psi)!;
            var stderr = process.StandardError.ReadToEndAsync(cts.Token);
            _ = await process.StandardOutput.ReadToEndAsync(cts.Token).ConfigureAwait(false);
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            if (process.ExitCode == 0)
            {
                return MarketLoad.Loaded;
            }

            LogFailed(log, process.ExitCode, (await stderr.ConfigureAwait(false)).Trim());
            return MarketLoad.Failed;
        }
        catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // A late write to markets.json after the page already showed the error would be confusing.
            Stop(process);
            LogError(log, ex, memory.Stopped);
            return MarketLoad.Failed;
        }
        finally
        {
            process?.Dispose();
        }
    }

    private static void Stop(Process? process)
    {
        try
        {
            process?.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Not started or already exited.
        }
    }

    /// <summary>Latitude and longitude in range (no NaN).</summary>
    public static bool IsValidLocation(double lat, double lon) =>
        lat is >= -90 and <= 90 && lon is >= -180 and <= 180;

    /// <summary>Arguments for the ingest module (invariant culture, no shell).</summary>
    internal static IReadOnlyList<string> Arguments(MarketSearch search, string outPath) =>
    [
        "-m", "daolicious_ingest.markets",
        "--lat", search.Lat.ToString("0.####", CultureInfo.InvariantCulture),
        "--lon", search.Lon.ToString("0.####", CultureInfo.InvariantCulture),
        "--radius", MarketRadius.Clamp(search.RadiusM).ToString(CultureInfo.InvariantCulture),
        "--origin", search.FromMap ? MarketSnapshot.FromMap : MarketSnapshot.FromLocation,
        "--out", outPath,
    ];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Loading markets failed (exit {ExitCode}): {Error}")]
    private static partial void LogFailed(ILogger logger, int exitCode, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Loading markets failed (stopped for low memory: {LowMemory})")]
    private static partial void LogError(ILogger logger, Exception ex, bool lowMemory);
}
