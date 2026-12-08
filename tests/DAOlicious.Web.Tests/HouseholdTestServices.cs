using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Household services from outside a request (ADR 0036: they are scoped to the request's household).</summary>
internal static class HouseholdTestServices
{
    /// <summary>A service of the household <c>home</c>, as a request without the agent key gets it.</summary>
    public static T OfHome<T>(this IServiceProvider services)
        where T : notnull
    {
        using var scope = services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<T>();
    }
}
