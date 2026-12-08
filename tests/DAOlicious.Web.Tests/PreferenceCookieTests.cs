using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>Every preference cookie carries the same safe attributes.</summary>
public sealed class PreferenceCookieTests
{
    private static string SetCookie(bool https, TimeSpan? maxAge = null)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.IsHttps = https;
        PreferenceCookie.Append(ctx, "dao-test", "ok", maxAge);
        return ctx.Response.Headers.SetCookie.ToString();
    }

    [Fact]
    public void Append_IsHttpOnlyLaxAndLivesFourHundredDays()
    {
        var header = SetCookie(https: true);

        Assert.StartsWith("dao-test=ok", header, StringComparison.Ordinal);
        Assert.Contains("httponly", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("max-age=34560000", header, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Append_IsNotSecureOverPlainHttp()
    {
        Assert.DoesNotContain("secure", SetCookie(https: false), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Append_TakesAnOwnLifetime()
    {
        Assert.Contains("max-age=31536000", SetCookie(https: true, TimeSpan.FromDays(365)), StringComparison.OrdinalIgnoreCase);
    }
}
