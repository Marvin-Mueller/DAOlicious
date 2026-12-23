#if IOS
using System.Runtime.InteropServices;
using DAOlicious.Web.Widgets;
using Microsoft.Maui.LifecycleEvents;

namespace DAOlicious.App.Widgets;

/// <content>
/// The iPhone's widgets are Swift and run in a process of their own (<c>native/apple/Phone</c>), so
/// they get everything they show in writing.
/// </content>
public sealed partial class HomeWidgets
{
    /// <summary>The framework is linked into the app itself.</summary>
    private const string Library = "__Internal";

    private partial void Keep(HomeGlance? glance) => ShowWidgets(PhoneGlance.Of(glance, texts).Write());

    private static partial void Complain(string message) => Console.Error.WriteLine($"{nameof(HomeWidgets)}: {message}");

    /// <summary>Stores what the widgets show and has them drawn again when it is new.</summary>
    /// <param name="json">A written <see cref="PhoneGlance"/>.</param>
    [LibraryImport(Library, EntryPoint = "dao_widgets_show", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void ShowWidgets(string json);
}

/// <summary>Starts the widgets with the app.</summary>
internal static class HomeWidgetsStart
{
    /// <summary>Follows the household whenever the app comes to the front.</summary>
    /// <param name="builder">The app being built.</param>
    public static MauiAppBuilder FollowWithHomeWidgets(this MauiAppBuilder builder) =>
        builder.ConfigureLifecycleEvents(events => events.AddiOS(ios => ios
            .SceneOnActivated(_ => IPlatformApplication.Current?.Services.GetService<HomeWidgets>()?.Follow())));
}
#endif
