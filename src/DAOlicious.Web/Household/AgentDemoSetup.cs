namespace DAOlicious.Web.Household;

/// <summary>Registers the agent's demo household (ADR 0038 stage 2): rebuilt after every start, production only.</summary>
public static class AgentDemoSetup
{
    /// <summary>Adds the options from <c>Daolicious:AgentDemo</c> and the start-up service that builds it.</summary>
    public static IServiceCollection AddAgentDemo(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _ = services.Configure<AgentDemoOptions>(configuration.GetSection("Daolicious:AgentDemo"));
        _ = services.AddHostedService<AgentDemoHousehold>();
        return services;
    }
}
