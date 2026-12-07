using System.Security.Claims;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace DAOlicious.Web.Tests;

/// <summary>Accounts with passkeys (ADR 0015): invitations, names and the site gate.</summary>
public sealed class AccountTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-accounts-").FullName;
    private readonly MovableTime _time = new(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero));

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private AccountsDbContext Db()
    {
        var db = new AccountsDbContext(new DbContextOptionsBuilder<AccountsDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_dir, AccountsSetup.FileName)}").Options);
        _ = db.Database.EnsureCreated();
        return db;
    }

    [Fact]
    public async Task InvitationWorksOnceAndStoresOnlyAHash()
    {
        await using var db = Db();
        var invitations = new InvitationService(db, _time);

        var token = await invitations.CreateAsync("Anna");

        Assert.NotNull(await invitations.FindOpenAsync(token));
        Assert.DoesNotContain(db.Invitations, i => i.TokenHash.Contains(token, StringComparison.Ordinal));
        Assert.True(await invitations.RedeemAsync(token));
        Assert.False(await invitations.RedeemAsync(token));
        Assert.Null(await invitations.FindOpenAsync(token));
    }

    [Fact]
    public async Task InvitationExpiresAfterSevenDays()
    {
        await using var db = Db();
        var invitations = new InvitationService(db, _time);
        var token = await invitations.CreateAsync("Anna");

        _time.Now += InvitationService.Lifetime - TimeSpan.FromMinutes(1);
        Assert.NotNull(await invitations.FindOpenAsync(token));
        _time.Now += TimeSpan.FromMinutes(2);
        Assert.Null(await invitations.FindOpenAsync(token));
        Assert.Empty(await invitations.OpenAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    public async Task UnknownTokensAreNotOpen(string? token)
    {
        await using var db = Db();
        Assert.Null(await new InvitationService(db, _time).FindOpenAsync(token));
    }

    [Fact]
    public async Task RevokedInvitationNoLongerWorks()
    {
        await using var db = Db();
        var invitations = new InvitationService(db, _time);
        var token = await invitations.CreateAsync("Anna");

        await invitations.RevokeAsync(Assert.Single(await invitations.OpenAsync()).Id);

        Assert.Null(await invitations.FindOpenAsync(token));
    }

    [Theory]
    [InlineData("  Anna ", "Anna")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("a\nb", null)]
    public void NamesAreTrimmedAndChecked(string input, string? expected) =>
        Assert.Equal(expected, AccountNames.Clean(input));

    [Fact]
    public void TooLongNamesAreRefused() =>
        Assert.Null(AccountNames.Clean(new string('x', AccountNames.MaxLength + 1)));

    [Theory]
    [InlineData("/anmelden", true)]
    [InlineData("/einladung/abc", true)]
    [InlineData("/konto/anmelden/optionen", true)]
    [InlineData("/konto/einladung/abc/optionen", true)]
    [InlineData("/konto/einladungen", false)]
    [InlineData("/konto/abmelden", false)]
    [InlineData("/profile", false)]
    public void OnlySignInAndInvitationArePublic(string path, bool expected) =>
        Assert.Equal(expected, AccountEndpoints.IsPublic(path));

    [Fact]
    public async Task SignedInAccountPassesTheGateWithoutPassword()
    {
        var context = Request("/");
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Anna")], "Identity.Application"));

        Assert.True(await GateAsync(context, basicAuth: true));
    }

    [Theory]
    [InlineData("/anmelden")]
    [InlineData("/einladung/abc")]
    [InlineData("/app.abc123.css")]
    [InlineData("/js/passkeys.js")]
    public async Task SignInPagesNeedNoPassword(string path) =>
        Assert.True(await GateAsync(Request(path), basicAuth: true));

    [Fact]
    public async Task PrivatePagesStillAskForThePassword()
    {
        var context = Request("/profile");
        Assert.False(await GateAsync(context, basicAuth: true));
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task WithoutBasicAuthStrangersAreSentToSignIn()
    {
        var context = Request("/profile");
        Assert.False(await GateAsync(context, basicAuth: false));
        Assert.Equal("/anmelden", context.Response.Headers.Location.ToString());
    }

    private static DefaultHttpContext Request(string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Request.Method = HttpMethods.Get;
        return context;
    }

    private static async Task<bool> GateAsync(HttpContext context, bool basicAuth)
    {
        var passed = false;
        var gate = new SitePasswordMiddleware(
            _ =>
            {
                passed = true;
                return Task.CompletedTask;
            },
            new SitePasswordOptions { Password = "secret", BasicAuth = basicAuth },
            new LoginThrottle(TimeProvider.System));
        await gate.InvokeAsync(context);
        return passed;
    }

    private sealed class MovableTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
