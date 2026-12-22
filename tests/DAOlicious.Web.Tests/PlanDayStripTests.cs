using System.Net;
using DAOlicious.Data;

namespace DAOlicious.Web.Tests;

/// <summary>The week's day strip: one chip per day, and a folded past day opens its fold.</summary>
public sealed partial class MealPlanEndpointsTests
{
    [Fact]
    public async Task DayStrip_LinksEveryDay_AndMarksToday()
    {
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/week?from={Iso(_today)}", UriKind.Relative)));

        Assert.Equal(7, page.Split("class=\"plan-strip__day", StringSplitOptions.None).Length - 1);
        Assert.Equal(2, page.Split("aria-current=\"date\"", StringSplitOptions.None).Length);
        Assert.Contains($"#day-{_today.DayNumber}\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DayStrip_PastDay_OpensThePastFold()
    {
        // On a Monday yesterday belongs to last week: no fold this week.
        var yesterday = _today.AddDays(-1);
        if (MealPlan.WeekStart(yesterday) != MealPlan.WeekStart(_today))
        {
            return;
        }

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/week?from={Iso(_today)}", UriKind.Relative)));
        Assert.Contains($"&day={Iso(yesterday)}#day-{yesterday.DayNumber}", page, StringComparison.Ordinal);

        var opened = await _client.GetStringAsync(new Uri($"/week?from={Iso(_today)}&day={Iso(yesterday)}", UriKind.Relative));
        Assert.Contains(" open", FoldPattern().Match(opened).Value, StringComparison.Ordinal);
    }
}
