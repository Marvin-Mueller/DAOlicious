#if ANDROID
using Android.App;
using Android.Appwidget;
using Android.Content;
using DAOlicious.Web.Widgets;
using AndroidApp = Android.App.Application;

namespace DAOlicious.App.Widgets;

/// <content>Android draws from the app's own process, also when only the system has started it.</content>
public sealed partial class HomeWidgets
{
    private const string StoreKey = "home-glance";

    private static Context Device => AndroidApp.Context;

    /// <summary>Draws all placed widgets from what was written last; never at the same time as a writing, or old content could come last.</summary>
    public void Show()
    {
        lock (_writing)
        {
            Draw();
        }
    }

    private void Draw()
    {
        if (AppWidgetManager.GetInstance(Device) is not { } manager)
        {
            return;
        }

        var glance = HomeGlance.Read(Preferences.Default.Get(StoreKey, ""));
        var views = new WidgetViews(Device, texts);
        Draw<TodayWidget>(manager, (width, height) => views.Dishes(glance, Today, width, height));
        Draw<ShoppingWidget>(manager, (width, height) => views.Shopping(glance, width, height));
    }

    private static void Draw<TWidget>(AppWidgetManager manager, Func<int, int, Android.Widget.RemoteViews> compose)
        where TWidget : HomeWidget
    {
        using var widget = new ComponentName(Device, Java.Lang.Class.FromType(typeof(TWidget)));
        foreach (var id in manager.GetAppWidgetIds(widget) ?? [])
        {
            using var size = manager.GetAppWidgetOptions(id);
            // Landscape is the larger width and the smaller height. The launcher takes the fitting views when it turns.
            using var landscape = compose(In(size, AppWidgetManager.OptionAppwidgetMaxWidth), In(size, AppWidgetManager.OptionAppwidgetMinHeight));
            using var portrait = compose(In(size, AppWidgetManager.OptionAppwidgetMinWidth), In(size, AppWidgetManager.OptionAppwidgetMaxHeight));
            using var views = new Android.Widget.RemoteViews(landscape, portrait);
            manager.UpdateAppWidget(id, views);
        }
    }

    private static int In(Android.OS.Bundle? size, string side) => size?.GetInt(side) ?? 0;

    /// <summary>Keeps what the widgets show and draws them when it is new.</summary>
    /// <param name="glance">The glance, null when nothing is known.</param>
    private partial void Keep(HomeGlance? glance)
    {
        var json = glance?.Write() ?? "";
        if (json != Preferences.Default.Get(StoreKey, ""))
        {
            Preferences.Default.Set(StoreKey, json);
            Show();
        }
    }

    private static partial void Complain(string message) => _ = Android.Util.Log.Warn(nameof(HomeWidgets), message);
}

/// <summary>
/// A widget as the system sees it. It asks when one is placed or resized, after a restart of the phone,
/// and once an hour (<c>updatePeriodMillis</c>), so that a new day shows its own dishes.
/// </summary>
public abstract class HomeWidget : AppWidgetProvider
{
    /// <inheritdoc />
    public override void OnUpdate(Context? context, AppWidgetManager? appWidgetManager, int[]? appWidgetIds) => Show();

    /// <inheritdoc />
    public override void OnAppWidgetOptionsChanged(
        Context? context, AppWidgetManager? appWidgetManager, int appWidgetId, Android.OS.Bundle? newOptions) => Show();

    private static void Show() => IPlatformApplication.Current?.Services.GetService<HomeWidgets>()?.Show();
}

/// <summary>Today's dishes.</summary>
[BroadcastReceiver(Enabled = true, Exported = false, Label = "@string/widget_today")]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate])]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/widget_today")]
public sealed class TodayWidget : HomeWidget;

/// <summary>The open shopping lines.</summary>
[BroadcastReceiver(Enabled = true, Exported = false, Label = "@string/widget_shopping")]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate])]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/widget_shopping")]
public sealed class ShoppingWidget : HomeWidget;
#endif
