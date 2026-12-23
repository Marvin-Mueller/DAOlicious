using DAOlicious.Web.Import;

namespace DAOlicious.Web.Tests;

/// <summary>An ingest process ends before the machine runs out of memory (ADR 0003).</summary>
public sealed class MemoryGuardTests
{
    private const long Low = MemoryGuard.MinAvailableBytes - 1;
    private const long Enough = MemoryGuard.MinAvailableBytes;

    [Fact]
    public async Task MemoryStaysLow_StopsTheRun()
    {
        using var run = new CancellationTokenSource();
        await using var watch = Guard(Low).Watch(run);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Task.Delay(TimeSpan.FromSeconds(30), run.Token));
        Assert.True(watch.Stopped);
    }

    [Fact]
    public async Task NearlyNothingLeft_StopsAtTheFirstReading()
    {
        var readings = 0;
        var guard = new MemoryGuard(
            () =>
            {
                readings++;
                return MemoryGuard.CriticalBytes - 1;
            },
            TimeSpan.FromMilliseconds(1));

        Assert.True(await guard.WaitUntilLowAsync(CancellationToken.None));
        Assert.Equal(1, readings);
    }

    [Theory]
    [InlineData(Low, Low, Enough)] // a peak that passes
    [InlineData(null, null, null)] // unknown, e.g. not on Linux
    public async Task NotLowLongEnough_RunGoesOn(long? first, long? second, long? then)
    {
        using var ended = new CancellationTokenSource();
        var readings = 0;
        var guard = new MemoryGuard(
            () =>
            {
                if (++readings == 20)
                {
                    ended.Cancel();
                }

                return readings switch { 1 => first, 2 => second, _ => then };
            },
            TimeSpan.FromMilliseconds(1));

        Assert.False(await guard.WaitUntilLowAsync(ended.Token));
    }

    [Fact]
    public async Task RunEndedFirst_WatchEndsWithoutStoppingIt()
    {
        using var run = new CancellationTokenSource();
        var watch = Guard(Enough).Watch(run);

        await watch.DisposeAsync();

        Assert.False(watch.Stopped);
        Assert.False(run.IsCancellationRequested);
    }

    [Fact]
    public void ParseAvailable_ReadsTheKibibytes()
    {
        Assert.Equal(204_800L * 1024, MemoryGuard.ParseAvailable(["MemTotal:         472000 kB", "MemAvailable:     204800 kB"]));
        Assert.Null(MemoryGuard.ParseAvailable(["MemTotal:         472000 kB"]));
    }

    private static MemoryGuard Guard(long available) => new(() => available, TimeSpan.FromMilliseconds(1));
}
