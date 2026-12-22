using DAOlicious.Data;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;

namespace DAOlicious.Web.Navigation;

/// <summary>The two buttons every main page has at the top right: help and settings.</summary>
public static class AppChrome
{
    /// <summary>Chrome of a tab's first page.</summary>
    /// <param name="t">Texts in the reader's language.</param>
    /// <param name="tab">The tab.</param>
    public static PageChrome ForTab(Texts t, AppTab tab)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(tab);
        return new(t[tab.TextKey]) { Actions = [Help(t, tab.Path), Settings(t)] };
    }

    /// <summary>Chrome of the native app's shopping list: the product check stands first, as on the web's title line.</summary>
    /// <param name="t">Texts in the reader's language.</param>
    public static PageChrome ForShopping(Texts t)
    {
        var tab = ForTab(t, AppRoutes.Tabs.First(tab => tab.Path == "/shopping"));
        return tab with { Actions = [new("scan", "barcode", t["Scan.Open"], new ChromeOpen(AppRoutes.Scan)), .. tab.Actions] };
    }

    /// <summary>
    /// Chrome of the native app's week plan. What only the web can do with a week stands behind "⋯" and opens there.
    /// </summary>
    /// <param name="t">Texts in the reader's language.</param>
    /// <param name="weekStart">Monday of the shown week.</param>
    /// <param name="server">The web app's address.</param>
    public static PageChrome ForWeek(Texts t, DateOnly weekStart, Uri server) =>
        ForTab(t, AppRoutes.Tabs.First(tab => tab.Path == PlanLinks.Page)) with
        {
            Menu =
            [
                new("menu", "printer", t["Booklet.Title"], new ChromeOpen($"{PlanLinks.Page}/menu?{PlanLinks.WeekParam}={PlanDays.Iso(weekStart)}")),
                new("web", "external", t["App.Week.Web"], new ChromeSource(new Uri(server, PlanLinks.Week(weekStart)).ToString())),
            ],
        };

    /// <summary>Chrome of the native app's diary: what only the web has yet is in the menu.</summary>
    /// <param name="t">Texts in the reader's language.</param>
    /// <param name="personId">Whose diary shows; null while there is none.</param>
    public static PageChrome ForDiary(Texts t, string? personId)
    {
        var tab = ForTab(t, AppRoutes.Tabs.First(tab => tab.Path == "/diary"));
        return personId is null ? tab : tab with
        {
            Menu =
            [
                new("hints", "external", t["Diary.OnTheWeb"], new ChromeWeb(AppRoutes.For("/diary", personId))),
                new("report", "printer", t["Diary.Report"], new ChromeOpen(AppRoutes.For("/diary/report", personId))),
            ],
        };
    }

    /// <summary>Help for the page it is tapped on.</summary>
    /// <param name="t">Texts in the reader's language.</param>
    /// <param name="from">Path of that page; null on the help pages themselves.</param>
    public static ChromeItem Help(Texts t, string? from)
    {
        ArgumentNullException.ThrowIfNull(t);
        return new("help", "help", t["Help.Title"],
            new ChromeOpen(from is null ? "/help" : $"/help?from={Uri.EscapeDataString(from)}"));
    }

    /// <summary>Household and settings.</summary>
    /// <param name="t">Texts in the reader's language.</param>
    public static ChromeItem Settings(Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return new("settings", "users", t["Nav.Settings.Button"], new ChromeOpen("/profile"));
    }
}
