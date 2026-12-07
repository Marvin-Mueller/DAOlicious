using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>Unit tests for <see cref="LoginThrottle"/> (brake on password guessing).</summary>
public sealed class LoginThrottleTests
{
    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void BlocksAfterMaxFailuresAndOnlyThatClient()
    {
        var throttle = new LoginThrottle(new ManualClock());
        for (var i = 0; i < LoginThrottle.MaxFailures - 1; i++)
        {
            throttle.RecordFailure("1.2.3.4");
        }

        Assert.Null(throttle.RetryAfterSeconds("1.2.3.4"));
        throttle.RecordFailure("1.2.3.4");
        _ = Assert.NotNull(throttle.RetryAfterSeconds("1.2.3.4"));
        Assert.Null(throttle.RetryAfterSeconds("5.6.7.8"));
    }

    [Fact]
    public void BlockEndsWhenTheWindowIsOver()
    {
        var clock = new ManualClock();
        var throttle = new LoginThrottle(clock);
        for (var i = 0; i < LoginThrottle.MaxFailures; i++)
        {
            throttle.RecordFailure("1.2.3.4");
        }

        clock.Now += LoginThrottle.Window;
        Assert.Null(throttle.RetryAfterSeconds("1.2.3.4"));
    }

    [Fact]
    public void SuccessClearsTheCount()
    {
        var throttle = new LoginThrottle(new ManualClock());
        for (var i = 0; i < LoginThrottle.MaxFailures - 1; i++)
        {
            throttle.RecordFailure("1.2.3.4");
        }

        throttle.RecordSuccess("1.2.3.4");
        throttle.RecordFailure("1.2.3.4");
        Assert.Null(throttle.RetryAfterSeconds("1.2.3.4"));
    }

    [Fact]
    public void ClientKeyPrefersFlyHeader()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Loopback;
        Assert.Equal("127.0.0.1", LoginThrottle.ClientKey(context));
        context.Request.Headers["Fly-Client-IP"] = "203.0.113.7";
        Assert.Equal("203.0.113.7", LoginThrottle.ClientKey(context));
    }
}
