#if ANDROID
using Android.Content;
using Android.Util;
using Android.Views;
using Android.Widget;
using DAOlicious.App.Timers;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Widgets;
using AndroidUri = Android.Net.Uri;

namespace DAOlicious.App.Widgets;

/// <summary>
/// What the widgets look like. The launcher draws them, so they are layouts of the system's own
/// views, with the colours of the web app's tokens (<c>values/widget_colors.xml</c>).
/// </summary>
/// <param name="context">The app's context.</param>
/// <param name="texts">The words in the device's language.</param>
internal sealed class WidgetViews(Context context, Texts texts)
{
    /// <summary>Title and padding, in dp like the rows' heights; measured from the layouts.</summary>
    private const int Frame = 56;
    private const int DishRow = 52;
    private const int LineRow = 28;
    private const int WarnedRow = 46;

    /// <summary>Everything beside a dish's words in their row: the widget's padding, the dot and the gaps, in dp.</summary>
    private const int DishFrame = 70;

    /// <summary>The words' size in <c>layout/widget_dish.xml</c>, in sp.</summary>
    private const int DishWords = 13;

    /// <summary>The widget "Today".</summary>
    /// <param name="glance">What the app wrote; null while it has not.</param>
    /// <param name="today">Today on this device.</param>
    /// <param name="width">The widget's width in dp, 0 when the launcher does not say.</param>
    /// <param name="height">The widget's height in dp, 0 when the launcher does not say.</param>
    public RemoteViews Dishes(HomeGlance? glance, DateOnly today, int width, int height)
    {
        glance = glance?.Knows(today) == true ? glance : null;
        var dishes = glance?.On(today) ?? [];
        var shown = Fitting(dishes, height, _ => DishRow);
        var widget = Widget(texts["Today.Title"], shown.Count < dishes.Count ? $"+{dishes.Count - shown.Count}" : "", PathOr(glance, "/week"));
        if (dishes.Count == 0)
        {
            return WithNote(widget, glance, "Today.Nothing");
        }

        foreach (var dish in shown)
        {
            using var row = new RemoteViews(context.PackageName, Resource.Layout.widget_dish);
            row.SetTextViewText(Resource.Id.widget_dish_title, dish.Title);
            row.SetTextViewText(Resource.Id.widget_dish_party, dish.Party);
            row.SetTextViewText(Resource.Id.widget_dish_meal, dish.Meal);
            row.SetViewVisibility(Resource.Id.widget_dish_meal, HasRoomForMeal(dish, width) ? ViewStates.Visible : ViewStates.Gone);
            row.SetTextViewText(Resource.Id.widget_dish_verdict, dish.Verdict);
            row.SetViewVisibility(Resource.Id.widget_dish_verdict, dish.Verdict is null ? ViewStates.Gone : ViewStates.Visible);
            row.SetViewVisibility(Resource.Id.widget_dish_dot, dish.Tone is null ? ViewStates.Gone : ViewStates.Visible);
            row.SetImageViewResource(Resource.Id.widget_dish_dot, dish.Tone switch
            {
                "ok" => Resource.Drawable.widget_dot_ok,
                "warn" => Resource.Drawable.widget_dot_warn,
                _ => Resource.Drawable.widget_dot_stop,
            });
            row.SetOnClickPendingIntent(Resource.Id.widget_dish, Open(dish.Path));
            widget.AddView(Resource.Id.widget_rows, row);
        }

        return widget;
    }

    /// <summary>The widget "Shopping".</summary>
    /// <param name="glance">What the app wrote; null while it has not.</param>
    /// <param name="height">The widget's height in dp, 0 when the launcher does not say.</param>
    public RemoteViews Shopping(HomeGlance? glance, int height)
    {
        var open = glance is { Open: > 0 } ? texts.Plural("Shopping.Open", glance.Open) : "";
        var widget = Widget(texts["Nav.Shopping"], open, PathOr(glance, "/shopping"));
        if (glance is null or { Lines: [] })
        {
            return WithNote(widget, glance, glance?.Bought == true ? "Shopping.AllDone" : "Shopping.Empty");
        }

        foreach (var line in Fitting(glance.Lines, height, line => line.Warning is null ? LineRow : WarnedRow))
        {
            using var row = new RemoteViews(context.PackageName, Resource.Layout.widget_line);
            row.SetTextViewText(Resource.Id.widget_line_name, line.Name);
            row.SetTextViewText(Resource.Id.widget_line_quantity, line.Quantity);
            row.SetTextViewText(Resource.Id.widget_line_warning, line.Warning);
            row.SetViewVisibility(Resource.Id.widget_line_warned, line.Warning is null ? ViewStates.Gone : ViewStates.Visible);
            widget.AddView(Resource.Id.widget_rows, row);
        }

        return widget;
    }

