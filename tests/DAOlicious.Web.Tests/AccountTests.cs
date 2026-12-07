using System.Net;
using DAOlicious.Web.Accounts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Accounts with passkeys (ADR 0015): the store, invitations, the identity adapter and the
/// open/closed routes of the hosted instance.
/// </summary>
public sealed partial class AccountTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-accounts-" + Guid.NewGuid().ToString("N"));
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
        Directory.Delete(_dir, recursive: true);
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
        Assert.StartsWith("https://example.fly.dev/einladung/", link, StringComparison.Ordinal);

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

        store.SetPerson("a1", "p1");
        store.SetPerson("a2", "p1");

        Assert.Null(store.Find("a1")!.ProfileId);
        Assert.Equal("p1", store.Find("a2")!.ProfileId);
        store.SetPerson("a2", null);
        Assert.Null(store.Find("a2")!.ProfileId);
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
    public void ThePasswordSwitchIsStoredAndTheMachineCanTurnItBackOn()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.PasswordSignIn);
        store.SetPasswordSignIn(false);
        Assert.False(new AccountStore(FilePath, _time).PasswordSignIn);

        using var output = new StringWriter();
        Assert.True(AccountCommands.TryRun(["password-on"], new AccountStore(FilePath, _time), output, null));
        File.SetLastWriteTimeUtc(FilePath, DateTime.UtcNow.AddSeconds(5));
        Assert.True(store.PasswordSignIn);
    }

    [Fact]
    public async Task TheVerdictApiTakesPersonalTokensAndThePasswordOnlyWhileItIsOn()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        var token = store.CreateApiToken("a1");
        var site = new DAOlicious.Web.Security.SitePasswordOptions { Password = "geheim" };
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
                ctx, none, site, new DAOlicious.Web.Security.LoginThrottle(_time),
                Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, store);
        }

        Assert.Null(Check(token, null));
        Assert.Null(Check(null, basic));
        Assert.NotNull(Check("dao_falsch", null));

        store.SetPasswordSignIn(false);
        Assert.NotNull(Check(null, basic));
        Assert.Null(Check(token, basic));
        await Task.CompletedTask;
    }

    [Theory]
    [InlineData("/einkauf", "/einkauf")]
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
    [InlineData("/profile#zugang", "/profile?fehler=passkey#zugang")]
    [InlineData("/profile?a=1#zugang", "/profile?a=1&fehler=passkey#zugang")]
    [InlineData("/einkauf", "/einkauf?fehler=passkey")]
    public void TheQueryGoesBeforeTheFragment(string path, string expected) =>
        Assert.Equal(expected, AccountEndpoints.WithQuery(path, "fehler=passkey"));

    [Fact]
    public async Task AnUpdateFromAnOlderCopyIsRefused()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(NewAccount("a1", "Alex")));
        store.SetPerson("a1", "p1");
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

        using var page = new HttpRequestMessage(HttpMethod.Get, "/einkauf");
        page.Headers.Accept.ParseAdd("text/html");
        using var redirected = await client.SendAsync(page);
        Assert.Equal(HttpStatusCode.Redirect, redirected.StatusCode);
        Assert.Equal("/anmelden?zurueck=%2Feinkauf", redirected.Headers.Location?.OriginalString);

        // Open on purpose: sign-in, invitations, the app's static files.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/anmelden", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/einladung/unbekannt", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/js/passkey.js", UriKind.Relative))).StatusCode);

        // The password page asks the browser for the site password.
        using var challenge = await client.GetAsync(new Uri(AccountEndpoints.PasswordSignInPath, UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, challenge.StatusCode);
        Assert.Contains("Basic", challenge.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task StrangersGetNoPasskeyOptionsOnceAnAccountExists()
    {
        Assert.True(new AccountStore(Path.Combine(_dir, AccountStore.FileName), _time).TryCreate(NewAccount("a1", "Alex")));
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var antiforgery = await AntiforgeryTokenAsync(client, "/anmelden");
        using var body = new FormUrlEncodedContent([new("name", "Mallory"), antiforgery]);
        using var response = await client.PostAsync(new Uri("/konto/passkey/optionen", UriKind.Relative), body);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        using var withBadLink = new FormUrlEncodedContent([new("name", "Mallory"), new("einladung", "falsch"), antiforgery]);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(new Uri("/konto/passkey/optionen", UriKind.Relative), withBadLink)).StatusCode);

        // Signing in only needs the options (discoverable passkeys, no user list given out).
        using var signIn = await client.PostAsync(new Uri("/konto/anmelden/optionen", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        Assert.DoesNotContain("Alex", await signIn.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AValidInvitationGetsPasskeyOptions()
    {
        var token = new AccountStore(Path.Combine(_dir, AccountStore.FileName), _time).Invite("setup");
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var antiforgery = await AntiforgeryTokenAsync(client, "/einladung/" + token);
        using var body = new FormUrlEncodedContent([new("name", "Robin"), new("einladung", token), antiforgery]);
        using var response = await client.PostAsync(new Uri("/konto/passkey/optionen", UriKind.Relative), body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"challenge\"", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    /// <summary>The antiforgery field of a page's form (the client keeps the matching cookie).</summary>
    private static async Task<KeyValuePair<string, string>> AntiforgeryTokenAsync(HttpClient client, string page)
    {
        var html = await client.GetStringAsync(new Uri(page, UriKind.Relative));
        var match = AntiforgeryField().Match(html);
        Assert.True(match.Success, "no antiforgery token on " + page);
        return new("__RequestVerificationToken", System.Net.WebUtility.HtmlDecode(match.Groups[1].Value));
    }

    [System.Text.RegularExpressions.GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial System.Text.RegularExpressions.Regex AntiforgeryField();

    private sealed class HostedFactory(string dir) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", "geheim");
    }
}
