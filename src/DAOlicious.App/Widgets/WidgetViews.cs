#if ANDROID
using Android.Content;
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
    /// <summary>Title and padding, in dp like the rows' heights; measured from <c>layout/widget.xml</c>.</summary>
    private const int Frame = 60;
    private const int DishRow = 52;
    private const int LineRow = 28;

    /// <summary>The widget "Today".</summary>
    /// <param name="dishes">Today's dishes; null while nobody is signed in.</param>
    /// <param name="height">The widget's height in dp, 0 when the launcher does not say.</param>
    public RemoteViews Dishes(IReadOnlyList<GlanceDish>? dishes, int height)
    {
        var widget = Widget(texts["Today.Title"], "", dishes is null ? "/sign-in" : "/week");
        if (dishes is null or [])
        {
            return WithNote(widget, texts[dishes is null ? "SignIn.Title" : "Today.Nothing"]);
        }

        foreach (var dish in dishes.Take(Rows(height, DishRow)))
        {
            using var row = new RemoteViews(context.PackageName, Resource.Layout.widget_dish);
            row.SetTextViewText(Resource.Id.widget_dish_title, dish.Title);
            row.SetTextViewText(Resource.Id.widget_dish_meal, dish.Meal);
            row.SetTextViewText(Resource.Id.widget_dish_verdict, dish.Verdict);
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
    /// <param name="glance">The open lines; null while nobody is signed in.</param>
    /// <param name="height">The widget's height in dp, 0 when the launcher does not say.</param>
    public RemoteViews Shopping(HomeGlance? glance, int height)
    {
        var open = glance is { Open: > 0 } ? texts.Plural("Shopping.Open", glance.Open) : "";
        var widget = Widget(texts["Nav.Shopping"], open, glance is null ? "/sign-in" : "/shopping");
        if (glance is null or { Lines: [] })
        {
            return WithNote(widget, texts[glance switch
            {
                null => "SignIn.Title",
                { Bought: true } => "Shopping.AllDone",
                _ => "Shopping.Empty",
            }]);
        }

        foreach (var line in glance.Lines.Take(Rows(height, LineRow)))
        {
            using var row = new RemoteViews(context.PackageName, Resource.Layout.widget_line);
            row.SetTextViewText(Resource.Id.widget_line_name, line.Name);
            row.SetTextViewText(Resource.Id.widget_line_quantity, line.Quantity);
            widget.AddView(Resource.Id.widget_rows, row);
        }

        return widget;
    }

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

    private RemoteViews WithNote(RemoteViews widget, string note)
    {
        using var row = new RemoteViews(context.PackageName, Resource.Layout.widget_note);
        row.SetTextViewText(Resource.Id.widget_note, note);
        widget.AddView(Resource.Id.widget_rows, row);
        return widget;
    }

    /// <summary>Only whole rows: a widget does not scroll, and half a line looks broken. Rows grow with the person's text size.</summary>
    /// <param name="height">The widget's height in dp, 0 when the launcher does not say.</param>
    /// <param name="row">A row's height in dp.</param>
    private int Rows(int height, int row)
    {
        var scale = Math.Max(1, context.Resources?.Configuration?.FontScale ?? 1);
        return Math.Max(1, (int)((height - Frame) / (row * scale)));
    }

    /// <summary>The address tells the taps apart; extras do not count when intents are compared.</summary>
    /// <param name="path">The page a tap opens.</param>
    private static Android.App.PendingIntent? Open(string path) => TimerAlarms.OpenIntent(AndroidUri.Parse($"home-widget:{path}"), path);
}
#endif
