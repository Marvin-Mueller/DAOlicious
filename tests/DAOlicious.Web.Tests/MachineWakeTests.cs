using System.Globalization;
using DAOlicious.Web.Operations;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Page loads that waited for the machine: the first one after a start and those that arrive
/// after a silence longer than the health probe allows, also with a clock that slept along.
/// </summary>
public sealed class MachineWakeTests
{
    private readonly ManualTimeProvider _clock = new();
    private readonly MachineWake _wake;

    public MachineWakeTests()
    {
        _wake = new MachineWake(_clock);
    }

    [Fact]
    public void TheFirstPageAfterAStartIsCold_AlsoLongAfterTheProbe()
    {
        Probe(minutes: 10);

        Assert.True(Page());
        _clock.Advance(TimeSpan.FromSeconds(30));
        Assert.False(Page());
    }

    [Fact]
    public void ProbesEveryMinuteMeanTheMachineIsAwake()
    {
        _ = Page();
        Probe(minutes: 20);

        Assert.False(Page());
    }

    [Fact]
    public void APageAfterASilenceIsCold_AndSoIsWhatArrivesRightBehindIt()
    {
        _ = Page();
        _clock.Advance(TimeSpan.FromMinutes(20));

        Assert.True(Page());
        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.True(Page());
        _clock.Advance(MachineWake.WakeWindow);
        Assert.False(Page());
    }

    [Fact]
    public void APageBehindTheScriptThatWokeTheMachineIsCold()
    {
        _ = Page();
        _clock.Advance(TimeSpan.FromMinutes(20));

        Assert.False(_wake.Arrives(Request(), isPage: false));
        Assert.True(Page());
    }

    [Fact]
    public void TheProxysTimeShowsASleepTheOwnClockMissed()
    {
        _ = Page();
        _clock.Advance(TimeSpan.FromSeconds(30));

        Assert.True(Page(arrived: _clock.GetUtcNow().AddMinutes(34)));
        // The own clock is still behind: no second wake.
        _clock.Advance(TimeSpan.FromSeconds(30));
        Assert.False(Page());
    }

    [Theory]
    [InlineData("t=")]
    [InlineData("yesterday")]
    [InlineData("t=-5")]
    [InlineData("t=1")]
    [InlineData("t=9223372036854775807")]
    public void AnUnusableArrivalTimeFallsBackToTheOwnClock(string header)
    {
        _ = Page();
        _clock.Advance(TimeSpan.FromSeconds(30));

        Assert.False(_wake.Arrives(Request(header), isPage: true));
    }

    private void Probe(int minutes)
    {
        for (var i = 0; i < minutes; i++)
        {
            Assert.False(_wake.Arrives(Request(), isPage: false));
            _clock.Advance(TimeSpan.FromMinutes(1));
        }
    }

    private bool Page(DateTimeOffset? arrived = null) =>
        _wake.Arrives(
            Request(arrived is { } at ? "t=" + (at.ToUnixTimeMilliseconds() * 1000).ToString(CultureInfo.InvariantCulture) : null),
            isPage: true);

    private static HttpRequest Request(string? arrival = null)
    {
        var request = new DefaultHttpContext().Request;
        if (arrival is not null)
        {
            request.Headers[MachineWake.ArrivalHeader] = arrival;
        }

        return request;
    }
}
