#if ANDROID
using Android.Content.Res;
using AndroidX.Core.View;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using DAOlicious.Web.Navigation;
using MauiToolbar = Microsoft.Maui.Controls.Toolbar;

namespace DAOlicious.App.Frame;

/// <summary>
/// What MAUI leaves out when it paints Android's bars. The bars' own colours come from
/// <see cref="AppShell"/>; <c>MauiAndroidSystemBarsUseMauiChrome</c> in the project file carries
/// them on behind the system's clock and buttons.
/// </summary>
internal static class AndroidBars
{
    /// <summary>MAUI draws a toolbar item's picture as it is, black; here it follows the bar's colour.</summary>
    public static void TintToolbarIcons()
    {
        ToolbarHandler.Mapper.AppendToMapping<MauiToolbar, IToolbarHandler>(nameof(MauiToolbar.ToolbarItems), Tint);
        ToolbarHandler.Mapper.AppendToMapping<MauiToolbar, IToolbarHandler>(nameof(MauiToolbar.IconColor), Tint);
    }

    /// <summary>Dark clock and system buttons on light bars, light ones on dark bars.</summary>
    /// <param name="window">The app's window or a sheet's.</param>
    /// <param name="configuration">Says which theme the system shows.</param>
    public static void MatchSystemIcons(Android.Views.Window? window, Configuration? configuration)
    {
        if (window is null || WindowCompat.GetInsetsController(window, window.DecorView) is not { } bars)
        {
            return;
        }

        var night = (int)(configuration?.UiMode ?? UiMode.NightNo) & (int)UiMode.NightMask;
        var light = night != (int)UiMode.NightYes;
        bars.AppearanceLightStatusBars = light;
        bars.AppearanceLightNavigationBars = light;
    }

    /// <summary>The colour for the theme the app shows now.</summary>
    /// <param name="color">Both themes' colours.</param>
    public static Android.Graphics.Color Now(FrameColor color) =>
        Color.FromArgb(Application.Current?.RequestedTheme == AppTheme.Dark ? color.Dark : color.Light).ToPlatform();

    private static void Tint(IToolbarHandler handler, MauiToolbar toolbar)
    {
        if (toolbar.IconColor is not { } color || handler.PlatformView?.Menu is not { } menu)
        {
            return;
        }

        var tint = ColorStateList.ValueOf(color.ToPlatform());
        for (var i = 0; i < menu.Size(); i++)
        {
            _ = menu.GetItem(i)?.SetIconTintList(tint);
        }
    }
}
#endif
