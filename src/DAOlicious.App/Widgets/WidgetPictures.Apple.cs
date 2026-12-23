#if IOS && APP_SCREENS
using System.Globalization;
using System.Runtime.InteropServices;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Widgets;

namespace DAOlicious.App.Widgets;

/// <summary>
/// The extension's own views with made-up content over the whole screen, for <c>scripts/app-screens.sh</c>:
/// placing real widgets takes somebody to drag them. Store builds do not contain this.
/// </summary>
internal static partial class WidgetPictures
{
    /// <summary>Shows the widgets when the address is one of theirs.</summary>
    /// <param name="path">The address the app was started with.</param>
    /// <returns>False for a page of the app.</returns>
    public static bool Show(string path)
    {
        if (path is not (WidgetSamples.Path or WidgetSamples.SmallPath))
        {
            return false;
        }

        var tight = path == WidgetSamples.SmallPath;
        var texts = tight ? Texts.For(UiLanguage.German) : IPlatformApplication.Current!.Services.GetRequiredService<Texts>();
        var glance = tight ? WidgetSamples.LongQuantity(WidgetSamples.Tight(texts)) : WidgetSamples.Usual(texts);
        Draw(PhoneGlance.Of(glance, texts).Write(), glance.Dishes[0].Day.ToString("O", CultureInfo.InvariantCulture), tight);
        return true;
    }

    [LibraryImport("__Internal", EntryPoint = "dao_widgets_picture", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Draw(string json, string day, [MarshalAs(UnmanagedType.U1)] bool tight);
}
#endif
