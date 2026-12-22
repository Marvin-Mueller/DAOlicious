using System.Net;
using DAOlicious.Web.Appearance;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Text size per device: parsing, cookie endpoint, html attribute, settings row.</summary>
public sealed class TextSizeTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-text-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public TextSizeTests()
    {
        _factory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("gross", TextSize.Large)]
    [InlineData("SEHR-GROSS", TextSize.Larger)]
    [InlineData("larger", TextSize.Larger)]
    [InlineData("normal", TextSize.Normal)]
    [InlineData(null, TextSize.Normal)]
    [InlineData("\"><script>", TextSize.Normal)]
    public void Parse_KnownValues_UnknownIsNormal(string? value, TextSize expected) =>
        Assert.Equal(expected, TextSizePreference.Parse(value));

    [Fact]
    public void Key_RoundTrips_ForEverySize()
    {
        foreach (var size in TextSizePreference.All)
        {
            Assert.Equal(size, TextSizePreference.Parse(TextSizePreference.Key(size)));
        }
    }

    [Fact]
    public async Task Choose_Larger_SetsCookie_AndRedirectsBack()
    {
        var resp = await _client.GetAsync(new Uri("/appearance?text=sehr-gross&returnUrl=%2Fprofile", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/profile", resp.Headers.Location?.OriginalString);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{TextSizePreference.CookieName}=sehr-gross", cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Choose_Normal_IsStored_SoItHoldsAgainstTheDevicesOwnSize()
    {
        var resp = await _client.GetAsync(new Uri("/appearance?text=normal", UriKind.Relative));

        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{TextSizePreference.CookieName}=normal", cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Choose_Auto_DeletesCookie()
    {
        var resp = await _client.GetAsync(new Uri("/appearance?text=auto", UriKind.Relative));

        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{TextSizePreference.CookieName}=", cookie, StringComparison.Ordinal);
        Assert.Contains("expires=Thu, 01 Jan 1970", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("//evil.example")]
    public async Task Choose_RejectsForeignReturnUrl(string returnUrl)
    {
        var resp = await _client.GetAsync(new Uri($"/appearance?text=gross&returnUrl={Uri.EscapeDataString(returnUrl)}", UriKind.Relative));

        Assert.Equal("/", resp.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("gross", "data-text=\"large\"")]
    [InlineData("sehr-gross", "data-text=\"larger\"")]
    public async Task Page_RendersTextAttribute_AndMarksTheChoice(string cookie, string expectedAttribute)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/profile");
        req.Headers.Add("Cookie", $"{TextSizePreference.CookieName}={cookie}");

        var html = await (await _client.SendAsync(req)).Content.ReadAsStringAsync();

        Assert.Contains(expectedAttribute, html, StringComparison.Ordinal);
        Assert.Contains($"text={cookie}&amp;returnUrl=%2Fprofile%3Fsheet%3Ddarstellung\" class=\"segmented__item\" aria-current=\"page\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("dao-text-device=gross", "data-text=\"large\" data-text-auto", "auto")]
    [InlineData("dao-text-device=normal", "data-text-auto", "auto")]
    [InlineData("dao-text-device=sehr-gross; dao-text=gross", "data-text=\"large\"", "gross")]
    [InlineData("dao-text-device=sehr-gross; dao-text=normal", null, "normal")]
    public async Task DeviceSize_AppliesUntilThePersonChooses(string cookies, string? expected, string marked)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/profile");
        req.Headers.Add("Cookie", cookies);

        var html = await (await _client.SendAsync(req)).Content.ReadAsStringAsync();

        var root = html[..html.IndexOf("<head>", StringComparison.Ordinal)];
        Assert.Contains(expected ?? "<html", root, StringComparison.Ordinal);
        Assert.Equal(marked == "auto", root.Contains("data-text-auto", StringComparison.Ordinal));
        Assert.Equal(expected?.Contains("data-text=", StringComparison.Ordinal) == true, root.Contains("data-text=", StringComparison.Ordinal));
        Assert.Contains("text=auto&amp;", html, StringComparison.Ordinal);
        Assert.Contains($"text={marked}&amp;returnUrl=%2Fprofile%3Fsheet%3Ddarstellung\" class=\"segmented__item\" aria-current=\"page\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WithoutCookie_HasNoTextAttribute()
    {
        var html = await (await _client.GetAsync(new Uri("/profile", UriKind.Relative))).Content.ReadAsStringAsync();

        Assert.DoesNotContain("data-text=", html, StringComparison.Ordinal);
        Assert.DoesNotContain("text=auto&amp;", html, StringComparison.Ordinal);
        Assert.Contains("text=normal&amp;returnUrl=%2Fprofile%3Fsheet%3Ddarstellung\" class=\"segmented__item\" aria-current=\"page\"", html, StringComparison.Ordinal);
    }
}
