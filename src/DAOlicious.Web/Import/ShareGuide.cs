namespace DAOlicious.Web.Import;

/// <summary>The phone the setup guide for sharing (<c>/anleitung/teilen</c>) is written for.</summary>
public enum GuideDevice
{
    Iphone = 0,
    Android = 1,
}

/// <summary>
/// Picks the guide for the phone at hand: an explicit choice (<c>?geraet=</c>) wins, else the
/// browser's user agent. Computers and unknown devices get the iPhone guide plus a note to
/// open the page on the phone.
/// </summary>
public static class ShareGuide
{
    public const string Path = "/anleitung/teilen";

    public static string Address(GuideDevice device) =>
        $"{Path}?geraet={(device == GuideDevice.Android ? "android" : "iphone")}";

    /// <summary>The device from the query value, the user agent, or <see langword="null"/>.</summary>
    public static GuideDevice? Detect(string? choice, string? userAgent) =>
        Parse(choice) ?? FromUserAgent(userAgent);

    private static GuideDevice? Parse(string? choice) => choice?.Trim() switch
    {
        { } c when c.Equals("iphone", StringComparison.OrdinalIgnoreCase) => GuideDevice.Iphone,
        { } c when c.Equals("android", StringComparison.OrdinalIgnoreCase) => GuideDevice.Android,
        _ => null,
    };

    private static GuideDevice? FromUserAgent(string? userAgent) => userAgent switch
    {
        null or "" => null,
        _ when userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase) => GuideDevice.Android,
        _ when userAgent.Contains("iPhone", StringComparison.Ordinal)
            || userAgent.Contains("iPad", StringComparison.Ordinal)
            || userAgent.Contains("iPod", StringComparison.Ordinal) => GuideDevice.Iphone,
        _ => null,
    };
}
