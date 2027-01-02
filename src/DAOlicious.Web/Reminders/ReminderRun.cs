using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using DAOlicious.Web.Planning;

namespace DAOlicious.Web.Reminders;

/// <summary>
/// One wake-up of the reminders (ADR 0049): the scheduled workflow calls
/// <c>POST /ops/reminders</c> every 30 minutes, which wakes the suspended machine; this sends
/// every reminder that is due in every kept household and returns. Reads stored data only
/// (<see cref="ReminderDigest"/>); nothing runs between wake-ups.
/// </summary>
public sealed partial class ReminderRun(HouseholdRegistry households, Accounts.AccountStore accounts, WebPushSender sender, ILogger<ReminderRun> log)
{
    private const int Noon = 12;

    /// <summary>Sends what is due now; the counts carry no ids, names or content.</summary>
    /// <param name="context">The ops request: each household is pinned to it in turn, so its stores and recipes resolve as in a page.</param>
    /// <param name="ct">Cancellation.</param>
    public async Task<ReminderRunResult> RunAsync(HttpContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        var subject = $"{context.Request.Scheme}://{context.Request.Host}";
        int due = 0, sent = 0, gone = 0, failed = 0, quiet = 0;
        foreach (var household in households.Kept)
        {
            HouseholdRegistry.Pin(context, household);
            var services = context.RequestServices;
            var store = services.GetRequiredService<ReminderStore>();
            var subscriptions = store.All();
            if (subscriptions.Count == 0)
            {
                continue;
            }

            var audiences = services.GetRequiredService<AudienceResolver>();
            var now = audiences.LocalNow();
            var today = DateOnly.FromDateTime(now);
            var members = accounts.OfHousehold(household.Id);
            foreach (var subscription in subscriptions.Where(s => ReminderDue.IsDue(s, now)))
            {
                due++;
                var person = members.FirstOrDefault(a => a.Id == subscription.AccountId)?.ProfileId;
                if (person is null || !audiences.People.Any(p => p.Id == person))
                {
                    // The account left the household or lost its person: nobody to remind.
                    store.Drop(subscription.Id);
                    gone++;
                    continue;
                }

                var texts = Texts.For(UiLanguage.Find(subscription.Language) ?? UiLanguage.German);
                var lines = (Lines(services, audiences, today, person, texts.Language.Content) with
                {
                    // In the morning for the same day, later for the next: then nobody has left yet. A household
                    // that switched shopping off sees no chips on the start page, so it hears nothing either.
                    Take = services.GetRequiredService<FeatureAreaStore>().Shows(FeatureArea.Shopping)
                        ? services.GetRequiredService<Departure>().On(now.Hour < Noon ? today : today.AddDays(1))
                        : null,
                }).Only(subscription.Kinds);
                if (lines.IsEmpty)
                {
                    // Nothing to do today, so no push; checked again on the next wake-up within the window.
                    quiet++;
                    continue;
                }

                var device = PushEndpoint.From(subscription.Endpoint, subscription.P256dh, subscription.Auth);
                var outcome = device is null
                    ? PushOutcome.Gone
                    : await sender.SendAsync(device, ReminderText.Message(lines, today, texts), subject, ct).ConfigureAwait(false);
                if (outcome == PushOutcome.Sent)
                {
                    store.MarkSent(subscription.Id, today);
                    sent++;
                }
                else if (outcome == PushOutcome.Gone)
                {
                    store.Drop(subscription.Id);
                    gone++;
                }
                else
                {
                    failed++;
                }
            }
        }

        if (failed > 0)
        {
            LogFailed(log, failed, due);
        }

        return new ReminderRunResult(due, sent, quiet, gone, failed);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reminders: {Failed} of {Due} due could not be sent")]
    private static partial void LogFailed(ILogger logger, int failed, int due);

    /// <summary>The digest for one person of the pinned household: meals whose party includes them.</summary>
    private static ReminderLines Lines(IServiceProvider services, AudienceResolver audiences, DateOnly today, string person, ContentLanguage language)
    {
        var recipes = services.GetRequiredService<IRecipeQuery>();
        var plan = services.GetRequiredService<MealPlanStore>().GetAll();
        var pantry = services.GetRequiredService<PantryStore>().All();
        bool Sensitive(PlannedMeal m)
        {
            return audiences.Resolve(m.AudienceKey).Settings.Any(s => s.HistamineActive);
        }

        bool Concerns(PlannedMeal m)
        {
            return audiences.Resolve(m.AudienceKey).People.Any(p => p.Id == person);
        }
        return ReminderDigest.For(plan, today, Sensitive, m => recipes.GetById(m.RecipeId, language), pantry, Concerns);
    }
}

/// <summary>When a subscription's reminder is due (docs/plans/reminders.md, design point 4).</summary>
public static class ReminderDue
{
    /// <summary>
    /// Hours after the chosen one in which a late wake-up still sends (the machine or the
    /// workflow may be late); later than that the day's reminder is skipped, not sent at night.
    /// </summary>
    public const int WindowHours = 3;

    /// <summary>True when the household's local time is in the subscription's window and nothing went out today.</summary>
    public static bool IsDue(ReminderSubscription subscription, DateTime localNow)
    {
        ArgumentNullException.ThrowIfNull(subscription);
        var today = DateOnly.FromDateTime(localNow);
        return subscription.LastSentDay != today
            && localNow.Hour >= subscription.Hour
            && localNow.Hour < subscription.Hour + WindowHours;
    }
}

/// <summary>What one wake-up did (for the workflow's log and the ops status).</summary>
/// <param name="Due">Subscriptions in their window.</param>
/// <param name="Sent">Pushes taken by the push service.</param>
/// <param name="Quiet">Due but nothing to say.</param>
/// <param name="Gone">Subscriptions removed (device unsubscribed, account gone).</param>
/// <param name="Failed">Pushes that failed and are tried again on the next wake-up.</param>
public sealed record ReminderRunResult(int Due, int Sent, int Quiet, int Gone, int Failed);
