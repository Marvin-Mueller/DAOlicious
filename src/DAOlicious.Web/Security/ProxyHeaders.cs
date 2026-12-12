using Microsoft.AspNetCore.HttpOverrides;

namespace DAOlicious.Web.Security;

/// <summary>
/// The app runs behind Fly.io's proxy, which ends TLS and forwards plain HTTP with
/// <c>X-Forwarded-Proto: https</c>. Without taking that over, the request looks like
/// <c>http</c>: Blazor's <c>NavigateTo</c> after a form post then answers with an absolute
/// <c>http://</c> redirect, which the browser refuses to follow from the https page (mixed
/// content), so the import started but the page said "check the connection".
/// </summary>
public static class ProxyHeaders
{
    /// <summary>Takes the scheme from <c>X-Forwarded-Proto</c> (first in the pipeline).</summary>
    public static IApplicationBuilder UseProxyScheme(this IApplicationBuilder app)
    {
        var options = new ForwardedHeadersOptions
        {
            // Only the scheme: client addresses stay as they are (login throttle, ADR 0038).
            ForwardedHeaders = ForwardedHeaders.XForwardedProto,
            // Fly's proxy addresses are not fixed; the machine is only reachable through it.
            ForwardLimit = 1,
        };
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        return app.UseForwardedHeaders(options);
    }
}
