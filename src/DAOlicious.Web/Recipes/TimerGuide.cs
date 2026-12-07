namespace DAOlicious.Web.Recipes;

/// <summary>
/// The guide that hands cooking timers to the iPhone's Clock app through a Shortcut
/// (<c>/anleitung/timer</c>), so a running timer shows on the lock screen. A web app cannot
/// show one there itself (ADR 0018).
/// </summary>
public static class TimerGuide
{
    public const string Path = "/anleitung/timer";

    /// <summary>The name the Shortcut must have; js/cooking.js calls it by this name.</summary>
    public const string ShortcutName = "DAOlicious Timer";

    /// <summary>The guide, with the cooking page to return to.</summary>
    public static string Address(string back) => $"{Path}?zurueck={Uri.EscapeDataString(back)}";

    /// <summary>
    /// The page to return to: only a cooking page of this app, so the parameter cannot lead
    /// anywhere else; otherwise <see langword="null"/>.
    /// </summary>
    public static string? SafeBack(string? back) =>
        back?.StartsWith("/recipe/", StringComparison.Ordinal) == true
        && !back.Contains("//", StringComparison.Ordinal)
        && !back.Contains('\\', StringComparison.Ordinal)
        && back.Split('?', '#')[0].EndsWith("/kochen", StringComparison.Ordinal)
            ? back
            : null;
}
