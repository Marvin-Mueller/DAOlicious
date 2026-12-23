#if ANDROID
using Android.App;
using Android.Content;
using Android.OS;
using DAOlicious.Web.Localization;

namespace DAOlicious.App.Health;

/// <summary>
/// Says what the app does with Health Connect. The system opens it from the permission's own screen, and
/// refuses the permission to an app that has no such page.
/// </summary>
[Activity(Exported = true, Permission = "android.permission.START_VIEW_PERMISSION_USAGE", Theme = "@android:style/Theme.Translucent.NoTitleBar")]
[IntentFilter(["android.intent.action.VIEW_PERMISSION_USAGE"], Categories = ["android.intent.category.HEALTH_PERMISSIONS"])]
public sealed class HealthPrivacyActivity : Activity
{
    /// <inheritdoc />
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        if (IPlatformApplication.Current?.Services.GetService<Texts>() is not { } texts)
        {
            Finish();
            return;
        }

        using var dialog = new AlertDialog.Builder(this,
            AppInfo.RequestedTheme == AppTheme.Dark ? Android.Resource.Style.ThemeDeviceDefaultDialogAlert : Android.Resource.Style.ThemeDeviceDefaultLightDialogAlert);
        _ = dialog.SetTitle("Health Connect")!
            .SetMessage(texts["Diary.Health.Privacy"])!
            .SetPositiveButton(Android.Resource.String.Ok, (_, _) => { })!
            .SetOnDismissListener(new Closes(this))!
            .Show();
    }

    /// <summary>Leaves with the dialog, so no empty page stays behind.</summary>
    /// <param name="page">The empty page under the dialog.</param>
    private sealed class Closes(Activity page) : Java.Lang.Object, IDialogInterfaceOnDismissListener
    {
        public void OnDismiss(IDialogInterface? dialog) => page.Finish();
    }
}
#endif
