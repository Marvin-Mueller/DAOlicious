using System.Text.Json;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;

namespace DAOlicious.Web.Tests;

/// <summary>The hand-over of a logged meal to the Apple Health Shortcut (wish 12h).</summary>
public sealed class AppleHealthTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 8, 12, 30, 0, TimeSpan.FromHours(1));

    private static DiaryEntry Meal(MealNutrition? nutrition) =>
        new("m1", "kim", At, DiaryKind.Meal, "gratin", "Kartoffelgratin", Nutrition: nutrition);

    [Fact]
    public void Json_CarriesTheServing_WithSodiumFromSaltAndTheLocalTime()
    {
        var json = AppleHealth.Json(Meal(new MealNutrition(new Nutrients(512.4m, 20.04m, 11.95m, 60m, 4.25m, 5.5m, 18.3m, 1.2m))));

        using var doc = JsonDocument.Parse(json!);
        var root = doc.RootElement;
        Assert.Equal("2026-12-08T12:30:00+01:00", root.GetProperty("date").GetString());
        Assert.Equal("Kartoffelgratin", root.GetProperty("name").GetString());
        Assert.Equal(512m, root.GetProperty("energy_kcal").GetDecimal());
        Assert.Equal(20.0m, root.GetProperty("fat_g").GetDecimal());
        Assert.Equal(12.0m, root.GetProperty("saturates_g").GetDecimal());
        Assert.Equal(4.3m, root.GetProperty("sugars_g").GetDecimal());
        Assert.Equal(18.3m, root.GetProperty("protein_g").GetDecimal());
        Assert.Equal(480m, root.GetProperty("sodium_mg").GetDecimal());
        Assert.Equal(AppleHealth.Keys.Order(), root.EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public void NoValues_NoLink()
    {
        Assert.Null(AppleHealth.ShortcutLink(Meal(null)));
        Assert.Null(AppleHealth.ShortcutLink(new DiaryEntry("c1", "kim", At, DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2)));
    }

    [Fact]
    public void ShortcutLink_RunsTheNamedShortcut_WithTheEncodedJson()
    {
        var meal = Meal(new MealNutrition(Nutrients.Zero));

        var url = AppleHealth.ShortcutLink(meal)!;

        Assert.StartsWith("shortcuts://run-shortcut?name=DAOlicious%20Health&input=text&text=", url, StringComparison.Ordinal);
        var text = Uri.UnescapeDataString(url[(url.IndexOf("&text=", StringComparison.Ordinal) + 6)..]);
        Assert.Equal(AppleHealth.Json(meal), text);
        Assert.DoesNotContain(' ', url);
    }

    [Theory]
    [InlineData(true, true, true)]   // signed in, own person
    [InlineData(false, true, false)] // signed in, someone else's diary (a child, a guest)
    [InlineData(false, false, true)] // no accounts: no way to tell, every diary is its own
    public void OnlyTheOwnDiary_GoesToHealth(bool linkedToMe, bool signedIn, bool expected) =>
        Assert.Equal(expected, AppleHealth.IsOwnDiary(linkedToMe, signedIn));
}
