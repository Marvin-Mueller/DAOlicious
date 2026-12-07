using System.Diagnostics;
using System.Globalization;
using DAOlicious.Web.Import;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Shopping;

/// <summary>Loads supermarkets near a location into <see cref="MarketStore.MarketsPath"/>.</summary>
public interface IMarketLoader
{
    /// <summary>
    /// Loads the markets within <paramref name="radiusM"/> metres (clamped to
    /// <see cref="MarketRadius"/>); false when the location is invalid or loading failed.
    /// </summary>
    Task<bool> LoadAsync(double lat, double lon, int radiusM, CancellationToken ct);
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
    IOptions<RecipeImportOptions> options, MarketStore store, ILogger<PythonMarketLoader> log) : IMarketLoader
{
    /// <summary>Above the module's own deadline (60 s over several Overpass instances).</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(70);

    /// <inheritdoc/>
    public async Task<bool> LoadAsync(double lat, double lon, int radiusM, CancellationToken ct)
    {
        if (!IsValidLocation(lat, lon))
        {
            return false;
        }

        var (pythonPath, workingDir, _) = PythonRecipeImporter.ResolvePaths(options.Value);
        var psi = new ProcessStartInfo(pythonPath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = workingDir,
        };
        foreach (var arg in Arguments(lat, lon, radiusM, store.MarketsPath))
        {
            psi.ArgumentList.Add(arg);
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(Timeout);
        Process? process = null;
        try
        {
            process = Process.Start(psi)!;
            var stderr = process.StandardError.ReadToEndAsync(cts.Token);
            _ = await process.StandardOutput.ReadToEndAsync(cts.Token).ConfigureAwait(false);
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            if (process.ExitCode == 0)
            {
                return true;
            }

            LogFailed(log, process.ExitCode, (await stderr.ConfigureAwait(false)).Trim());
            return false;
        }
        catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // A late write to markets.json after the page already showed the error would be confusing.
            Stop(process);
            LogError(log, ex);
            return false;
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
    internal static IReadOnlyList<string> Arguments(double lat, double lon, int radiusM, string outPath) =>
    [
        "-m", "daolicious_ingest.markets",
        "--lat", lat.ToString("0.####", CultureInfo.InvariantCulture),
        "--lon", lon.ToString("0.####", CultureInfo.InvariantCulture),
        "--radius", MarketRadius.Clamp(radiusM).ToString(CultureInfo.InvariantCulture),
        "--out", outPath,
    ];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Loading markets failed (exit {ExitCode}): {Error}")]
    private static partial void LogFailed(ILogger logger, int exitCode, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Loading markets failed")]
    private static partial void LogError(ILogger logger, Exception ex);
}
