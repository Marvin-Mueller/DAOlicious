using UIKit;

namespace DAOlicious.App;

/// <summary>Starts the Mac Catalyst app.</summary>
public static class Program
{
    private static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}
