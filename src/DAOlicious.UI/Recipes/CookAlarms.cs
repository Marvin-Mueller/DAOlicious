using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Web.Navigation;

namespace DAOlicious.Web.Recipes;

/// <summary>A running cooking timer the device has to ring for.</summary>
/// <param name="Id">The timer's id from <c>js/cooking.js</c>.</param>
/// <param name="Label">What it is for, e.g. "10 minutes, step 3".</param>
/// <param name="End">When it ends, in milliseconds since 1970 (UTC), as JavaScript counts.</param>
/// <param name="Url">The step that started it, opened by a tap on the notification.</param>
public sealed record CookAlarm(string Id, string Label, long End, string Url);

/// <summary>What the device has to do so that its alarms match the running timers.</summary>
/// <param name="Cancel">Timers whose alarm or shown notification goes away.</param>
/// <param name="Set">Alarms to set.</param>
/// <param name="Known">What the device knows afterwards.</param>
public sealed record CookAlarmChanges(IReadOnlyList<CookAlarm> Cancel, IReadOnlyList<CookAlarm> Set, IReadOnlyList<CookAlarm> Known);

/// <summary>
/// Which cooking timers ring as a system notification in the native app. The page keeps the timers
/// and tells the whole list on every change; this compares it with what the device already knows.
/// </summary>
public static partial class CookAlarms
{
    private static readonly string[] TimerPages = ["/recipe/{Id}", "/recipe/{Id}/cook"];

    /// <summary>Compares the running timers with the alarms set so far.</summary>
    /// <param name="known">The alarms the device knows, also ones that already rang.</param>
    /// <param name="running">The page's timers, finished ones until they are dismissed.</param>
    /// <param name="now">The current time in milliseconds since 1970 (UTC).</param>
    public static CookAlarmChanges Plan(IReadOnlyList<CookAlarm> known, IReadOnlyList<CookAlarm> running, long now)
    {
        ArgumentNullException.ThrowIfNull(known);
        ArgumentNullException.ThrowIfNull(running);

        // A timer that got another minute has a new end: its old alarm goes, also one already on screen.
        var cancel = known.Where(alarm => !running.Contains(alarm)).ToList();
        var set = running.Where(alarm => alarm.End > now && !known.Contains(alarm)).ToList();
        return new(cancel, set, [.. running.Where(alarm => alarm.End > now || known.Contains(alarm))]);
    }

    /// <summary>
    /// True when the page shows its finished timer itself, so the notification only needs to be heard.
    /// </summary>
    /// <param name="path">The route on screen, null when there is none.</param>
    public static bool ShownOn(string? path) =>
        path is not null && AppRoutes.Find(path) is { } route && TimerPages.Contains(route.Template);

    /// <summary>
    /// The name of one ring for a system that only takes UUIDs. It changes with the end, so a timer that got
    /// another minute never meets its old alarm while the system is still taking that away.
    /// </summary>
    /// <param name="alarm">The timer.</param>
    public static Guid Key(CookAlarm alarm)
    {
        ArgumentNullException.ThrowIfNull(alarm);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{alarm.Id}/{alarm.End}")));
        return new Guid(hash.AsSpan(0, 16));
    }

    /// <summary>Reads a list written by <see cref="Write"/> or by the page. An unreadable one is empty.</summary>
    /// <param name="json">The list, may be empty.</param>
    public static IReadOnlyList<CookAlarm> Read(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize(json, AlarmJson.Default.IReadOnlyListCookAlarm) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Writes a list so that it survives the end of the app.</summary>
    /// <param name="alarms">The alarms.</param>
    public static string Write(IReadOnlyList<CookAlarm> alarms) => JsonSerializer.Serialize(alarms, AlarmJson.Default.IReadOnlyListCookAlarm);

    /// <summary>Source generated: the app is trimmed, reflection would find nothing.</summary>
    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
    [JsonSerializable(typeof(IReadOnlyList<CookAlarm>))]
    private sealed partial class AlarmJson : JsonSerializerContext;
}
