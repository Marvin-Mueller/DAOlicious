#if ANDROID && APP_SCREENS
using Android.App;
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

    /// <inheritdoc />
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var texts = IPlatformApplication.Current!.Services.GetRequiredService<Texts>();
        var views = new WidgetViews(this, texts);
        var glance = Sample(texts);
        var page = new LinearLayout(this) { Orientation = Android.Widget.Orientation.Vertical };
        page.SetGravity(GravityFlags.CenterVertical);
        page.SetBackgroundColor(Android.Graphics.Color.Rgb(96, 110, 125));
        var today = DateOnly.FromDateTime(DateTime.Now);
        Add(page, 170, height => views.Dishes(glance, today, height));
        Add(page, 115, height => views.Dishes(glance, today, height));
        Add(page, 180, height => views.Shopping(glance, height));
        Add(page, 90, height => views.Dishes(HomeGlance.ForNobody, today, height));
        Add(page, 90, height => views.Shopping(null, height));
        SetContentView(page);
    }

    private void Add(LinearLayout page, int height, Func<int, RemoteViews> compose)
    {
        var density = Resources?.DisplayMetrics?.Density ?? 1;
        var margin = (int)(12 * density);
        var size = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, (int)(height * density));
        size.SetMargins(margin, margin, margin, 0);
        using var views = compose(height);
        page.AddView(views.Apply(this, page), size);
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
            today, key => PartySelection.Resolve(key, null, people, []), id => recipes.Find(recipe => recipe.Id == id), texts);
    }
}
#endif
