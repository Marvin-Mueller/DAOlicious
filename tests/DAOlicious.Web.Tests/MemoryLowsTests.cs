using DAOlicious.Web.Operations;

namespace DAOlicious.Web.Tests;

/// <summary>What the watch in the code repo reads to warn early (ADR 0009).</summary>
public sealed class MemoryLowsTests : IDisposable
{
    private const long Mb = 1024 * 1024;

    private readonly TestDataDir _dir = new("dao-watch-");
    private readonly Clock _clock = new();

    public MemoryLowsTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Lowest_SurvivesARestart_AndIsForgottenAfterADay()
    {
        long? available = 200 * Mb;
        using (var watch = Watch(() => available))
        {
            Assert.Null(watch.Lowest());
            watch.Read();
            available = 50 * Mb;
            watch.Read();
            available = 200 * Mb;
            watch.Read();
        }

        using var restarted = Watch(() => available);
        Assert.Equal(50 * Mb, restarted.Lowest());

        _clock.Now += TimeSpan.FromHours(26);
        restarted.Read();
        Assert.Equal(200 * Mb, restarted.Lowest());
    }

    [Fact]
    public void LastWarning_FollowsALaterLow_AlsoWhenItIsLessDeep()
    {
        var available = 40 * Mb;
        using var watch = Watch(() => available);
        watch.Read();
        var first = _clock.Now;
        Assert.Equal(first, watch.LastWarningAt());

        available = 200 * Mb;
        _clock.Now += TimeSpan.FromMinutes(10);
        watch.Read();
        Assert.Equal(first, watch.LastWarningAt());

        available = 60 * Mb;
        _clock.Now += TimeSpan.FromMinutes(10);
        watch.Read();
        Assert.Equal(_clock.Now, watch.LastWarningAt());
        Assert.Equal(40 * Mb, watch.Lowest());
    }

    [Fact]
    public void Warnings_SayWhatHeldTheMemoryAtTheLowestMoment_AlsoAfterARestart()
    {
        var available = 200 * Mb;
        var asked = 0;
        var use = new MemoryUse(180 * Mb, [new ProcessUse("dotnet", 90 * Mb)], "Discover");
        using (var watch = Watch(() => available, () => { asked++; return use; }))
        {
            watch.Read();
            Assert.Empty(watch.Warnings());
            Assert.Equal(0, asked);

            available = 30 * Mb;
            _clock.Now += TimeSpan.FromMinutes(5);
            watch.Read();
        }

        var lowest = _clock.Now;
        using var restarted = Watch(() => available, () => new MemoryUse(0, [], null));
        available = 60 * Mb;
        _clock.Now += TimeSpan.FromMinutes(5);
        restarted.Read();

        var low = Assert.Single(restarted.Warnings());
        Assert.Equal((lowest, 30 * Mb), (low.At, low.AvailableBytes));
        Assert.Equal((use.BalloonBytes, use.Job), (low.Use?.BalloonBytes, low.Use?.Job));
        Assert.Equal(use.Processes, low.Use?.Processes);
    }

    [Fact]
    public void Warnings_KeepALowStoredByAnOlderVersion()
    {
        File.WriteAllText(
            Path.Combine(_dir, "memory.json"),
            """[{"hour":"2026-12-23T18:00:00+00:00","bytes":22081536,"warningAt":"2026-12-23T18:10:00+00:00"}]""");
        using var watch = Watch(() => 200 * Mb);
        Assert.Equal(new MemoryLow(null, 22081536, null), Assert.Single(watch.Warnings()));
    }

    [Fact]
    public void Balloon_IsWhatTheHostTookAndDidNotGiveBack()
    {
        Assert.Equal(200 * 4096, MemoryUse.ParseBalloon(["nr_free_pages 5", "balloon_inflate 500", "balloon_deflate 300", "balloon_migrate 0"], 4096));
        Assert.Null(MemoryUse.ParseBalloon(["nr_free_pages 5"], 4096));
    }

    [Fact]
    public void Process_IsReadByName_AndAKernelThreadIsLeftOut()
    {
        Assert.Equal(new ProcessUse("python3", 2048 * 1024), MemoryUse.ParseProcess(["Name:\tpython3", "Pid:\t7", "VmRSS:\t    2048 kB"]));
        Assert.Null(MemoryUse.ParseProcess(["Name:\tkthreadd", "Pid:\t2"]));
    }

    [Fact]
    public void UnknownMemory_IsNoReading()
    {
        using var watch = Watch(() => null);
        watch.Read();
        Assert.Null(watch.Lowest());
    }

    [Fact]
    public void OutsideChecks_IsOverdueOnlyAfterItsGap()
    {
        var path = Path.Combine(_dir, "outside.json");
        var checks = new OutsideChecks(path, _clock);
        Assert.Equal(new OutsideCheckState(null, false), checks.State());

        _clock.Now += TimeSpan.FromHours(20);
        checks.CheckRan();
        var ran = _clock.Now;

        _clock.Now += TimeSpan.FromHours(30);
        Assert.Equal(new OutsideCheckState(ran, true), new OutsideChecks(path, _clock).State());
    }

    [Fact]
    public void OutsideChecks_ThatNeverCame_IsOverdueToo()
    {
        var path = Path.Combine(_dir, "outside.json");
        _ = new OutsideChecks(path, _clock).State();
        _clock.Now += TimeSpan.FromHours(40);
        Assert.True(new OutsideChecks(path, _clock).State().CheckOverdue);
    }

    [Fact]
    public void Restarts_CountsOnlyRecentLines()
    {
        var path = Path.Combine(_dir, "restarts.log");
        Assert.Empty(OutsideChecks.RestartsSince(path, _clock.Now));

        File.WriteAllLines(path,
        [
            $"{_clock.Now.AddDays(-2).ToUnixTimeSeconds()} 21000",
            "half a li",
            $"{_clock.Now.AddHours(-1).ToUnixTimeSeconds()} 21000",
        ]);
        Assert.Equal([_clock.Now.AddHours(-1)], OutsideChecks.RestartsSince(path, _clock.Now.AddDays(-1)));
    }

    private MemoryLows Watch(Func<long?> available, Func<MemoryUse>? use = null) =>
        new(Path.Combine(_dir, "memory.json"), available, use ?? (() => new MemoryUse(null, [], null)), _clock);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 23, 18, 30, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
