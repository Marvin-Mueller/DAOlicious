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
            context.Request.Path = "/shopping";
            await middleware.InvokeAsync(context);
            Assert.Equal(open, nextCalled);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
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
        var (status, nextCalled) = await RunAsync("secret", "/ops/status", Basic(credentials));
        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        Assert.False(nextCalled);
    }

    [Fact]
    public async Task MalformedHeaderIsRejected()
    {
        var (status, _) = await RunAsync("secret", "/ops/status", "Basic %%%not-base64");
        Assert.Equal(StatusCodes.Status401Unauthorized, status);
    }

    [Fact]
    public async Task CorrectCredentialsOpenOnlyOpsForMachines()
    {
        var (_, ops) = await RunAsync("secret", "/ops/status", Basic("dao:secret"));
        Assert.True(ops);

        var (status, page) = await RunAsync("secret", "/recipes/1", Basic("dao:secret"));
        Assert.False(page);
        Assert.Equal(StatusCodes.Status401Unauthorized, status);
    }

    [Fact]
    public async Task OpsAsksMachinesForThePassword()
    {
        HttpContext? seen = null;
        _ = await RunAsync("secret", "/ops/status", authHeader: null, new LoginThrottle(TimeProvider.System), c => seen = c);
        Assert.StartsWith("Basic", seen!.Response.Headers.WWWAuthenticate.ToString(), StringComparison.Ordinal);

        _ = await RunAsync("secret", "/shopping", authHeader: null, new LoginThrottle(TimeProvider.System), c => seen = c);
        Assert.Equal(string.Empty, seen!.Response.Headers.WWWAuthenticate.ToString());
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
            var (status, _) = await RunAsync("secret", "/ops/status", Basic("dao:falsch"), throttle);
            Assert.Equal(StatusCodes.Status401Unauthorized, status);
        }

        var (blocked, nextCalled) = await RunAsync("secret", "/ops/status", Basic("dao:secret"), throttle);
        Assert.Equal(StatusCodes.Status429TooManyRequests, blocked);
        Assert.False(nextCalled);
    }

    [Fact]
    public async Task MissingHeaderDoesNotCountAsFailedAttempt()
    {
        var throttle = new LoginThrottle(TimeProvider.System);
        for (var i = 0; i < LoginThrottle.MaxFailures + 5; i++)
        {
            _ = await RunAsync("secret", "/ops/status", authHeader: null, throttle);
        }

        var (_, nextCalled) = await RunAsync("secret", "/ops/status", Basic("dao:secret"), throttle);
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
        var (_, nextCalled) = await RunAsync("secret", "/shopping", authHeader: null, new LoginThrottle(TimeProvider.System),
            ctx => ctx.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Alex")], "Identity.Application")));
        Assert.True(nextCalled);
    }

    [Fact]
    public async Task APageRequestGoesToTheSignInPageAndComesBack()
    {
        var context = new DefaultHttpContext();
        var (status, nextCalled) = await RunAsync("secret", "/shopping", authHeader: null, new LoginThrottle(TimeProvider.System),
            ctx =>
            {
                ctx.Request.Method = HttpMethods.Get;
                ctx.Request.Headers.Accept = "text/html,application/xhtml+xml";
                ctx.Request.QueryString = new QueryString("?x=1");
                context = (DefaultHttpContext)ctx;
            });
        Assert.Equal(StatusCodes.Status302Found, status);
        Assert.False(nextCalled);
        Assert.Equal("/sign-in?back=%2Fshopping%3Fx%3D1", context.Response.Headers.Location.ToString());
    }

    [Fact]
    public async Task OnlyTheOperatorHouseholdReadsTheStatusWithAPasskey()
    {
        Assert.Equal((StatusCodes.Status200OK, true), await RunSignedInAsync("GET", "/ops/status", "operator"));
        Assert.Equal((StatusCodes.Status403Forbidden, false), await RunSignedInAsync("GET", "/ops/status", "member"));
        // A cookie whose account was removed meanwhile.
        Assert.Equal((StatusCodes.Status403Forbidden, false), await RunSignedInAsync("GET", "/ops/status", "removed"));
    }

    [Theory]
    [InlineData("GET", "/ops/backup")]
    [InlineData("GET", "/OPS/backup")]
    [InlineData("GET", "/ops/backup/")]
    [InlineData("GET", "/ops/feedback")]
    [InlineData("POST", "/ops/feedback/done")]
    [InlineData("POST", "/ops/reminders")]
    [InlineData("GET", "/ops/vitals")]
    public async Task TheOtherOpsPathsTakeOnlyTheSitePassword(string method, string path)
    {
        Assert.Equal((StatusCodes.Status403Forbidden, false), await RunSignedInAsync(method, path, "operator"));
        Assert.Equal((StatusCodes.Status403Forbidden, false), await RunSignedInAsync(method, path, "member"));
        Assert.Equal((StatusCodes.Status200OK, true), await RunSignedInAsync(method, path, "operator", Basic("dao:secret")));
        Assert.Equal((StatusCodes.Status200OK, true), await RunSignedInAsync(method, path, "nobody", Basic("dao:secret")));
    }

    [Fact]
    public async Task ASignedInBrowserOfAnyHouseholdReportsItsTimings()
    {
        Assert.Equal((StatusCodes.Status200OK, true), await RunSignedInAsync("POST", "/ops/vitals", "member"));
        Assert.Equal((StatusCodes.Status200OK, true), await RunSignedInAsync("GET", "/shopping", "member"));
    }

    [Fact]
    public async Task TheSitePasswordOpensOpsAlsoNextToAnotherHouseholdsSignIn()
    {
        Assert.Equal((StatusCodes.Status200OK, true), await RunSignedInAsync("GET", "/ops/status", "member", Basic("dao:secret")));
        Assert.Equal((StatusCodes.Status401Unauthorized, false), await RunSignedInAsync("GET", "/ops/status", "member", Basic("dao:falsch")));
    }

    /// <summary>A request signed in as an account of the operator household, of an invited one, or one that is gone.</summary>
    private static async Task<(int Status, bool NextCalled)> RunSignedInAsync(string method, string path, string id, string? authHeader = null)
    {
        var dir = Path.Combine(Path.GetTempPath(), "dao-gate-" + Guid.NewGuid().ToString("N"));
        var accounts = new AccountStore(Path.Combine(dir, AccountStore.FileName), TimeProvider.System);
        Assert.True(accounts.TryCreate(new Account { Id = "operator", Name = "Alex" }));
        Assert.True(accounts.TryCreate(new Account { Id = "member", Name = "Kim", HouseholdId = "abcdefghij" }));
        try
        {
            return await RunAsync("secret", path, authHeader, new LoginThrottle(TimeProvider.System),
                ctx =>
                {
                    ctx.Request.Method = method;
                    ctx.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], "Identity.Application"));
                },
                accounts);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
