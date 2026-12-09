namespace DAOlicious.Web.Reminders;

/// <summary>Registers the daily reminder (ADR 0049): keys, sender, the wake-up run and its health.</summary>
public static class ReminderSetup
{
    /// <summary>Adds the reminder services; without the VAPID secret they stay inactive.</summary>
    public static IServiceCollection AddReminders(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        // Built by the container, so it is disposed with it.
        _ = services.AddSingleton(_ => PushKeys.From(configuration));
        _ = services.AddHttpClient(WebPushSender.ClientName, c => c.Timeout = TimeSpan.FromSeconds(10));
        _ = services.AddSingleton<WebPushSender>();
        _ = services.AddSingleton<ReminderHealth>();
        _ = services.AddTransient<ReminderRun>();
        return services;
    }
}
