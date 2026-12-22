using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using DAOlicious.App.Frame;
using DAOlicious.App.Timers;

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
        AndroidBars.MatchSystemIcons(Window, AndroidBars.IsNight(Resources?.Configuration));

        // A restored activity still has the intent it was first started with; a new tap comes to OnNewIntent.
        if (savedInstanceState is null)
        {
            OpenTimer(Intent);
        }
    }

    /// <inheritdoc />
    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        AndroidBars.MatchSystemIcons(Window, AndroidBars.IsNight(newConfig));
    }

    /// <inheritdoc />
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        OpenTimer(intent);
    }

    private static void OpenTimer(Intent? intent) =>
        IPlatformApplication.Current?.Services.GetService<TimerAlarms>()?.OpenFrom(intent);
}
