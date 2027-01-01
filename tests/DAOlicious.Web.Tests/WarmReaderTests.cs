using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Tests;

/// <summary>The reader that is started before the photo is there (ADR 0095), here a shell script instead of Python.</summary>
public sealed class WarmReaderTests : IDisposable
{
    private static readonly TextRef Done = new("Draft.Ready");

    private readonly TestDataDir _dir = new("dao-warm-");

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    private string Started => Path.Combine(_dir, "started");

    /// <summary>A reader that notes its start and then runs <paramref name="perFolder"/> for every line it gets.</summary>
    private WarmReader Reader(string perFolder, bool enabled = true)
    {
        _ = Directory.CreateDirectory(_dir);
        // "sh -m <name>" runs that file. The script is not started itself: a process another test starts at
        // the same moment can still hold it open for writing, and Linux then refuses to run it.
        File.WriteAllText(Path.Combine(_dir, "daolicious_ingest.warm_reader"), $"echo x >> '{Started}'\nwhile read -r line; do\n{perFolder}\ndone\n");

        return new WarmReader(
            Configured,
            new DraftReading(enabled),
            NullLogger<WarmReader>.Instance);
    }

    private IOptions<RecipeImportOptions> Configured => Options.Create(new RecipeImportOptions { PythonPath = "/bin/sh", WorkingDirectory = _dir });

    private int Starts => File.Exists(Started) ? File.ReadAllLines(Started).Length : 0;

    private static Task<ImportOutcome?> ReadAsync(WarmReader reader, int timeoutSeconds = 20) =>
        reader.RunAsync(WarmReader.Draft, "/drafts/a", timeoutSeconds, Done, CancellationToken.None);

    [Fact]
    public async Task OneProcess_ReadsOnePhotoAfterTheOther()
    {
        using var reader = Reader("echo 'Draft: ok'; echo 'Exit: 0'");
        await reader.PrepareAsync();
        await reader.PrepareAsync();

        Assert.True((await ReadAsync(reader))?.IsSuccess);
        Assert.True((await ReadAsync(reader))?.IsSuccess);

        Assert.Equal(1, Starts);
        Assert.True(reader.IsUp);
    }

    [Fact]
    public async Task Failure_KeepsItsReason_AndTheProcess()
    {
        using var reader = Reader("echo 'Error-Code: not_recipe'; echo 'Exit: 1'");

        var outcome = await ReadAsync(reader);

        Assert.False(outcome!.IsSuccess);
        Assert.Equal(RecipeImportHelper.ParseErrorCode("Error-Code: not_recipe"), outcome.Message);
        Assert.True(reader.IsUp);
    }

    /// <summary>The process that is up holds the Claude key, so a job without it never gets there (ADR 0038).</summary>
    [Fact]
    public async Task JobWithoutTheModel_NeedsAProcessOfItsOwn()
    {
        using var reader = Reader("echo 'Draft: ok'; echo 'Exit: 0'");
        await reader.PrepareAsync();
        ModelAccess.SetFor(Household.HouseholdRegistry.DemoId);

        Assert.Null(await ReadAsync(reader));

        await reader.MakeRoomAsync();
        await reader.PrepareAsync();
        Assert.False(reader.IsUp);
    }

    [Fact]
    public async Task ReaderThatEnds_LeavesTheWorkToTheCaller()
    {
        using var reader = Reader("exit 1");

        Assert.Null(await ReadAsync(reader));
        Assert.False(reader.IsUp);
    }

    [Fact]
    public async Task ReaderThatHangs_IsStopped()
    {
        using var reader = Reader("sleep 60");

        var outcome = await ReadAsync(reader, timeoutSeconds: 1);

        Assert.Equal("Import.Error.Timeout", outcome!.Message.Key);
        Assert.False(reader.IsUp);
    }

    [Fact]
    public async Task WaitingReader_MakesRoom()
    {
        using var reader = Reader("echo 'Exit: 0'");
        await reader.PrepareAsync();

        await reader.MakeRoomAsync();

        Assert.False(reader.IsUp);
    }

    /// <summary>A translation goes on by itself later, so it can come right after a scan.</summary>
    [Fact]
    public async Task Translation_EndsTheIdleReader()
    {
        using var reader = Reader("echo 'Exit: 0'");
        await File.WriteAllTextAsync(Path.Combine(_dir, "daolicious_ingest.translate_recipes"), "exit 0\n");
        await reader.PrepareAsync();

        Assert.True((await new PythonRecipeImporter(Configured, reader).TranslateAsync(CancellationToken.None)).IsSuccess);

        Assert.False(reader.IsUp);
    }

    [Fact]
    public async Task BusyReader_IsLeftAlone()
    {
        var started = Path.Combine(_dir, "reading");
        var reader = Reader($"touch '{started}'; sleep 2; echo 'Exit: 0'");
        var reading = ReadAsync(reader);
        try
        {
            while (!File.Exists(started) && !reading.IsCompleted)
            {
                await Task.Delay(20);
            }

            await reader.MakeRoomAsync();
            Assert.Null(await ReadAsync(reader));
        }
        finally
        {
            Assert.True((await reading)?.IsSuccess);
            reader.Dispose();
        }
    }

    [Fact]
    public async Task WithoutAKey_NothingIsStarted()
    {
        using var reader = Reader("echo 'Exit: 0'", enabled: false);

        await reader.PrepareAsync();

        Assert.False(reader.IsUp);
        Assert.Equal(0, Starts);
    }
}
