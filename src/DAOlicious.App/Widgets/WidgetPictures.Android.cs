#if ANDROID && APP_SCREENS
using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;
using Android.Widget;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Widgets;

namespace DAOlicious.App.Widgets;

/// <summary>
/// The widgets with made-up content on one page, for <c>scripts/app-screens.sh</c>: placing real ones
/// takes a launcher and somebody to drag them. Store builds do not contain this.
/// </summary>
[Activity(Theme = "@android:style/Theme.DeviceDefault.NoActionBar", Exported = false)]
public sealed class WidgetPictures : Activity
{
    /// <inheritdoc />
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var page = new LinearLayout(this) { Orientation = Android.Widget.Orientation.Vertical };
        page.SetGravity(GravityFlags.CenterVertical);
        page.SetBackgroundColor(Android.Graphics.Color.Rgb(96, 110, 125));
        if (Intent?.GetStringExtra("dao.open") == WidgetSamples.SmallPath)
        {
            AddSmall(page);
        }
        else
        {
            AddUsual(page);
        }

        SetContentView(page);
    }

    private void AddUsual(LinearLayout page)
    {
        var texts = IPlatformApplication.Current!.Services.GetRequiredService<Texts>();
        var views = new WidgetViews(this, texts);
        var glance = WidgetSamples.Usual(texts);
        var today = DateOnly.FromDateTime(DateTime.Now);
        Add(page, 380, 170, (width, height) => views.Dishes(glance, today, width, height));
        Add(page, 380, 115, (width, height) => views.Dishes(glance, today, width, height));
        Add(page, 380, 180, (width, height) => views.Shopping(glance, width, height));
        Add(page, 380, 90, (width, height) => views.Dishes(HomeGlance.ForNobody, today, width, height));
        Add(page, 380, 90, (width, height) => views.Shopping(null, width, height));
    }

    private void AddSmall(LinearLayout page)
    {
        var texts = Texts.For(UiLanguage.German);
        var views = new WidgetViews(this, texts);
        var glance = WidgetSamples.Tight(texts);
        var today = DateOnly.FromDateTime(DateTime.Now);
        Add(page, 250, 115, (width, height) => views.Dishes(glance, today, width, height));
        Add(page, 250, 170, (width, height) => views.Dishes(glance, today, width, height));
        Add(page, 190, 110, (width, height) => views.Shopping(glance, width, height));
        Add(page, 190, 180, (width, height) => views.Shopping(WidgetSamples.LongQuantity(glance), width, height));
        Add(page, 250, 115, (width, height) => views.Dishes(glance, glance.Until.AddDays(1), width, height));

        using var large = new Android.Content.Res.Configuration(Resources?.Configuration) { FontScale = 2 };
        var largeText = CreateConfigurationContext(large)!;
        var largeViews = new WidgetViews(largeText, texts);
        Add(page, 250, 115, (width, height) => largeViews.Dishes(glance, today, width, height), largeText);
    }

    private void Add(LinearLayout page, int width, int height, Func<int, int, RemoteViews> compose, Context? with = null)
    {
        var density = Resources?.DisplayMetrics?.Density ?? 1;
        var margin = (int)(12 * density);
        var size = new LinearLayout.LayoutParams((int)(width * density), (int)(height * density));
        size.SetMargins(margin, margin, margin, 0);
        using var views = compose(width, height);
        page.AddView(views.Apply(with ?? this, page), size);
    }
}
#endif
