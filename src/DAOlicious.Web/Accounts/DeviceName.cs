namespace DAOlicious.Web.Accounts;

/// <summary>A short device name for a new passkey, from the browser's User-Agent.</summary>
public static class DeviceName
{
    private static readonly (string Marker, string Name)[] Known =
    [
        ("iPhone", "iPhone"),
        ("iPad", "iPad"),
        ("Android", "Android"),
        ("Macintosh", "Mac"),
        ("Windows", "Windows"),
        ("CrOS", "Chromebook"),
        ("Linux", "Linux"),
    ];

    /// <summary>"iPhone", "Mac", … or null when unknown (the page then shows a generic label).</summary>
    public static string? From(string? userAgent) =>
        string.IsNullOrEmpty(userAgent)
            ? null
            : Known.FirstOrDefault(k => userAgent.Contains(k.Marker, StringComparison.Ordinal)).Name;
}
