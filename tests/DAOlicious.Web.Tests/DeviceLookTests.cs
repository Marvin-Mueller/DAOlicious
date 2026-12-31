using DAOlicious.Web.Household;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Pwa;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>
/// The device's part of a stored page (ADR 0089 point 5): the service worker opens a stored
/// page at once only when it was made for the cookies the device has now.
/// </summary>
public sealed class DeviceLookTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-look").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Look_FollowsEveryCookie_ButNotTheirOrderOrTheSignIn()
    {
        var look = DeviceLook.Of(Request("dao-theme=dark; dao-lang=es"));

        Assert.Equal(look, DeviceLook.Of(Request("dao-lang=es; dao-theme=dark")));
        Assert.Equal(look, DeviceLook.Of(Request("dao-lang=es; dao-theme=dark; dao-auth=renewed; dao-authC1=part")));
        Assert.NotEqual(look, DeviceLook.Of(Request("dao-lang=es; dao-theme=light")));
        Assert.NotEqual(look, DeviceLook.Of(Request("dao-lang=es; dao-theme=dark; brand-new=1")));
    }

    [Fact]
    public void Look_IsThatOfTheNextRequest_WhenTheAnswerChangesCookies()
    {
        var context = Request("dao-theme=dark; dao-pick=2026-12-21|dinner");
        context.Response.Cookies.Append("dao-seen", "a.b|c", new CookieOptions { Secure = true });
        context.Response.Cookies.Delete("dao-pick");
        context.Response.Cookies.Append("dao-once", "x", new CookieOptions { Path = "/week", Secure = true });

        Assert.Equal(DeviceLook.Of(Request("dao-theme=dark; dao-seen=a.b%7Cc")), DeviceLook.Of(context));
    }

    [Theory]
    [InlineData(null, "0")]
    [InlineData("dao-theme=dark", "0")]
    [InlineData("dao-fuer=alle", "1")]
    [InlineData("dao-gaeste=2", "1")]
    public async Task Pages_SayWhenTheyAreForPeopleChosenToday(string? cookie, string chosen)
    {
        await using var factory = new LookFactory(_dir);
        using var client = factory.CreateClient();
        factory.Services.GetRequiredService<HouseholdRegistry>().Home.Areas.ShowEverything();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/week");
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        using var page = await client.SendAsync(request);

        Assert.Equal(chosen, Assert.Single(page.Headers.GetValues(DataStamp.DayChoiceHeader)));
    }

    [Fact]
    public async Task Pages_OfAHouseholdThatSettlesIn_AreNotOpenedOnALaterDay()
    {
        await using var factory = new LookFactory(_dir);
        using var client = factory.CreateClient();

        using var page = await client.GetAsync(new Uri("/", UriKind.Relative));

        Assert.Equal("1", Assert.Single(page.Headers.GetValues(DataStamp.DayChoiceHeader)));
    }

    [Fact]
    public async Task Pages_KeepTheirLook_FromTheVeryFirstVisit()
    {
        await using var factory = new LookFactory(_dir);
        using var client = factory.CreateClient();

        // The first answer hands out the form key; its look already counts that cookie.
        var (first, cookies) = await LookOf(client, "/shopping");
        Assert.Contains(cookies, c => c.StartsWith(".AspNetCore.Antiforgery", StringComparison.Ordinal)
            && c.Contains("max-age=", StringComparison.OrdinalIgnoreCase));

        Assert.Equal(first, (await LookOf(client, "/week")).Look);

        using var dark = await client.GetAsync(new Uri("/appearance?mode=dunkel&returnUrl=/week", UriKind.Relative));
        Assert.NotEqual(first, Assert.Single(dark.Headers.GetValues(DeviceLook.Header)));
    }

    [Fact]
    public void PageWithASecret_AsksNotToBeStored()
    {
        using var services = new ServiceCollection().AddDataProtection().Services.BuildServiceProvider();
        var put = new DefaultHttpContext { RequestServices = services };
        OneTimeSecret.Put(put, OneTimeSecret.ShareKey, "secret", "/profile");
        var cookie = Assert.Single(put.Response.Headers.SetCookie)!.Split(';')[0];

        // Loaded ahead, nobody sees it yet: the secret stays for the real view.
        var ahead = Request(cookie);
        ahead.Request.Headers["Purpose"] = "prefetch";
        Assert.Null(OneTimeSecret.Take(ahead, OneTimeSecret.ShareKey, "/profile"));
        Assert.Equal(0, ahead.Response.Headers.SetCookie.Count);

        var shown = Request(cookie);
        shown.RequestServices = services;
        Assert.Equal("secret", OneTimeSecret.Take(shown, OneTimeSecret.ShareKey, "/profile"));
        Assert.Equal("1", shown.Response.Headers[OneTimeSecret.OnceHeader]);

        var later = Request("dao-theme=dark");
        Assert.Null(OneTimeSecret.Take(later, OneTimeSecret.ShareKey, "/profile"));
        Assert.False(later.Response.Headers.ContainsKey(OneTimeSecret.OnceHeader));
    }

    private static DefaultHttpContext Request(string cookies)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = cookies;
        return context;
    }

    private static async Task<(string Look, IReadOnlyList<string> Cookies)> LookOf(HttpClient client, string path)
    {
        using var page = await client.GetAsync(new Uri(path, UriKind.Relative));
        Assert.InRange(long.Parse(Assert.Single(page.Headers.GetValues(DataStamp.SecondsHeader)), System.Globalization.CultureInfo.InvariantCulture), 0, 24 * 3600);
        return (Assert.Single(page.Headers.GetValues(DeviceLook.Header)),
            page.Headers.TryGetValues("Set-Cookie", out var set) ? [.. set] : []);
    }

    /// <summary>UseSetting: Program.cs reads the paths before Build().</summary>
    private sealed class LookFactory(string dir) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"));
    }
}
