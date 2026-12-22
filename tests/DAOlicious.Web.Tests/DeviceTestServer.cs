using System.Net;
using DAOlicious.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>The way to the server: can be gone, lose the answers or fail on one route.</summary>
internal sealed class DeviceNetwork : DelegatingHandler
{
    public const string Unreadable = "unlesbar";

    public bool Offline { get; set; }

    public bool LoseAnswers { get; set; }

    public string? Broken { get; set; }

    public List<string> Requests { get; } = [];

    public List<string?> Tokens { get; } = [];

    public Action<string>? OnRequest { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        Requests.Add(path);
        Tokens.Add(request.Headers.Authorization?.Parameter);
        OnRequest?.Invoke(path);
        if (Offline)
        {
            throw new HttpRequestException("offline");
        }

        if (Broken is { } broken && path.Contains(broken, StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        }

        if (request.Content is { } content && await content.ReadAsStringAsync(cancellationToken) is var body
            && body.Contains(Unreadable, StringComparison.Ordinal))
        {
            request.Content = new StringContent(
                body.Replace("\"Meal\"", "\"Snack\"", StringComparison.Ordinal), System.Text.Encoding.UTF8, "application/json");
        }

        var answer = await base.SendAsync(request, cancellationToken);
        if (LoseAnswers && request.Method == HttpMethod.Post)
        {
            answer.Dispose();
            throw new HttpRequestException("connection reset");
        }

        return answer;
    }
}

/// <summary>The real server over a temporary household, as the native app meets it.</summary>
internal sealed class DeviceTestServer(string dir, IRecipeQuery query) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
            .UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"))
            .UseSetting("Daolicious:Auth:Password", "geheim")
            .ConfigureServices(services =>
            {
                _ = services.RemoveAll<IRecipeQuery>();
                _ = services.AddSingleton(query);
                // As in production: only the development server throws on a body it cannot read.
                _ = services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
            });
}
