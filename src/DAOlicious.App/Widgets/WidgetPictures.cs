#if ANDROID && APP_SCREENS
using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;
using Android.Widget;
using DAOlicious.App.Demo;
using DAOlicious.Data;
using DAOlicious.Domain;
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
    /// <summary>The address that shows this page.</summary>
    public const string Path = "/widgets";

    /// <summary>The address that shows the smallest sizes the widgets may have (<c>xml/widget_*.xml</c>), in German, which has the longest words.</summary>
    public const string SmallPath = "/widgets/small";

    /// <inheritdoc />
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var page = new LinearLayout(this) { Orientation = Android.Widget.Orientation.Vertical };
        page.SetGravity(GravityFlags.CenterVertical);
        page.SetBackgroundColor(Android.Graphics.Color.Rgb(96, 110, 125));
        if (Intent?.GetStringExtra("dao.open") == SmallPath)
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
        var glance = Sample(texts);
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
        var sample = Sample(texts);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var red = sample.Dishes[0] with { Title = "Shakshuka mit Feta", Tone = "stop", Verdict = texts["Verdict.Red"], Party = texts["Audience.Everyone"] };
        var glance = sample with { Dishes = [red, sample.Dishes[1]], Lines = [.. sample.Lines.OrderByDescending(line => line.Warning is not null)] };
        var longQuantity = glance with { Lines = [.. glance.Lines.Select((line, i) => i == 1 ? line with { Quantity = "200 g + 2 EL + 1 Bund" } : line)] };
        Add(page, 250, 115, (width, height) => views.Dishes(glance, today, width, height));
        Add(page, 250, 170, (width, height) => views.Dishes(glance, today, width, height));
        Add(page, 190, 110, (width, height) => views.Shopping(glance, width, height));
        Add(page, 190, 180, (width, height) => views.Shopping(longQuantity, width, height));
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

    private static HomeGlance Sample(Texts texts)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var recipes = DemoRecipes.Samples.Recipes.Select(stored => stored.Recipe).ToList();
        var meals = recipes.Take(2).Select((recipe, i) =>
            new PlannedMeal($"{i}", today, i == 0 ? MealSlot.Lunch : MealSlot.Dinner, recipe.Id, recipe.Title, i == 0 ? "robin" : PartySelection.AllKey));
        PersonProfile[] people = [new("robin", "Robin", IntoleranceSettings.Default), new("alex", "Alex", IntoleranceSettings.Default)];
        (string Name, string Quantity)[] lines =
            [("Hirse", "200 g"), ("Zucchini", "2"), ("Karotten", "2"), ("Laktosefreier Rahm", "2 dl"), ("Olivenöl", ""), ("Kürbis", "800 g"), ("Reis", "")];
        return HomeGlance.Of(
            [.. meals],
            [.. lines.Select(line => new ShoppingLine(line.Name, line.Name, line.Quantity, [], line.Name == "Zucchini" ? ["Robin"] : [], line.Name == "Zucchini", [], Done: false))],
            today, people.Length, key => PartySelection.Resolve(key, null, people, []), id => recipes.Find(recipe => recipe.Id == id), texts);
    }
}
#endif
