using DAOlicious.Web.Localization;
using DAOlicious.Web.Reminders;

namespace DAOlicious.Web.Import;

/// <summary>
/// The push a background import sends to the device that started it when it ends (only a device
/// with reminders on has a subscription, ADR 0049): "Rezept gelesen", "Rezept importiert" or
/// what went wrong. Tapping it opens the job's status page, which leads on to the draft or recipe.
/// </summary>
public static class ImportDonePush
{
    /// <summary>Tag of the notification: a newer import replaces an older one still on screen.</summary>
    public const string Tag = "dao-import";

    /// <summary>Sends the push for a finished background import; does nothing without a device to tell.</summary>
    public static async Task SendAsync(IServiceProvider services, ImportJob job, ImportOutcome outcome, string? draftTitle, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(outcome);
        if (!job.IsBackgroundImport || job.PushTo is not { } id || job.PushOrigin is not { } origin
            || services.GetService<PushKeys>() is not { IsConfigured: true } || services.GetService<WebPushSender>() is not { } sender)
        {
            return;
        }

        var store = job.HouseholdId is null
            ? services.GetService<ReminderStore>()
            : services.GetService<Household.HouseholdRegistry>()?.Find(job.HouseholdId)?.Reminders;
        if (store?.All().FirstOrDefault(s => s.Id == id) is not { } subscription
            || PushEndpoint.From(subscription.Endpoint, subscription.P256dh, subscription.Auth) is not { } device)
        {
            return;
        }

        var texts = Texts.For(UiLanguage.Find(subscription.Language) ?? UiLanguage.German);
        if (await sender.SendAsync(device, Message(job, outcome, draftTitle, texts), origin, ct).ConfigureAwait(false) == PushOutcome.Gone)
        {
            store.Drop(subscription.Id);
        }
    }

    /// <summary>What the notification says.</summary>
    public static PushMessage Message(ImportJob job, ImportOutcome outcome, string? draftTitle, Texts t)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(t);
        var url = $"/import/status/{job.Id}";
        if (!outcome.IsSuccess)
        {
            return new PushMessage(t["Import.Push.Failed"], t.Text(outcome.Message), url, Tag);
        }

        var name = draftTitle is { Length: > 0 } title ? title : t["Draft.Open.Untitled"];
        return job.Kind == ImportJobKind.ExtractDraft
            ? new PushMessage(t["Import.Push.Draft"], t["Import.Push.Draft.Text", name], url, Tag)
            : new PushMessage(t["Import.Push.Recipe"], t["Import.Push.Recipe.Text"], url, Tag);
    }
}
