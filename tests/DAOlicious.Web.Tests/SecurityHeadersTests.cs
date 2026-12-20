using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Tests;

/// <summary>Every response carries the browser security headers with the enforced CSP; the import map carries its nonce; HSTS lasts a year.</summary>
public sealed partial class SecurityHeadersTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-headers-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public SecurityHeadersTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _factory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static string Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values) : "";

    [GeneratedRegex("'nonce-([^']+)'")]
    private static partial Regex NoncePattern();

    [Theory]
    [InlineData("/")]
    [InlineData("/profile")]
    [InlineData("/gibt-es-nicht")]
    [InlineData("/healthz")]
    [InlineData("/manifest.webmanifest")]
    public async Task EveryResponse_CarriesTheHeaders(string path)
    {
        using var response = await _client.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal(SecurityHeaders.ReferrerPolicy, Header(response, "Referrer-Policy"));
        Assert.Equal(SecurityHeaders.PermissionsPolicy, Header(response, "Permissions-Policy"));
        Assert.Equal("same-origin", Header(response, "Cross-Origin-Resource-Policy"));
        Assert.Equal("same-origin", Header(response, "Cross-Origin-Opener-Policy"));
        var policy = Header(response, "Content-Security-Policy");
        Assert.StartsWith("default-src 'self'; script-src 'self' 'nonce-", policy, StringComparison.Ordinal);
        Assert.Contains(SecurityHeaders.FrameAndPluginRules, policy, StringComparison.Ordinal);
        // Scripts are enforced, not only reported: a Report-Only header would block nothing.
        Assert.False(response.Headers.Contains("Content-Security-Policy-Report-Only"));
    }

    [Fact]
    public async Task ImportMap_CarriesThisResponsesNonce_AndEveryResponseGetsANewOne()
    {
        using var first = await _client.GetAsync(new Uri("/", UriKind.Relative));
        using var second = await _client.GetAsync(new Uri("/", UriKind.Relative));
        var nonce = NoncePattern().Match(Header(first, "Content-Security-Policy")).Groups[1].Value;
        var html = await first.Content.ReadAsStringAsync();

        Assert.NotEmpty(nonce);
        Assert.Contains($"<script type=\"importmap\" nonce=\"{nonce}\">", html, StringComparison.Ordinal);
        Assert.NotEqual(nonce, NoncePattern().Match(Header(second, "Content-Security-Policy")).Groups[1].Value);
    }

    [Fact]
    public async Task SignInPage_OfTheHostedInstance_CarriesTheHeaders()
    {
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var response = await client.GetAsync(new Uri("/sign-in", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.StartsWith("default-src 'self'; script-src 'self' 'nonce-", Header(response, "Content-Security-Policy"), StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_KeepsAHeaderTheEndpointSetItself()
    {
        var context = new DefaultHttpContext();
        context.Response.Headers["Referrer-Policy"] = "no-referrer";

        SecurityHeaders.Apply(context);

        Assert.Equal("no-referrer", context.Response.Headers["Referrer-Policy"].ToString());
        Assert.Equal("nosniff", context.Response.Headers.XContentTypeOptions.ToString());
    }

    [Fact]
    public void Policy_AllowsOnlyTheExternalSourcesTheAppUses()
    {
        var policy = SecurityHeaders.Policy("abc");

        Assert.Contains("script-src 'self' 'nonce-abc' 'wasm-unsafe-eval';", policy, StringComparison.Ordinal);
        Assert.Contains("img-src 'self' data: blob: https://tile.openstreetmap.org;", policy, StringComparison.Ordinal);
        Assert.Contains("frame-src https://www.youtube-nocookie.com https://player.vimeo.com;", policy, StringComparison.Ordinal);
        Assert.DoesNotContain("'unsafe-eval'", policy, StringComparison.Ordinal);
        Assert.DoesNotContain("script-src 'self' 'unsafe-inline'", policy, StringComparison.Ordinal);
    }

    [Fact]
    public void Hsts_LastsAtLeastAYear_AndCoversSubdomains()
    {
        var options = _factory.Services.GetRequiredService<IOptions<HstsOptions>>().Value;

        Assert.True(options.MaxAge >= TimeSpan.FromDays(365), $"HSTS max-age is only {options.MaxAge}");
        Assert.True(options.IncludeSubDomains);
    }

    [Fact]
    public async Task Hsts_HeaderOnHttps_OfTheHostedInstance()
    {
        await using var factory = new HostedFactory(_dir, "Production");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://daolicious.example"),
        });

        using var response = await client.GetAsync(new Uri("/healthz", UriKind.Relative));

        Assert.Equal("max-age=31536000; includeSubDomains", Header(response, "Strict-Transport-Security"));
    }

    private sealed class HostedFactory(string dir, string environment = "Development") : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseEnvironment(environment)
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", "geheim");
    }
}
