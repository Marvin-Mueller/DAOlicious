using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Navigation;

/// <summary>The two buttons every main page has at the top right: help and settings.</summary>
public static class AppChrome
{
    /// <summary>Chrome of a tab's first page.</summary>
    /// <param name="texts">Texts in the reader's language.</param>
    /// <param name="tab">The tab.</param>
    public static PageChrome ForTab(Texts texts, AppTab tab)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(tab);
        return new(texts[tab.TextKey]) { Actions = [Help(texts, tab.Path), Settings(texts)] };
    }

    /// <summary>Help for the page it is tapped on.</summary>
    /// <param name="texts">Texts in the reader's language.</param>
    /// <param name="from">Path of that page; null on the help pages themselves.</param>
    public static ChromeItem Help(Texts texts, string? from)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return new("help", "help", texts["Help.Title"],
            new ChromeOpen(from is null ? "/help" : $"/help?from={Uri.EscapeDataString(from)}"));
    }

    /// <summary>Household and settings.</summary>
    /// <param name="texts">Texts in the reader's language.</param>
    public static ChromeItem Settings(Texts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return new("settings", "users", texts["Nav.Settings.Button"], new ChromeOpen("/profile"));
    }
}
