using System.Text.Json;
using System.Text.Json.Serialization;

namespace DAOlicious.Web.Recipes;

/// <summary>A time named in a step, which the watch can start as a timer.</summary>
/// <param name="Text">The time as the step says it, e.g. "10 minutes".</param>
/// <param name="Label">The label the running timer gets; the watch finds it by this.</param>
/// <param name="Spoken">What the button does, for VoiceOver.</param>
public sealed record WatchTime(string Text, string Label, string Spoken);

/// <summary>An ingredient of a step.</summary>
/// <param name="Text">Amount and name as the page shows them.</param>
/// <param name="Note">What to use instead or to watch out for; null = tolerable as it is.</param>
/// <param name="Warn">True when nothing sensible replaces it.</param>
public sealed record WatchLine(string Text, string? Note, bool Warn);

/// <summary>One screen of the cooking mode.</summary>
/// <param name="Label">Where in the recipe it is, e.g. "Step 2 of 7".</param>
/// <param name="Text">The step; empty on the first screen, which only lays out the ingredients.</param>
/// <param name="Note">A remark on the step; null = none.</param>
/// <param name="Times">The times named in it.</param>
/// <param name="Lines">The ingredients it needs.</param>
public sealed record WatchStep(
    string Label, string Text, string? Note, IReadOnlyList<WatchTime> Times, IReadOnlyList<WatchLine> Lines);

/// <summary>The recipe being cooked, as <c>wwwroot/watch-link.js</c> reads it off the page.</summary>
/// <param name="Recipe">The recipe's id.</param>
/// <param name="Title">Its title.</param>
/// <param name="Step">The screen the phone shows.</param>
/// <param name="Steps">All screens, so the watch can turn them without the phone.</param>
public sealed record WatchCooking(string Recipe, string Title, int Step, IReadOnlyList<WatchStep> Steps);

/// <summary>The words around the recipe. The watch gets them from the phone, so both speak the same language.</summary>
/// <param name="Timers">Heading of the running timers.</param>
/// <param name="Done">A timer that is over.</param>
/// <param name="Plus">One more minute.</param>
/// <param name="Cancel">Ends a running timer.</param>
/// <param name="Dismiss">Puts a finished timer away.</param>
/// <param name="NoPhone">Why no timer can be started right now.</param>
/// <param name="Empty">What the watch shows while nothing is being cooked.</param>
public sealed record WatchWords(string Timers, string Done, string Plus, string Cancel, string Dismiss, string NoPhone, string Empty);

/// <summary>
/// Everything the watch app shows, sent as a whole on every change. The Swift side is
/// <c>native/apple/Watch/DAOliciousWatch/CookState.swift</c>; a sample both sides read keeps them alike.
/// </summary>
/// <param name="At">When it was put together, in milliseconds since 1970 (UTC): the newest one counts.</param>
/// <param name="Cooking">The recipe being cooked; null = none.</param>
/// <param name="Timers">The timers, finished ones until they are dismissed.</param>
/// <param name="Words">The words around it.</param>
/// <param name="Accent">The app's accent colour on dark, the only ground a watch has.</param>
public sealed partial record WatchState(
    long At, WatchCooking? Cooking, IReadOnlyList<CookAlarm> Timers, WatchWords Words, string Accent)
{
    /// <summary>Writes what is sent to the watch.</summary>
    public string Write() => JsonSerializer.Serialize(this, WatchJson.Default.WatchState);

    /// <summary>Reads what the page says about its recipe; null when it cooks none or cannot be read.</summary>
    /// <param name="json">The page's answer.</param>
    public static WatchCooking? ReadCooking(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(json, WatchJson.Default.WatchCooking);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Source generated: the app is trimmed, reflection would find nothing.</summary>
    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
    [JsonSerializable(typeof(WatchState))]
    [JsonSerializable(typeof(WatchCooking))]
    private sealed partial class WatchJson : JsonSerializerContext;
}
