namespace DAOlicious.Web.Tests;

/// <summary>
/// Behind the hosting proxy the app is reached over https but sees http: a form that moves on
/// with NavigateTo must still redirect to https, or the browser refuses to follow (mixed content).
/// </summary>
public sealed class ProxySchemeTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task FormRedirect_BehindProxy_StaysOnHttps()
    {
        var token = await _host.TokenAsync("/import");
        using var form = new FormUrlEncodedContent(
            [new("__RequestVerificationToken", token), new("_handler", "own-recipe")]);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/import", UriKind.Relative)) { Content = form };
        request.Headers.Add("X-Forwarded-Proto", "https");

        using var response = await _host.Client.SendAsync(request);

        Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(Uri.UriSchemeHttps, response.Headers.Location?.Scheme);
        Assert.StartsWith("/import/entwurf/", response.Headers.Location?.AbsolutePath, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FormRedirect_WithoutProxy_KeepsTheRequestScheme()
    {
        var token = await _host.TokenAsync("/import");

        using var response = await _host.PostAsync("/import", token, ("_handler", "own-recipe"));

        Assert.Equal(Uri.UriSchemeHttp, response.Headers.Location?.Scheme);
    }
}
