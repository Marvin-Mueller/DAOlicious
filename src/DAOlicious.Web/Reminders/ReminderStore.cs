using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Reminders;

/// <summary>
/// The household's push subscriptions for the daily reminder (docs/plans/reminders.md, ADR 0049)
/// in <c>reminders.json</c> in the household folder (ADR 0027; in the backup, export and restore).
/// One entry per device and account: a device that subscribes again replaces its entry.
/// </summary>
public sealed class ReminderStore(HouseholdFolder household)
{
    /// <summary>File name in the household folder.</summary>
    public const string FileName = "reminders.json";

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<ReminderSubscription> _file = household.ListFile<ReminderSubscription>(FileName);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>Every subscription.</summary>
    public IReadOnlyList<ReminderSubscription> All()
    {
        lock (_gate)
        {
            return Load();
        }
    }

    /// <summary>The subscription with this id if it belongs to <paramref name="accountId"/>, else null.</summary>
    public ReminderSubscription? Find(string? id, string accountId)
    {
        lock (_gate)
        {
            return Load().FirstOrDefault(s => s.Id == id && s.AccountId == accountId);
        }
    }

    /// <summary>
    /// Adds or updates the device's subscription (same endpoint) for the account and returns it.
    /// A device that changes hands keeps one entry: the endpoint belongs to the device.
    /// </summary>
    public ReminderSubscription Save(
        string accountId, PushEndpoint endpoint, int hour, IReadOnlyList<ReminderKind> kinds, string language, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountId);
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(kinds);
        ReminderSubscription? result = null;
        Change(all =>
        {
            var index = all.FindIndex(s => s.Endpoint == endpoint.Url);
            var kept = index < 0 ? null : all[index];
            result = new ReminderSubscription(
                kept?.Id ?? StoreText.NewId(), accountId, endpoint.Url, endpoint.P256dh, endpoint.Auth,
                ReminderHours.Clean(hour), [.. kinds.Distinct()], language, kept?.CreatedAt ?? now,
                kept?.AccountId == accountId ? kept.LastSentDay : null);
            if (index < 0)
            {
                all.Add(result);
            }
            else
            {
                all[index] = result;
            }
        });
        return result!;
    }

    /// <summary>Removes the subscription with this id if it belongs to the account.</summary>
    public bool Remove(string? id, string accountId)
    {
        var removed = false;
        Change(all => removed = all.RemoveAll(s => s.Id == id && s.AccountId == accountId) > 0);
        return removed;
    }

    /// <summary>Removes a subscription the push service no longer knows (404/410) or whose account is gone.</summary>
    public void Drop(string id) => Change(all => all.RemoveAll(s => s.Id == id));

    /// <summary>Marks the subscription's reminder of <paramref name="day"/> as sent: one per day.</summary>
    public void MarkSent(string id, DateOnly day) => Change(all =>
    {
        var index = all.FindIndex(s => s.Id == id);
        if (index >= 0)
        {
            all[index] = all[index] with { LastSentDay = day };
        }
    });

    private void Change(Action<List<ReminderSubscription>> change)
    {
        lock (_gate)
        {
            var all = Load();
            change(all);
            _file.Save(all);
        }
    }

    private List<ReminderSubscription> Load() =>
        _file.Load(s => !string.IsNullOrWhiteSpace(s.Id) && !string.IsNullOrWhiteSpace(s.AccountId) && PushEndpoint.IsValidUrl(s.Endpoint))
            ?.ToList() ?? [];
}

/// <summary>One device's daily reminder.</summary>
/// <param name="Id">Own id (also the device's cookie value).</param>
/// <param name="AccountId">The account that switched it on; its person gets the lines.</param>
/// <param name="Endpoint">The push service URL of the device.</param>
/// <param name="P256dh">The device's public key (base64url).</param>
/// <param name="Auth">The device's auth secret (base64url).</param>
/// <param name="Hour">Local hour of the household at which it is sent (<see cref="ReminderHours.Choices"/>).</param>
/// <param name="Kinds">What it reminds of.</param>
/// <param name="Language">UI language code of the device when it was switched on.</param>
/// <param name="CreatedAt">When it was switched on.</param>
/// <param name="LastSentDay">The household day the last reminder went out, or null.</param>
public sealed record ReminderSubscription(
    string Id,
    string AccountId,
    string Endpoint,
    string P256dh,
    string Auth,
    int Hour,
    IReadOnlyList<ReminderKind> Kinds,
    string Language,
    DateTimeOffset CreatedAt,
    DateOnly? LastSentDay = null);

/// <summary>A device's push endpoint and keys as the browser's <c>PushSubscription</c> gives them.</summary>
/// <param name="Url">The endpoint (https).</param>
/// <param name="P256dh">The device's public key (base64url, 65 bytes uncompressed).</param>
/// <param name="Auth">The device's auth secret (base64url, 16 bytes).</param>
public sealed record PushEndpoint(string Url, string P256dh, string Auth)
{
    /// <summary>The endpoint and keys, or null when one is missing or malformed.</summary>
    public static PushEndpoint? From(string? url, string? p256dh, string? auth)
    {
        return IsValidUrl(url) && PushBase64.TryDecode(p256dh) is [4, ..] key && key.Length == 65
            && PushBase64.TryDecode(auth) is { Length: 16 }
            ? new(url!, p256dh!, auth!)
            : null;
    }

    /// <summary>
    /// The browsers' push services (ADR 0049): Apple (Safari, the iPhone home-screen app), Google
    /// (Chrome, Android), Mozilla (Firefox) and Microsoft (Edge). The server only ever posts to one of
    /// these, so a forged form can never make it call an arbitrary host.
    /// </summary>
    public static readonly IReadOnlyList<string> PushHosts =
        ["push.apple.com", "fcm.googleapis.com", "android.googleapis.com", "push.services.mozilla.com", "notify.windows.com"];

    /// <summary>Only https endpoints of reasonable length on a known push service (<see cref="PushHosts"/>, or a subdomain of one).</summary>
    public static bool IsValidUrl(string? url) =>
        url is { Length: > 0 and <= 1024 }
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && string.IsNullOrEmpty(uri.UserInfo)
        && IsPushHost(uri.IdnHost);

    private static bool IsPushHost(string host) =>
        PushHosts.Any(h => host.Equals(h, StringComparison.OrdinalIgnoreCase)
            || host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase));
}

/// <summary>The hours a reminder can be sent at (docs/plans/reminders.md, design point 4).</summary>
public static class ReminderHours
{
    /// <summary>The choices, in the household's time zone.</summary>
    public static IReadOnlyList<int> Choices { get; } = [7, 12, 17, 20];

    /// <summary>The default: late afternoon, before shopping and before the evening's thawing.</summary>
    public const int Default = 17;

    /// <summary>The hour if it is one of the choices, else the default.</summary>
    public static int Clean(int hour) => Choices.Contains(hour) ? hour : Default;
}
