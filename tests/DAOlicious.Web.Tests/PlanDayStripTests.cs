using System.Net;
using DAOlicious.Data;

namespace DAOlicious.Web.Tests;

/// <summary>The week's day strip: one chip per day, each an anchor on the page itself.</summary>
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
    public async Task DayStrip_KeepsTheAddress_SoTheJumpNeedsNoRequest()
    {
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/week", UriKind.Relative)));
        Assert.Contains($"href=\"/week#day-{_today.DayNumber}\"", page, StringComparison.Ordinal);

        var later = _today.AddDays(14);
        page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/week?from={Iso(later)}", UriKind.Relative)));
        Assert.Contains($"href=\"/week?from={Iso(later)}#day-{later.DayNumber}\"", page, StringComparison.Ordinal);
    }
}
