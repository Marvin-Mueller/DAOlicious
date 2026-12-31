using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Import;

/// <summary>
/// One Python reader that is started before the photo is there (ADR 0095). Starting Python takes the
/// small machine as long as reading does, and a scan needs it twice: to sort the photo and to read it.
/// The camera page asks for it (<see cref="PrepareAsync"/>), the jobs use it (<see cref="RunAsync"/>), and it
/// ends after a short idle time, when memory runs low or before another ingest process starts:
/// with a photo in it, it takes a good part of the small machine's memory. Without it a job starts Python as before.
/// </summary>
public sealed partial class WarmReader(IOptions<RecipeImportOptions> options, DraftReading reading, ILogger<WarmReader> logger) : IDisposable
{
    /// <summary>The reader of recipes, receipts, labels, lists, dishes and scans.</summary>
    internal const string Draft = "draft";

    /// <summary>The reader of menus.</summary>
    internal const string Menu = "menu";

    /// <summary>With less memory free nothing is started ahead.</summary>
    internal const long NeededBytes = 192L * 1024 * 1024;

    private const string ExitMark = "Exit: ";

    /// <summary>From opening the camera to the photo.</summary>
    private static readonly TimeSpan WaitForPhoto = TimeSpan.FromSeconds(45);

    /// <summary>From sorting a photo to reading it, or to the next photo.</summary>
    private static readonly TimeSpan WaitForNext = TimeSpan.FromSeconds(15);

    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly StringBuilder _errors = new();
    private Process? _process;
    private CancellationTokenSource? _idle;

    [LoggerMessage(Level = LogLevel.Warning, Message = "The reader could not be started ahead")]
    private static partial void LogStartFailed(ILogger logger, Exception ex);

    /// <summary>True while a reader is up.</summary>
    internal bool IsUp => _process is { HasExited: false };

    /// <summary>Starts the reader unless one is up, busy or the machine is short of memory.</summary>
    public async Task PrepareAsync()
    {
        // A household without the model never gets to use it.
        if (!reading.Enabled || ModelAccess.IsOff || !await _turn.WaitAsync(0).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            if (IsUp || ((MemoryGuard.ReadAvailable() is not { } free || free >= NeededBytes) && Start()))
            {
                EndAfter(WaitForPhoto);
            }
        }
        finally
        {
            _ = _turn.Release();
        }
    }

    /// <summary>Reads one draft folder, or returns null when the caller has to start Python itself.</summary>
    internal async Task<ImportOutcome?> RunAsync(
        string reader, string folder, int timeoutSeconds, Localization.TextRef done, CancellationToken ct)
    {
        // The reader that is up holds the Claude key; a job without it needs a process of its own.
        if (ModelAccess.IsOff || !await _turn.WaitAsync(0, ct).ConfigureAwait(false))
        {
            return null;
        }

        try
        {
            KeepUp();
            if (!IsUp && !Start())
            {
                return null;
            }

            using var run = CancellationTokenSource.CreateLinkedTokenSource(ct);
            run.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
            var memory = MemoryGuard.ForMachine.Watch(run);
            await using var watching = memory.ConfigureAwait(false);
            try
            {
                var outcome = await AskAsync(_process!, reader, folder, done, run.Token).ConfigureAwait(false);
                EndAfter(WaitForNext);
                return outcome;
            }
            catch (OperationCanceledException)
            {
                End();
                return PythonRecipeImporter.Stopped(memory.Stopped, ct.IsCancellationRequested, timeoutSeconds);
            }
            catch (IOException)
            {
                // It ended before it took the folder.
                End();
                return null;
            }
        }
        finally
        {
            _ = _turn.Release();
        }
    }

    /// <summary>Ends an idle reader, so another ingest process has the memory for itself.</summary>
    internal async Task MakeRoomAsync()
    {
        if (!await _turn.WaitAsync(0).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            KeepUp();
            End();
        }
        finally
        {
            _ = _turn.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _idle?.Cancel();
        _idle?.Dispose();
        End();
        _process?.Dispose();
        _turn.Dispose();
    }

    private async Task<ImportOutcome> AskAsync(
        Process process, string reader, string folder, Localization.TextRef done, CancellationToken ct)
    {
        lock (_errors)
        {
            _ = _errors.Clear();
        }

        var job = JsonSerializer.Serialize(new Dictionary<string, string> { ["reader"] = reader, ["dir"] = folder });
        await process.StandardInput.WriteLineAsync(job.AsMemory(), ct).ConfigureAwait(false);
        await process.StandardInput.FlushAsync(ct).ConfigureAwait(false);

        var output = new StringBuilder();
        while (await process.StandardOutput.ReadLineAsync(ct).ConfigureAwait(false) is { } line)
        {
            if (line.StartsWith(ExitMark, StringComparison.Ordinal))
            {
                var code = int.TryParse(line.AsSpan(ExitMark.Length), out var given) ? given : 1;
                return PythonRecipeImporter.Interpret(code, output.ToString(), Errors(), done);
            }

            _ = output.AppendLine(line);
        }

        // Ended without a word: starting afresh may still work, unless it had begun to read.
        return output.Length == 0
            ? throw new IOException("The reader ended.")
            : PythonRecipeImporter.Interpret(1, output.ToString(), Errors(), done);
    }

    private string Errors()
    {
        lock (_errors)
        {
            return _errors.ToString();
        }
    }

    private bool Start()
    {
        End();
        var (python, workingDir, _) = PythonRecipeImporter.ResolvePaths(options.Value);
        var process = new Process
        {
            StartInfo = new ProcessStartInfo(python, ["-m", "daolicious_ingest.warm_reader"])
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = workingDir,
            },
        };
        process.ErrorDataReceived += (_, e) =>
        {
            lock (_errors)
            {
                _ = _errors.AppendLine(e.Data);
            }
        };
        try
        {
            _ = process.Start();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            LogStartFailed(logger, ex);
            process.Dispose();
            return false;
        }

        process.BeginErrorReadLine();
        _process = process;
        return true;
    }

    private void End()
    {
        if (_process is not { } process)
        {
            return;
        }

        _process = null;
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Already ended.
        }

        process.Dispose();
    }

    private void KeepUp()
    {
        var idle = _idle;
        _idle = null;
        idle?.Cancel();
    }

    private void EndAfter(TimeSpan wait)
    {
        KeepUp();
        var idle = new CancellationTokenSource(wait);
        _idle = idle;
        _ = Task.Run(() => EndWhenIdleAsync(idle), CancellationToken.None);
    }

    /// <summary>Waits until the time is up or memory is low, then ends the reader if nobody used it meanwhile.</summary>
    private async Task EndWhenIdleAsync(CancellationTokenSource idle)
    {
        try
        {
            await using (MemoryGuard.ForMachine.Watch(idle).ConfigureAwait(false))
            {
                await Task.Delay(Timeout.Infinite, idle.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }

            // Used meanwhile: taking the turn only to find that out would send the next photo away.
            if (!ReferenceEquals(Volatile.Read(ref _idle), idle))
            {
                idle.Dispose();
                return;
            }

            await _turn.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            if (ReferenceEquals(_idle, idle))
            {
                _idle = null;
                End();
            }

            _ = _turn.Release();
            idle.Dispose();
        }
        catch (ObjectDisposedException)
        {
            // The app is stopping and has ended the reader itself.
        }
    }
}
