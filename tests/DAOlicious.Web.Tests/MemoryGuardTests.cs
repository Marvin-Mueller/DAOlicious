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

        Assert.True(await Guard(Low).StopWhenLowAsync(run.CancelAsync, CancellationToken.None));
        Assert.True(run.IsCancellationRequested);
    }

    [Theory]
    [InlineData(Low, Low, Enough)] // a peak that passes
    [InlineData(null, null, null)] // unknown, e.g. not on Linux
    public async Task NotLowLongEnough_RunGoesOn(long? first, long? second, long? then)
    {
        using var run = new CancellationTokenSource();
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

        Assert.False(await guard.StopWhenLowAsync(run.CancelAsync, ended.Token));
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
