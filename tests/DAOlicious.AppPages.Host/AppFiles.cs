using System.Reflection;
using System.Text.RegularExpressions;

namespace DAOlicious.AppPages.Host;

/// <summary>Where the app's own files lie in the repository.</summary>
internal static partial class AppFiles
{
    /// <summary>The web app's static files, which the app links.</summary>
    public static string WebRoot { get; } = PathOf("WebRoot");

    /// <summary>The demo household's dish photos.</summary>
    public static string DemoPhotos { get; } = PathOf("DemoPhotos");

    /// <summary>The stylesheets the app loads: a class whose file is missing there looks broken here too.</summary>
    public static IReadOnlyList<string> Stylesheets { get; } =
        [.. StylesheetLink().Matches(File.ReadAllText(PathOf("AppIndex"))).Select(link => link.Groups[1].Value)];

    private static string PathOf(string key) => Path.GetFullPath(
        typeof(AppFiles).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(m => m.Key == key).Value!.Replace('\\', '/'));

    [GeneratedRegex("<link rel=\"stylesheet\" href=\"([^\"]+)\"")]
    private static partial Regex StylesheetLink();
}
