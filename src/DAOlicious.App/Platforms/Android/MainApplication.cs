using Android.App;
using Android.Runtime;

namespace DAOlicious.App;

/// <summary>Android application object that builds the MAUI app.</summary>
[Application]
public class MainApplication(IntPtr handle, JniHandleOwnership ownership) : MauiApplication(handle, ownership)
{
    /// <inheritdoc />
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
