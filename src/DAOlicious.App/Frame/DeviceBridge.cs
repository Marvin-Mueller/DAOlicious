using DAOlicious.Web.Localization;
using Microsoft.JSInterop;

namespace DAOlicious.App.Frame;

/// <summary>
/// What the content may ask of the device (ADR 0088, point 1): share sheet, haptics and a native
/// confirmation. Called by <c>wwwroot/device.js</c>, which stands behind the web platform's own
/// functions, and directly by the app's own code.
/// </summary>
/// <param name="texts">The word for "Cancel" in the device's language.</param>
public sealed class DeviceBridge(Texts texts)
{
    /// <summary>Opens the system's share sheet.</summary>
    /// <param name="title">What is shared, may be empty.</param>
    /// <param name="text">The text, may be empty when there is a link.</param>
    /// <param name="link">The link, may be empty when there is text.</param>
    /// <param name="x">Left edge of the tapped button; iPad and Mac point their popover at it.</param>
    /// <param name="y">Its top edge.</param>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    [JSInvokable]
    public Task ShareAsync(string title, string text, string link, double x, double y, double width, double height) =>
        Share.Default.RequestAsync(new ShareTextRequest
        {
            Title = title,
            Text = text.Length > 0 ? text : null,
            Uri = link.Length > 0 ? link : null,
            PresentationSourceBounds = OnScreen(new Rect(x, y, width, height)),
        });

    /// <summary>Lets the device tap back, where it can.</summary>
    /// <param name="strong">True to ask for attention (a finished timer), false for a tick.</param>
    [JSInvokable]
    public void Vibrate(bool strong)
    {
        // A single tap is easy to miss when the phone lies on the counter.
        if (strong && Vibration.Default.IsSupported)
        {
            Vibration.Default.Vibrate(TimeSpan.FromSeconds(1));
        }
        else if (HapticFeedback.Default.IsSupported)
        {
            HapticFeedback.Default.Perform(HapticFeedbackType.Click);
        }
    }

    /// <summary>A firmer tap than a tick: what was chosen changed a verdict.</summary>
    public void VerdictChanged()
    {
        if (HapticFeedback.Default.IsSupported)
        {
            HapticFeedback.Default.Perform(HapticFeedbackType.LongPress);
        }
    }

    /// <summary>Asks before something is removed, the way the system does.</summary>
    /// <param name="title">What is removed.</param>
    /// <param name="hint">What that means, may be empty.</param>
    /// <param name="accept">The button that does it.</param>
    /// <returns>True when the person agreed.</returns>
    [JSInvokable]
    public async Task<bool> ConfirmAsync(string title, string hint, string accept)
    {
        var cancel = texts["Common.Cancel"];
#if ANDROID
        // Android shortens a long title, only the message wraps and scrolls.
        return await Shell.Current.DisplayAlertAsync(title, hint, accept, cancel);
#else
        return await Shell.Current.DisplayActionSheetAsync(hint.Length > 0 ? hint : title, cancel, accept) == accept;
#endif
    }

    private static Rect OnScreen(Rect inContent) =>
#if IOS || MACCATALYST
        AppleFrame.OnScreen(inContent);
#else
        inContent;
#endif
}
