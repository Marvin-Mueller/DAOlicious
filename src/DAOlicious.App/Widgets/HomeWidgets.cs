#if ANDROID
using Android.App;
using Android.Appwidget;
using Android.Content;
using DAOlicious.App.Core;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Widgets;
using Microsoft.Data.Sqlite;
using AndroidApp = Android.App.Application;

namespace DAOlicious.App.Widgets;

/// <summary>
/// Keeps the home screen widgets in step with the household on the device: writes a
/// <see cref="HomeGlance"/> when something changed, and draws the widgets from the written one, also
/// when the system asks for them while the app is not running.
/// </summary>
/// <param name="household">The household on the device.</param>
/// <param name="session">Whether someone is signed in.</param>
/// <param name="texts">The words in the device's language.</param>
public sealed class HomeWidgets(HouseholdSync household, AppSession session, Texts texts)
{
    private const string StoreKey = "home-glance";

    private readonly Lock _writing = new();
    private bool _following;
    private int _asked;

    private static Context Device => AndroidApp.Context;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>
    /// Follows the household from now on. Called whenever the app comes to the front, because the days
    /// a glance covers move on without any change.
    /// </summary>
    public void Follow()
    {
        if (!_following)
        {
            _following = true;
            household.Changed += (_, _) => Update();
        }

        Update();
    }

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

    /// <summary>Changes come in bursts and on any thread: one writing serves all that arrived before it began.</summary>
    private void Update()
    {
        if (Interlocked.Exchange(ref _asked, 1) == 0)
        {
            _ = Task.Run(Write);
        }
    }

    private void Write()
    {
        lock (_writing)
        {
            _ = Interlocked.Exchange(ref _asked, 0);

            // Until the sign-in is read, or when it cannot be, nothing says that the last state is wrong.
            if (session.State == AppSessionState.Starting || session.KeptUnread)
            {
                return;
            }

            string json;
            try
            {
                if (session.State == AppSessionState.SignedOut)
                {
                    json = HomeGlance.ForNobody.Write();
                }
                else if (household.Data is not { } data)
                {
                    json = ""; // what is stored belongs to somebody else
                }
                else if (Glance(data) is { } glance)
                {
                    json = glance.Write();
                }
                else
                {
                    return; // the first sync is still bringing the parts
                }
            }
            catch (Exception e) when (e is SqliteException or IOException or InvalidOperationException or NotSupportedException)
            {
                // The widgets keep the last state; the app's own pages say what is wrong.
                _ = Android.Util.Log.Warn(nameof(HomeWidgets), $"No new widgets: {e.GetType().Name}");
                return;
            }

            if (json != Preferences.Default.Get(StoreKey, ""))
            {
                Preferences.Default.Set(StoreKey, json);
                Show();
            }
        }
    }

    /// <summary>Null until all of the household that the widgets show has arrived.</summary>
    /// <param name="data">The household on the device.</param>
    private HomeGlance? Glance(DeviceData data) =>
        data.Household is { } home && data.WeekPlan() is { } plan && data.ShoppingList() is { } list
            ? HomeGlance.Of(plan.Meals, list.Lines, Today, home.People.Count, home.Party, data.Recipe, texts)
            : null;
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
