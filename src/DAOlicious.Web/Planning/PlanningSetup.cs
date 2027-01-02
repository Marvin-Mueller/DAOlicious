using DAOlicious.Web.Guests;

namespace DAOlicious.Web.Planning;

/// <summary>Registers what the week plan needs around meals (guests, votes) and maps its endpoints.</summary>
public static class PlanningSetup
{
    /// <summary>Adds the guest host and the guests' votes.</summary>
    public static IServiceCollection AddPlanning(this IServiceCollection services)
    {
        _ = services.AddTransient<GuestHost>();
        _ = services.AddTransient<VoteGuests>();
        _ = services.AddTransient<PaperRecipes>();
        _ = services.AddTransient<MenuBookletBuilder>();
        _ = services.AddTransient<WeekFiller>();
        _ = services.AddTransient<Evening>();
        _ = services.AddTransient<EveningRefit>();
        return services;
    }

    /// <summary>Maps the week plan, the household's votes and the guests' invitations.</summary>
    public static IEndpointRouteBuilder MapPlanningArea(this IEndpointRouteBuilder app)
    {
        _ = app.MapMealPlanEndpoints();
        _ = app.MapVoteEndpoints();
        _ = app.MapGuestEndpoints();
        _ = app.MapEveningEndpoints();
        _ = app.MapSavedMenuEndpoints();
        _ = app.MapMenuDesignEndpoints();
        return app;
    }
}
