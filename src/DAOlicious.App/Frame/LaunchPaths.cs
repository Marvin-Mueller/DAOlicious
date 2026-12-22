#if APP_SCREENS
namespace DAOlicious.App.Frame;

/// <summary>
/// The addresses a build for pictures opens after its start (<c>scripts/app-screens.sh</c>), so
/// that a page can be photographed without tapping. Store builds do not contain this.
/// </summary>
internal static class LaunchPaths
{
    /// <summary>The addresses, in the order they lie on top of each other.</summary>
    public static IReadOnlyList<string> Read()
    {
#if ANDROID
        var paths = Platform.CurrentActivity?.Intent?.GetStringExtra("dao.open");
#else
        var paths = Environment.GetEnvironmentVariable("DAO_OPEN");
#endif
        return paths?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
    }
}
#endif
