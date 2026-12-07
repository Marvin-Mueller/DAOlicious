using System.Security.Claims;
using System.Text;
using DAOlicious.Web.Accounts;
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
        string password, string path, string? authHeader, LoginThrottle throttle, Action<HttpContext>? setup = null, AccountStore? accounts = null)
    {
        var nextCalled = false;
        var middleware = new SitePasswordMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            new SitePasswordOptions { User = "dao", Password = password },
            throttle,
            accounts ?? new AccountStore(Path.Combine(Path.GetTempPath(), "dao-gate-" + Guid.NewGuid().ToString("N"), AccountStore.FileName), TimeProvider.System));

        var context = new DefaultHttpContext();
        context.Request.Path = path;
        if (authHeader is not null)
        {
            context.Request.Headers.Authorization = authHeader;
        }

        setup?.Invoke(context);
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

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task WithoutAPasswordAccountsStillNeedAPasskey(bool development, bool open)
    {
        var dir = Path.Combine(Path.GetTempPath(), "dao-gate-" + Guid.NewGuid().ToString("N"));
        var accounts = new AccountStore(Path.Combine(dir, AccountStore.FileName), TimeProvider.System);
        Assert.True(accounts.TryCreate(new Account { Id = "a1", Name = "Alex" }));
        try
        {
            var nextCalled = false;
            var middleware = new SitePasswordMiddleware(
                _ =>
                {
                    nextCalled = true;
                    return Task.CompletedTask;
                },
                new SitePasswordOptions { IsDevelopment = development },
                new LoginThrottle(TimeProvider.System),
                accounts);
            var context = new DefaultHttpContext();
            context.Request.Path = "/einkauf";
            await middleware.InvokeAsync(context);
            Assert.Equal(open, nextCalled);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task TheRightButSwitchedOffPasswordIsNoGuess()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dao-gate-" + Guid.NewGuid().ToString("N"));
        var accounts = new AccountStore(Path.Combine(dir, AccountStore.FileName), TimeProvider.System);
        accounts.SetPasswordSignIn(false);
        var throttle = new LoginThrottle(TimeProvider.System);
        try
        {
            for (var i = 0; i <= LoginThrottle.MaxFailures; i++)
            {
                var (status, _) = await RunAsync("secret", "/einkauf", Basic("dao:secret"), throttle, accounts: accounts);
                Assert.Equal(StatusCodes.Status401Unauthorized, status);
            }
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task OnlyThePasswordPageMakesTheBrowserAsk()
    {
        HttpContext? seen = null;
        _ = await RunAsync("secret", "/ops/status", authHeader: null, new LoginThrottle(TimeProvider.System), c => seen = c);
        Assert.Equal(string.Empty, seen!.Response.Headers.WWWAuthenticate.ToString());

        _ = await RunAsync("secret", AccountEndpoints.PasswordSignInPath, authHeader: null, new LoginThrottle(TimeProvider.System), c => seen = c);
        Assert.StartsWith("Basic", seen!.Response.Headers.WWWAuthenticate.ToString(), StringComparison.Ordinal);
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

    [Fact]
    public async Task APasskeySignInPassesWithoutThePassword()
    {
        var (_, nextCalled) = await RunAsync("secret", "/einkauf", authHeader: null, new LoginThrottle(TimeProvider.System),
            ctx => ctx.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Alex")], "Identity.Application")));
        Assert.True(nextCalled);
    }

    [Fact]
    public async Task APageRequestGoesToTheSignInPageAndComesBack()
    {
        var context = new DefaultHttpContext();
        var (status, nextCalled) = await RunAsync("secret", "/einkauf", authHeader: null, new LoginThrottle(TimeProvider.System),
            ctx =>
            {
                ctx.Request.Method = HttpMethods.Get;
                ctx.Request.Headers.Accept = "text/html,application/xhtml+xml";
                ctx.Request.QueryString = new QueryString("?x=1");
                context = (DefaultHttpContext)ctx;
            });
        Assert.Equal(StatusCodes.Status302Found, status);
        Assert.False(nextCalled);
        Assert.Equal("/anmelden?zurueck=%2Feinkauf%3Fx%3D1", context.Response.Headers.Location.ToString());
    }

    [Fact]
    public async Task ThePasswordPageAsksForThePasswordAndThenGoesHome()
    {
        const string path = AccountEndpoints.PasswordSignInPath;
        var (asked, _) = await RunAsync("secret", path, authHeader: null);
        Assert.Equal(StatusCodes.Status401Unauthorized, asked);

        var (done, nextCalled) = await RunAsync("secret", path, Basic("dao:secret"));
        Assert.Equal(StatusCodes.Status302Found, done);
        Assert.False(nextCalled);
    }

    [Theory]
    [InlineData("/", false)]
    [InlineData("/api/recipe-verdict", true)]
    [InlineData("/ops/status", true)]
    public async Task WithThePasswordOffItOnlyOpensOps(string path, bool open)
    {
        var dir = Path.Combine(Path.GetTempPath(), "dao-gate-" + Guid.NewGuid().ToString("N"));
        var accounts = new AccountStore(Path.Combine(dir, AccountStore.FileName), TimeProvider.System);
        accounts.SetPasswordSignIn(false);
        try
        {
            var (status, nextCalled) = await RunAsync("secret", path, Basic("dao:secret"), new LoginThrottle(TimeProvider.System), accounts: accounts);
            Assert.Equal(open, nextCalled);
            if (!open)
            {
                Assert.Equal(StatusCodes.Status401Unauthorized, status);
            }

            var (redirect, _) = await RunAsync("secret", AccountEndpoints.PasswordSignInPath, authHeader: null, new LoginThrottle(TimeProvider.System), accounts: accounts);
            Assert.Equal(StatusCodes.Status302Found, redirect);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
