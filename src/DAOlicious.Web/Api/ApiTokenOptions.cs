namespace DAOlicious.Web.Api;

/// <summary>
/// Shared-secret token for the Verdict API.
/// Bound from config section <c>Daolicious:Api</c>.
///
/// Set the real value via User Secrets or appsettings.Development.json —
/// never commit a real secret to the repository.
/// </summary>
public sealed class ApiTokenOptions
{
    /// <summary>
    /// The shared secret that callers must supply in the <c>X-DAO-Token</c> header.
    /// An empty or null value means "no token configured" — the API will reject all
    /// requests with 401 to prevent an accidentally open endpoint.
    /// </summary>
    public string Token { get; set; } = string.Empty;
}
