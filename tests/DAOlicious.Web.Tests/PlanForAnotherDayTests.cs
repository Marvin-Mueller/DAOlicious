using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;

namespace DAOlicious.Web.Tests;

/// <summary>"Today for" that sets itself (docs/features/today-for.md): each way to plan uses the people of its own day.</summary>
public sealed partial class MealPlanEndpointsTests
{
    /// <summary>A visitor who is planned in on one day, so "Today for" holds them on that day only.</summary>
    private PersonProfile MiaEatsOn(DateOnly day)
    {
        var mia = _people.Save(null, "Mia", IntoleranceSettings.Default);
        _people.SetVisitor(mia.Id, visitor: true);
        Assert.True(_plan.Add(day, MealSlot.Lunch, "salad", "Salat", $"{ProfileStore.DefaultId},{_robin.Id},{mia.Id}", _today));
        return mia;
    }

    private List<string> EatersOf(string recipe, DateOnly day) =>
        [.. PartySelection.Named(_plan.GetAll().Single(m => m.RecipeId == recipe && m.Day == day).AudienceKey, _people.GetAll(), []).Select(p => p.Name)];

    [Fact]
    public async Task SavedMenu_IsPlannedForThePeopleOfEachDay()
    {
        _ = MiaEatsOn(_today.AddDays(3));
        var menu = new SavedMenuStore(new HouseholdFolder(_dir)).Save(
            "Zwei Tage",
            [new PlannedMeal("a", _today, MealSlot.Dinner, "gratin", "Kartoffelgratin", ""), new PlannedMeal("b", _today.AddDays(1), MealSlot.Dinner, "gratin", "Kartoffelgratin", "")],
            [])!;

        _ = await PostAsync("/week/menu", SavedMenuEndpoints.PlanPath, new() { ["id"] = menu.Id, ["day"] = Iso(_today.AddDays(2)) });

        Assert.Equal(["Luca", "Robin"], EatersOf("gratin", _today.AddDays(2)));
        Assert.Equal(["Luca", "Robin", "Mia"], EatersOf("gratin", _today.AddDays(3)));
    }

    [Fact]
    public async Task GuestMenu_IsForThePeopleOfTheInvitationsDay()
    {
        _ = MiaEatsOn(_today);
        _query.Items.Add(new RecipeListItem("gratin", "Kartoffelgratin", "manual", Verdict.Green, false, [], Tags: ["hauptgericht"]));
        var day = _today.AddDays(2);
        var (invite, _) = new GuestInviteStore(Path.Combine(_dir, GuestInviteStore.FileName), _clock).Open(day, MealSlot.Dinner, "Robin", "de");

        _ = await PostAsync("/week", "/week/guests/menu", new() { ["invite"] = invite.Id });

        Assert.Equal(["Luca", "Robin"], EatersOf("gratin", day));
    }

    [Fact]
    public async Task ThePlanSheet_NamesPeopleOnlyAfterAChoiceByHand()
    {
        _ = MiaEatsOn(_today);
        var recipe = new Uri("/recipe/gratin", UriKind.Relative);
        Assert.DoesNotContain("unter „Heute für“ gewählt", WebUtility.HtmlDecode(await _client.GetStringAsync(recipe)), StringComparison.Ordinal);

        _ = await _client.GetAsync(new Uri($"/for/choose?group={_robin.Id}", UriKind.Relative));

        Assert.Contains("Passend für Robin, wie oben unter „Heute für“ gewählt", WebUtility.HtmlDecode(await _client.GetStringAsync(recipe)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task OneGuestMore_LeavesThePeopleToThePlan()
    {
        _ = MiaEatsOn(_today);

        using var guest = await _client.GetAsync(new Uri("/for/choose?guests=plus", UriKind.Relative));

        Assert.StartsWith(AudienceResolver.GuestCookieName, Assert.Single(guest.Headers.GetValues("Set-Cookie")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnOpenPage_TurnsAtMidnightAndAtFour()
    {
        List<string> stamps = [];
        foreach (var hours in new[] { 0, 13, 15, 17, 18 }) // noon, one, three, five and six
        {
            _clock.Later = TimeSpan.FromHours(hours);
            using var page = await _client.GetAsync(new Uri("/week", UriKind.Relative));
            stamps.Add(Assert.Single(page.Headers.GetValues(DataStamp.Header)));
        }

        Assert.Equal(3, stamps.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(stamps[1], stamps[2]);
        Assert.Equal(stamps[3], stamps[4]);
    }
}
