namespace DAOlicious.Web.Roadmap;

/// <summary>
/// Registers the roadmap page's source: backlog and open pull requests of the public
/// repository, read anonymously and cached (ADR 0022). Never on the rating path.
/// </summary>
public static class RoadmapSetup
{
    /// <summary>Adds the options from <c>Daolicious:Roadmap</c>, the GitHub client and the source.</summary>
    public static IServiceCollection AddRoadmap(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var options = new RoadmapOptions();
        configuration.GetSection("Daolicious:Roadmap").Bind(options);
        _ = services.AddSingleton(options);
        _ = services.AddHttpClient(RoadmapSource.ClientName, c =>
        {
            c.Timeout = TimeSpan.FromSeconds(5);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("DAOlicious-roadmap");
            c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        });
        _ = services.AddSingleton<RoadmapSource>();
        return services;
    }
}
