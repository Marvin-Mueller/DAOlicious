using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using DAOlicious.App.Frame;
using DAOlicious.App.Timers;
using DAOlicious.App.Widgets;
using DAOlicious.Web.Navigation;

namespace DAOlicious.App;

/// <summary>Android entry activity of the MAUI app.</summary>
[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode
        | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    /// <inheritdoc />
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        // MAUI reads the phone's theme when the process starts and on a switch, not when a new activity
        // starts in a process that lived on: the bars would keep the old theme under new system icons.
        (Microsoft.Maui.Controls.Application.Current as IApplication)?.ThemeChanged();
        MatchBars(Resources?.Configuration);

#if APP_SCREENS
        if (Intent?.GetStringExtra("dao.open") is WidgetPictures.Path or WidgetPictures.SmallPath)
        {
            using var pictures = new Intent(this, typeof(WidgetPictures));
            _ = pictures.PutExtras(Intent);
            StartActivity(pictures);
            Finish();
            return;
        }
#endif
        // A restored activity still has the intent it was first started with; a new tap comes to OnNewIntent.
        if (savedInstanceState is null)
        {
            OpenTapped(Intent);
        }
    }

    /// <inheritdoc />
    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        MatchBars(newConfig);
    }

    /// <inheritdoc />
    protected override void OnResume()
    {
        base.OnResume();
        IPlatformApplication.Current?.Services.GetService<HomeWidgets>()?.Follow();
    }

    /// <inheritdoc />
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        OpenTapped(intent);
    }

    private void MatchBars(Configuration? configuration)
    {
        var dark = AndroidBars.IsNight(configuration);
        AndroidBars.MatchSystemIcons(Window, dark);
        if (IPlatformApplication.Current?.Services.GetService<FrameColors>() is { } colors)
        {
            AndroidBars.PaintNavigationBar(Window, colors.Background, dark);
        }
    }

    private static void OpenTapped(Intent? intent) =>
        IPlatformApplication.Current?.Services.GetService<TimerAlarms>()?.OpenFrom(intent);
}
