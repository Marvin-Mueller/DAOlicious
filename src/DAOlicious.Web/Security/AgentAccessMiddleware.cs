using System.Security.Claims;

namespace DAOlicious.Web.Security;

/// <summary>
/// Machine access for automated checks from the cloud (ADR 0038): a request that carries the
/// household's agent key in <see cref="Header"/> is let in as the agent, read-only and only on
/// the paths in <see cref="IsOpenToAgent"/>. Everything else with the header is refused, so a
/// leaked key never reaches personal data. Runs before <see cref="SitePasswordMiddleware"/>.
/// </summary>
public sealed class AgentAccessMiddleware(
    RequestDelegate next, LoginThrottle throttle, Accounts.AccountStore accounts)
{
    /// <summary>Request header with the agent key (the cloud proxy adds it, ADR 0038).</summary>
    public const string Header = "X-DAO-Agent";

    /// <summary>Authentication type of the agent's identity.</summary>
    public const string AuthenticationType = "agent";

    /// <summary>
    /// What the agent key opens. Stage 1 (Marvin, 2026-12-08): only the ops status, until the
    /// agent gets a demo household of its own.
    /// </summary>
    public static bool IsOpenToAgent(PathString path) =>
        path.Equals("/ops/status", StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the request was let in with the agent key.</summary>
    public static bool IsAgent(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.User.Identity is { IsAuthenticated: true, AuthenticationType: AuthenticationType };
    }

    /// <summary>Checks the agent key when the header is present; without it nothing changes.</summary>
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var key = context.Request.Headers[Header].ToString();
        if (key.Length == 0)
        {
            return next(context);
        }

        var client = LoginThrottle.ClientKey(context);
        if (throttle.RetryAfterSeconds(client) is { } retryAfter)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Task.CompletedTask;
        }

        if (!accounts.IsAgentKey(key))
        {
            throttle.RecordFailure(client);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        throttle.RecordSuccess(client);
        var method = context.Request.Method;
        if (!(HttpMethods.IsGet(method) || HttpMethods.IsHead(method)) || !IsOpenToAgent(context.Request.Path))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, "agent"), new Claim(ClaimTypes.Role, AuthenticationType)],
            AuthenticationType));
        return next(context);
    }
}
