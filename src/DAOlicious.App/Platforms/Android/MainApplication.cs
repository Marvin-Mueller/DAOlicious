using Android.App;
using Android.Runtime;

namespace DAOlicious.App;

/// <summary>Android application object that builds the MAUI app.</summary>
/// <param name="handle">The Java object the runtime wraps.</param>
/// <param name="ownership">Who owns that handle.</param>
[Application]
public class MainApplication(IntPtr handle, JniHandleOwnership ownership) : MauiApplication(handle, ownership)
{
    /// <inheritdoc />
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
