using System.Text;
using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Unit tests for <see cref="SitePasswordMiddleware"/>: the optional Basic auth
/// gate that protects the hosted instance.
/// </summary>
public sealed class SitePasswordMiddlewareTests
{
    private static Task<(int Status, bool NextCalled)> RunAsync(
        string password, string path, string? authHeader) =>
        RunAsync(password, path, authHeader, new LoginThrottle(TimeProvider.System));

    private static async Task<(int Status, bool NextCalled)> RunAsync(
        string password, string path, string? authHeader, LoginThrottle throttle)
    {
        var nextCalled = false;
        var middleware = new SitePasswordMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            new SitePasswordOptions { User = "dao", Password = password },
            throttle);

        var context = new DefaultHttpContext();
        context.Request.Path = path;
        if (authHeader is not null)
        {
            context.Request.Headers.Authorization = authHeader;
        }

        await middleware.InvokeAsync(context);
        return (context.Response.StatusCode, nextCalled);
    }

    private static string Basic(string userAndPassword) =>
        "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(userAndPassword));

    [Fact]
    public async Task NoPasswordConfiguredLetsEverythingThrough()
    {
        var (_, nextCalled) = await RunAsync(string.Empty, "/", authHeader: null);
        Assert.True(nextCalled);
    }

    [Fact]
    public async Task MissingHeaderIsRejected()
    {
        var (status, nextCalled) = await RunAsync("secret", "/", authHeader: null);
        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        Assert.False(nextCalled);
    }

    [Theory]
    [InlineData("dao:falsch")]
    [InlineData("other:secret")]
    public async Task WrongCredentialsAreRejected(string credentials)
    {
        var (status, nextCalled) = await RunAsync("secret", "/", Basic(credentials));
        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        Assert.False(nextCalled);
    }

    [Fact]
    public async Task MalformedHeaderIsRejected()
    {
        var (status, _) = await RunAsync("secret", "/", "Basic %%%not-base64");
        Assert.Equal(StatusCodes.Status401Unauthorized, status);
    }

    [Fact]
    public async Task CorrectCredentialsPass()
    {
        var (_, nextCalled) = await RunAsync("secret", "/recipes/1", Basic("dao:secret"));
        Assert.True(nextCalled);
    }

    [Fact]
    public async Task ApiPathsUseTheirOwnTokenAndBypassBasicAuth()
    {
        var (_, nextCalled) = await RunAsync("secret", "/api/recipe-verdict", authHeader: null);
        Assert.True(nextCalled);
    }

    [Fact]
    public async Task HealthEndpointBypassesBasicAuth()
    {
        var (_, nextCalled) = await RunAsync("secret", "/healthz", authHeader: null);
        Assert.True(nextCalled);
    }

    [Fact]
    public async Task RepeatedWrongPasswordsAreThrottledEvenForTheRightOne()
    {
        var throttle = new LoginThrottle(TimeProvider.System);
        for (var i = 0; i < LoginThrottle.MaxFailures; i++)
        {
            var (status, _) = await RunAsync("secret", "/", Basic("dao:falsch"), throttle);
            Assert.Equal(StatusCodes.Status401Unauthorized, status);
        }

        var (blocked, nextCalled) = await RunAsync("secret", "/", Basic("dao:secret"), throttle);
        Assert.Equal(StatusCodes.Status429TooManyRequests, blocked);
        Assert.False(nextCalled);
    }

    [Fact]
    public async Task MissingHeaderDoesNotCountAsFailedAttempt()
    {
        var throttle = new LoginThrottle(TimeProvider.System);
        for (var i = 0; i < LoginThrottle.MaxFailures + 5; i++)
        {
            _ = await RunAsync("secret", "/", authHeader: null, throttle);
        }

        var (_, nextCalled) = await RunAsync("secret", "/", Basic("dao:secret"), throttle);
        Assert.True(nextCalled);
    }

    [Theory]
    [InlineData("/manifest.webmanifest", true)]
    [InlineData("/icons/icon-192.png", true)]
    [InlineData("/iconsx", false)]
    [InlineData("/import", false)]
    public async Task OnlyInstallAssetsBypassBasicAuth(string path, bool open)
    {
        var (_, nextCalled) = await RunAsync("secret", path, authHeader: null);
        Assert.Equal(open, nextCalled);
    }
}
