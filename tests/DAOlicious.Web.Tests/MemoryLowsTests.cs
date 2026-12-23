using DAOlicious.Web.Operations;

namespace DAOlicious.Web.Tests;

/// <summary>What the watch in the code repo reads to warn early (ADR 0009).</summary>
public sealed class MemoryLowsTests : IDisposable
{
    private const long Mb = 1024 * 1024;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-watch-" + Guid.NewGuid().ToString("N"));
    private readonly Clock _clock = new();

    public MemoryLowsTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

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
    public void UnknownMemory_IsNoReading()
    {
        using var watch = Watch(() => null);
        watch.Read();
        Assert.Null(watch.Lowest());
    }

    [Fact]
    public void OutsideChecks_AreOverdueOnlyAfterTheirGap()
    {
        var path = Path.Combine(_dir, "outside.json");
        var checks = new OutsideChecks(path, _clock);
        Assert.Equal(new OutsideCheckState(null, null, false, false), checks.State());

        _clock.Now += TimeSpan.FromHours(20);
        checks.CheckRan();
        checks.BackupRan();
        var ran = _clock.Now;

        _clock.Now += TimeSpan.FromHours(30);
        Assert.Equal(new OutsideCheckState(ran, ran, true, false), new OutsideChecks(path, _clock).State());

        _clock.Now += TimeSpan.FromHours(10);
        Assert.True(checks.State().BackupOverdue);
    }

    [Fact]
    public void OutsideChecks_ThatNeverCame_AreOverdueToo()
    {
        var path = Path.Combine(_dir, "outside.json");
        _ = new OutsideChecks(path, _clock).State();
        _clock.Now += TimeSpan.FromHours(40);
        var state = new OutsideChecks(path, _clock).State();
        Assert.True(state is { CheckOverdue: true, BackupOverdue: true });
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

    private MemoryLows Watch(Func<long?> available) => new(Path.Combine(_dir, "memory.json"), available, _clock);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 23, 18, 30, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
