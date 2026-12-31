using System.Net;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Appearance;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Accounts with passkeys (ADR 0015): the store, invitations, the identity adapter and the
/// open/closed routes of the hosted instance.
/// </summary>
public sealed partial class AccountTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-accounts-");
    private readonly ManualTimeProvider _time = new();

    public AccountTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    private string FilePath => Path.Combine(_dir, AccountStore.FileName);

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    private static Account NewAccount(string id, string name) =>
        new() { Id = id, Name = name, SecurityStamp = "s", CreatedAt = DateTimeOffset.UnixEpoch };

    [Fact]
    public void AccountsSurviveARestartAndAreHandedOutAsCopies()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.IsEmpty);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));

        var copy = store.Find("a1")!;
        copy.Name = "geändert";
        Assert.Equal("Alex", store.Find("a1")!.Name);

        var reopened = new AccountStore(FilePath, _time);
        Assert.False(reopened.IsEmpty);
        Assert.Equal("Alex", reopened.Find("a1")!.Name);
        Assert.True(reopened.Delete("a1"));
        Assert.False(reopened.Delete("a1"));
        Assert.True(reopened.IsEmpty);
    }

    [Fact]
    public void InvitationsWorkOnceAndOnlyForSevenDays()
    {
        var store = new AccountStore(FilePath, _time);
        var token = store.Invite("a1", "Robin");

        var invitation = store.FindInvitation(token);
        Assert.NotNull(invitation);
        Assert.Equal("Robin", invitation.Name);
        Assert.DoesNotContain(token, File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.Null(store.FindInvitation(token + "x"));
        Assert.Null(store.FindInvitation(""));

        _time.Advance(AccountStore.InvitationLifetime + TimeSpan.FromMinutes(1));
        Assert.Null(store.FindInvitation(token));
        Assert.Empty(store.OpenInvitations());

        var second = store.Invite("a1");
        Assert.True(store.RemoveInvitation(store.FindInvitation(second)!.Id));
        Assert.Null(store.FindInvitation(second));
    }

    [Fact]
    public void RemovingAnAccountEndsItsDeviceLinks()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        var device = store.Invite("a1", forAccountId: "a1");
        var person = store.Invite("setup", "Robin");

        _ = store.Delete("a1");

        Assert.Null(store.FindInvitation(device));
        Assert.NotNull(store.FindInvitation(person));
    }

    [Fact]
    public void AChangeByTheMachineCommandIsNotOverwritten()
    {
        var app = new AccountStore(FilePath, _time);
        Assert.True(app.TryCreate(NewAccount("a1", "Alex")));

        using var output = new StringWriter();
        Assert.True(AccountCommands.TryRun(["invite", "Robin"], new AccountStore(FilePath, _time), output, "example.fly.dev"));
        Assert.False(AccountCommands.TryRun([], app, output, null));
        var link = output.ToString().Split('\n')[0].Trim();
        Assert.StartsWith("https://example.fly.dev/invite/", link, StringComparison.Ordinal);

        // The running app sees the new invitation and keeps it when it writes next.
        File.SetLastWriteTimeUtc(FilePath, DateTime.UtcNow.AddSeconds(5));
        Assert.True(app.TryCreate(NewAccount("a2", "Sam")));
        Assert.NotNull(app.FindInvitation(link[(link.LastIndexOf('/', StringComparison.Ordinal) + 1)..]));
    }

    [Fact]
    public async Task ThePasskeyAdapterStoresAndFindsPasskeys()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        using var users = new AccountUserStore(store);
        var account = (await users.FindByIdAsync("a1", default))!;
        var passkey = new UserPasskeyInfo([1, 2, 3], [4, 5], DateTimeOffset.UnixEpoch, 0, ["internal"], true, true, true, [6], [7]) { Name = "iPhone" };

        await users.AddOrUpdatePasskeyAsync(account, passkey, default);
        Assert.True((await users.UpdateAsync(account, default)).Succeeded);

        var owner = await users.FindByPasskeyIdAsync([1, 2, 3], default);
        Assert.Equal("a1", owner?.Id);
        var found = await users.FindPasskeyAsync(owner!, [1, 2, 3], default);
        Assert.Equal("iPhone", found?.Name);
        Assert.Equal([4, 5], found?.PublicKey);

        await users.RemovePasskeyAsync(owner!, [1, 2, 3], default);
        Assert.Empty(await users.GetPasskeysAsync(owner!, default));

        // A removed account does not come back through a late update.
        _ = store.Delete("a1");
        Assert.False((await users.UpdateAsync(owner!, default)).Succeeded);
    }

    [Fact]
    public void APersonBelongsToOneAccountAtMost()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        Assert.True(store.TryCreate(NewAccount("a2", "Sam")));

        Assert.True(store.SetPerson("a1", "p1"));
        Assert.True(store.SetPerson("a1", "p1"));
        Assert.False(store.SetPerson("a2", "p1"));

        Assert.Equal("p1", store.Find("a1")!.ProfileId);
        Assert.Null(store.Find("a2")!.ProfileId);
        Assert.True(store.SetPerson("a1", null));
        Assert.True(store.SetPerson("a2", "p1"));
        Assert.Equal("p1", store.Find("a2")!.ProfileId);
        Assert.False(store.SetPerson("gone", "p2"));
    }

    [Fact]
    public void ARemovedAccountsPerson_ComesBackOnlyByInvitation()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        Assert.True(store.TryCreate(NewAccount("a2", "Sam")));
        Assert.True(store.SetPerson("a1", "p1"));

        Assert.True(store.Delete("a1"));

        Assert.Equal(["p1"], new AccountStore(FilePath, _time).KeptPeople("home"));
        Assert.Empty(store.KeptPeople("abcdefghij"));
        Assert.False(store.SetPerson("a2", "p1"));
        Assert.True(store.SetPerson("a2", "p2"));

        Assert.True(store.TryCreate(NewAccount("a3", "Alex")));
        Assert.True(store.SetPerson("a3", "p1", invited: true));
        Assert.Empty(store.KeptPeople("home"));
        Assert.Equal("p1", store.Find("a3")!.ProfileId);
    }

    [Fact]
    public void TwoHouseholdsMayUseTheSamePersonId()
    {
        var store = new AccountStore(FilePath, _time);
        var neighbour = NewAccount("b1", "Kim");
        neighbour.HouseholdId = "abcdefghij";
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        Assert.True(store.TryCreate(neighbour));

        Assert.True(store.SetPerson("a1", "p1"));
        Assert.True(store.SetPerson("b1", "p1"));

        Assert.Equal("p1", store.Find("a1")!.ProfileId);
        Assert.Equal("p1", store.Find("b1")!.ProfileId);
    }

    [Fact]
    public void ExtensionTokensAreStoredAsHashAndReplaced()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        Assert.Null(store.CreateApiToken("missing"));

        var first = store.CreateApiToken("a1")!;
        Assert.StartsWith(AccountStore.ApiTokenPrefix, first, StringComparison.Ordinal);
        Assert.DoesNotContain(first, File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.Equal("a1", store.FindByApiToken(first)?.Id);

        var second = store.CreateApiToken("a1")!;
        Assert.Null(store.FindByApiToken(first));
        Assert.Equal("a1", store.FindByApiToken(second)?.Id);
        Assert.Null(store.FindByApiToken("geheim"));

        store.RevokeApiToken("a1");
        Assert.Null(store.FindByApiToken(second));
    }

    [Fact]
    public async Task TheVerdictApiTakesPersonalTokensButNoPassword()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        var token = store.CreateApiToken("a1");
        var none = new DAOlicious.Web.Api.ApiTokenOptions();
        var basic = "Basic " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("dao:geheim"));

        IResult? Check(string? header, string? auth)
        {
            var ctx = new DefaultHttpContext();
            if (header is not null)
            {
                ctx.Request.Headers["X-DAO-Token"] = header;
            }

            if (auth is not null)
            {
                ctx.Request.Headers.Authorization = auth;
            }

            return DAOlicious.Web.Api.VerdictEndpoints.RequireToken(
                ctx, none, new DAOlicious.Web.Security.LoginThrottle(_time),
                Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, store);
        }

        Assert.Null(Check(token, null));
        Assert.NotNull(Check(null, basic));
        Assert.NotNull(Check("dao_falsch", null));
        Assert.Null(Check(token, basic));
        await Task.CompletedTask;
    }

    [Theory]
    [InlineData("/shopping", "/shopping")]
    [InlineData("/", "/")]
    [InlineData("//evil.example", null)]
    [InlineData("/\\evil.example", null)]
    [InlineData("https://evil.example", null)]
    [InlineData("/\t/evil.example", null)]
    [InlineData("/\n/evil.example", null)]
    [InlineData("/\r/evil.example", null)]
    [InlineData("/ /evil.example", null)]
    [InlineData("/x\\y", null)]
    [InlineData("", null)]
    public void RedirectsStayOnTheSite(string value, string? expected) =>
        Assert.Equal(expected, AccountEndpoints.LocalPath(value));

    [Theory]
    [InlineData("/profile#zugang", "/profile?error=passkey#zugang")]
    [InlineData("/profile?a=1#zugang", "/profile?a=1&error=passkey#zugang")]
    [InlineData("/shopping", "/shopping?error=passkey")]
    public void TheQueryGoesBeforeTheFragment(string path, string expected) =>
        Assert.Equal(expected, AccountEndpoints.WithQuery(path, "error=passkey"));

    [Fact]
    public async Task AnUpdateFromAnOlderCopyIsRefused()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        _ = store.SetPerson("a1", "p1");
        using var users = new AccountUserStore(store);
        var phone = (await users.FindByIdAsync("a1", default))!;
        var laptop = (await users.FindByIdAsync("a1", default))!;

        phone.SecurityStamp = "phone";
        Assert.True((await users.UpdateAsync(phone, default)).Succeeded);
        Assert.True((await users.UpdateAsync(phone, default)).Succeeded);
        laptop.SecurityStamp = "laptop";
        Assert.False((await users.UpdateAsync(laptop, default)).Succeeded);

        var stored = store.Find("a1")!;
        Assert.Equal("phone", stored.SecurityStamp);
        Assert.Equal("p1", stored.ProfileId);
        Assert.False(store.TryCreate(NewAccount("a1", "Again")));
    }

    [Fact]
    public void AnInvitationIsTakenOnlyOnce()
    {
        var store = new AccountStore(FilePath, _time);
        var invitation = store.FindInvitation(store.Invite("setup", "Robin"))!;
        var other = new AccountStore(FilePath, _time);

        Assert.True(store.RemoveInvitation(invitation.Id));
        Assert.False(other.RemoveInvitation(invitation.Id));
    }

    [Theory]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)", "iPhone")]
    [InlineData("Mozilla/5.0 (Linux; Android 15; Pixel 9)", "Android")]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 15_0)", "Mac")]
    [InlineData("curl/8", null)]
    public void DevicesGetAShortName(string userAgent, string? expected) =>
        Assert.Equal(expected, DeviceName.From(userAgent));

    [Fact]
    public async Task HostedInstanceSendsStrangersToTheSignInPage()
    {
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var page = new HttpRequestMessage(HttpMethod.Get, "/shopping");
        page.Headers.Accept.ParseAdd("text/html");
        using var redirected = await client.SendAsync(page);
        Assert.Equal(HttpStatusCode.Redirect, redirected.StatusCode);
        Assert.Equal("/sign-in?back=%2Fshopping", redirected.Headers.Location?.OriginalString);

        // Open on purpose: sign-in, invitations, the app's static files.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/sign-in", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/invite/unbekannt", UriKind.Relative))).StatusCode);
        var script = factory.Services.GetRequiredService<ScriptBundle>().Href;
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/" + script, UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/favicon.svg", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/js/pages/scanner.js", UriKind.Relative))).StatusCode);

        // The site password no longer opens pages; only machines use it, on /ops.
        using var withPassword = new HttpRequestMessage(HttpMethod.Get, "/shopping");
        withPassword.Headers.Accept.ParseAdd("text/html");
        withPassword.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("dao:geheim")));
        using var stillRedirected = await client.SendAsync(withPassword);
        Assert.Equal(HttpStatusCode.Redirect, stillRedirected.StatusCode);
    }

    [Fact]
    public async Task StrangersGetNoPasskeyOptionsOnceAnAccountExists()
    {
        Assert.True(new AccountStore(Path.Combine(_dir, AccountStore.FileName), _time).TryCreate(NewAccount("a1", "Alex")));
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var antiforgery = KeyValuePair.Create(PageForm.TokenField, await client.TokenAsync("/sign-in"));
        using var body = new FormUrlEncodedContent([new("name", "Mallory"), antiforgery]);
        using var response = await client.PostAsync(new Uri("/account/passkey/options", UriKind.Relative), body);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        using var withBadLink = new FormUrlEncodedContent([new("name", "Mallory"), new("einladung", "falsch"), antiforgery]);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(new Uri("/account/passkey/options", UriKind.Relative), withBadLink)).StatusCode);

        // Signing in only needs the options (discoverable passkeys, no user list given out).
        using var signIn = await client.PostAsync(new Uri("/account/sign-in/options", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        Assert.DoesNotContain("Alex", await signIn.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AValidInvitationGetsPasskeyOptions()
    {
        // The hosted app checks the invitation against the real clock, so it is issued on it too
        // (a fixed test date made the link expire once that date was a week in the past).
        var token = new AccountStore(Path.Combine(_dir, AccountStore.FileName), TimeProvider.System).Invite("setup");
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var antiforgery = KeyValuePair.Create(PageForm.TokenField, await client.TokenAsync("/invite/" + token));
        using var body = new FormUrlEncodedContent([new("name", "Robin"), new("einladung", token), antiforgery]);
        using var response = await client.PostAsync(new Uri("/account/passkey/options", UriKind.Relative), body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"challenge\"", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private sealed class HostedFactory(string dir) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", "geheim");
    }
}