    /// <summary>The meal is the first to go: a verdict cut short can say the opposite, and it needs to say for whom.</summary>
    /// <param name="dish">The dish.</param>
    /// <param name="width">The widget's width in dp, 0 when the launcher does not say.</param>
    private bool HasRoomForMeal(GlanceDish dish, int width)
    {
        var metrics = context.Resources?.DisplayMetrics;
        using var paint = new Android.Graphics.Paint { TextSize = TypedValue.ApplyDimension(ComplexUnitType.Sp, DishWords, metrics) };
        var words = paint.MeasureText(dish.Verdict ?? "") + paint.MeasureText(dish.Party ?? "") + paint.MeasureText(dish.Meal);
        return words + TypedValue.ApplyDimension(ComplexUnitType.Dip, DishFrame, metrics)
            <= TypedValue.ApplyDimension(ComplexUnitType.Dip, width, metrics);
    }

    /// <summary>Without a written glance a tap opens the app, which writes one.</summary>
    /// <param name="glance">What the app wrote; null while it has not.</param>
    /// <param name="path">The page a filled widget opens.</param>
    private static string PathOr(HomeGlance? glance, string path) => glance switch
    {
        null => "/",
        { SignedOut: true } => "/sign-in",
        _ => path,
    };

    private RemoteViews Widget(string title, string count, string path)
    {
        var widget = new RemoteViews(context.PackageName, Resource.Layout.widget);
        widget.SetTextViewText(Resource.Id.widget_title, title);
        widget.SetTextViewText(Resource.Id.widget_count, count);
        widget.SetOnClickPendingIntent(Android.Resource.Id.Background, Open(path));

        // The launcher applies an update to the views it already shows.
        widget.RemoveAllViews(Resource.Id.widget_rows);
        return widget;
    }

    private RemoteViews WithNote(RemoteViews widget, HomeGlance? glance, string emptyKey)
    {
        using var row = new RemoteViews(context.PackageName, Resource.Layout.widget_note);
        row.SetTextViewText(Resource.Id.widget_note, glance switch
        {
            null => texts["Widget.OpenApp"],
            { SignedOut: true } => texts["SignIn.Title"],
            _ => texts[emptyKey],
        });
        widget.AddView(Resource.Id.widget_rows, row);
        return widget;
    }

    /// <summary>Only whole rows: a widget does not scroll, and half a line looks broken. Rows grow with the person's text size.</summary>
    /// <typeparam name="T">Dishes or lines.</typeparam>
    /// <param name="items">What there is to show; the first always is.</param>
    /// <param name="height">The widget's height in dp, 0 when the launcher does not say.</param>
    /// <param name="heightOf">A row's height in dp.</param>
    private List<T> Fitting<T>(IReadOnlyList<T> items, int height, Func<T, int> heightOf)
    {
        var scale = Math.Max(1, context.Resources?.Configuration?.FontScale ?? 1);
        var left = height - (Frame * scale);
        List<T> shown = [];
        foreach (var item in items)
        {
            left -= heightOf(item) * scale;
            if (left < 0 && shown.Count > 0)
            {
                break;
            }

            shown.Add(item);
        }

        return shown;
    }

    /// <summary>The address tells the taps apart; extras do not count when intents are compared.</summary>
    /// <param name="path">The page a tap opens.</param>
    private static Android.App.PendingIntent? Open(string path) => TimerAlarms.OpenIntent(AndroidUri.Parse($"home-widget:{path}"), path);
}
#endif
