using System.Diagnostics;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>The one place where an ingest process is started, watched and understood.</summary>
public sealed partial class PythonRecipeImporter
{
    /// <summary>
    /// The ingest process of a job. Without the Claude key the ingest falls back to its rules, or says
    /// that reading is not available, so a job under <see cref="ModelAccess.IsOff"/> never makes a paid call.
    /// </summary>
    /// <param name="pythonPath">The Python to start.</param>
    /// <param name="workingDir">Folder the ingest runs in.</param>
    /// <param name="argList">Its arguments.</param>
    /// <param name="extra">Variables on top of the app's own environment (tests).</param>
    internal static ProcessStartInfo StartInfoFor(
        string pythonPath, string workingDir, IReadOnlyList<string> argList, IReadOnlyDictionary<string, string>? extra = null)
    {
        var psi = new ProcessStartInfo(pythonPath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = workingDir,
        };

        foreach (var arg in argList)
        {
            psi.ArgumentList.Add(arg);
        }

        foreach (var (name, value) in extra ?? new Dictionary<string, string>())
        {
            psi.Environment[name] = value;
        }

        if (ModelAccess.IsOff)
        {
            _ = psi.Environment.Remove(ModelAccess.KeyName);
        }

        return psi;
    }

    /// <summary>
    /// Starts a Python subprocess with the given <paramref name="argList"/>, waits for it
    /// to complete within <paramref name="timeoutSeconds"/>, and interprets the result as an
    /// <see cref="ImportOutcome"/>.
    ///
    /// This is the single place where a process is actually started — every
    /// job delegates here. A reader waiting for photos gives way: the machine has no memory for both.
    /// </summary>
    private async Task<ImportOutcome> RunAloneAsync(
        string pythonPath,
        string workingDir,
        IReadOnlyList<string> argList,
        int timeoutSeconds,
        TextRef successFallback,
        IProgress<ImportProgress>? progress,
        CancellationToken ct,
        bool background = false)
    {
        await _reader.MakeRoomAsync().ConfigureAwait(false);
        return await RunPipelineAsync(
            pythonPath, workingDir, argList, timeoutSeconds, successFallback, progress, ct, background).ConfigureAwait(false);
    }

    /// <summary>Starts the process and waits for it, whatever else is running.</summary>
    internal static async Task<ImportOutcome> RunPipelineAsync(
        string pythonPath,
        string workingDir,
        IReadOnlyList<string> argList,
        int timeoutSeconds,
        TextRef successFallback,
        IProgress<ImportProgress>? progress,
        CancellationToken ct,
        bool background = false)
    {
        using var process = new Process { StartInfo = StartInfoFor(pythonPath, workingDir, argList) };

        try
        {
            _ = process.Start();
        }
        catch (InvalidOperationException ex)
        {
            return ImportOutcome.Failed(new TextRef("Import.Error.Start", ex.Message));
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            return ImportOutcome.Failed(new TextRef("Import.Error.Start", ex.Message));
        }

        if (background)
        {
            LowerPriority(process);
        }

        // --- Collect output with timeout ---
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        var memory = MemoryGuard.ForMachine.Watch(timeoutCts);
        await using var watching = memory.ConfigureAwait(false);

        string stdout;
        string stderr;
        try
        {
            // stdout is read line by line so progress lines reach the UI while
            // the pipeline is still running.
            var stdoutTask = ReadStdoutAsync(process.StandardOutput, progress, timeoutCts.Token);
            var stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);

            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);

            stdout = await stdoutTask.ConfigureAwait(false);
            stderr = await stderrTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // Process already exited — ignore.
            }

            return Stopped(memory.Stopped, ct.IsCancellationRequested, timeoutSeconds);
        }

        return Interpret(process.ExitCode, stdout, stderr, successFallback);
    }

    /// <summary>Why a process was stopped before it was done.</summary>
    internal static ImportOutcome Stopped(bool forMemory, bool cancelled, int timeoutSeconds) => (forMemory, cancelled) switch
    {
        (true, _) => ImportOutcome.OutOfMemory(),
        (_, true) => ImportOutcome.Failed(new TextRef("Import.Error.Cancelled", timeoutSeconds)),
        _ => ImportOutcome.Failed(new TextRef("Import.Error.Timeout", timeoutSeconds)),
    };

    /// <summary>What a finished process says about its work.</summary>
    internal static ImportOutcome Interpret(int exitCode, string stdout, string stderr, TextRef successFallback)
    {
        if (exitCode == 0)
        {
            // Prefer the structured German summary derived from the Python summary line.
            // Falls back to the raw stdout (trimmed) or a hardcoded fallback message.
            var parsedSummary = RecipeImportHelper.ParseRefreshSummary(stdout);
            var summary = parsedSummary
                ?? (string.IsNullOrWhiteSpace(stdout) ? successFallback : TextRef.Raw(stdout.Trim()));
            return ImportOutcome.Success(summary, RecipeImportHelper.ParseImportedRecipeId(stdout), RecipeImportHelper.LeftTranslation(stdout));
        }

        // A single import that failed for a known reason gets a message that says what to do.
        if (RecipeImportHelper.ParseErrorCode(stdout) is { } reason)
        {
            return ImportOutcome.Failed(reason);
        }

        // On failure: prefer the summary line from stdout (concise) over the raw
        // stderr block (often repetitive stack traces).
        var parsedError = RecipeImportHelper.ParseRefreshSummary(stdout);
        if (parsedError is not null)
        {
            return ImportOutcome.Failed(new TextRef("Import.Error.RefreshPartly", parsedError));
        }

        var detail = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
        return ImportOutcome.Failed(new TextRef("Import.Error.Process", exitCode, End(detail.Trim(), 500)));
    }

    /// <summary>
    /// Reads <paramref name="reader"/> to the end, forwarding every progress line
    /// to <paramref name="progress"/>, and returns the complete text.
    /// </summary>
    private static async Task<string> ReadStdoutAsync(
        StreamReader reader, IProgress<ImportProgress>? progress, CancellationToken ct)
    {
        var all = new System.Text.StringBuilder();
        while (await reader.ReadLineAsync(ct).ConfigureAwait(false) is { } line)
        {
            _ = all.AppendLine(line);
            if (progress is not null && RecipeImportHelper.ParseProgressLine(line) is { } p)
            {
                progress.Report(p);
            }
        }

        return all.ToString();
    }

    /// <summary>The end of a long text: Python names the reason last, below the stack trace and the warnings.</summary>
    internal static string End(string s, int maxLength) =>
        s.Length <= maxLength ? s : $"…{s[^maxLength..]}";

    /// <summary>
    /// Runs a background job (the re-rating after start) below the web app's priority, so a
    /// page request on the single small machine gets the CPU first. On Linux this is the
    /// process's nice value, which the scorer it starts inherits. Best effort.
    /// </summary>
    internal static void LowerPriority(Process process)
    {
        try
        {
            process.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or PlatformNotSupportedException)
        {
            // Already exited or not allowed: the job just runs at normal priority.
        }
    }
}
