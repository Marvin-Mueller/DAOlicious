#if ANDROID
using DAOlicious.Web.Navigation;

namespace DAOlicious.App.Frame;

/// <summary>
/// The page's next steps in the tab bar's place on Android, whose toolkit has no bottom toolbar that
/// MAUI offers. Apple platforms use the navigation controller's own (AppleFrame.cs).
/// </summary>
/// <param name="colors">The frame's colours.</param>
/// <param name="address">Carries out a tap.</param>
internal sealed class FrameDock(FrameColors colors, FrameAddress address) : HorizontalStackLayout
{
    /// <summary>Shows these steps, or nothing at all.</summary>
    /// <param name="items">The page's dock.</param>
    public void Show(IReadOnlyList<ChromeItem> items)
    {
        Clear();
        Spacing = 8;
        Padding = new Thickness(16, 8);
        HorizontalOptions = LayoutOptions.Center;
        IsVisible = items.Count > 0;
        foreach (var item in items)
        {
            Add(ButtonFor(item));
        }
    }

    private Button ButtonFor(ChromeItem item)
    {
        var button = new Button { Text = item.Label, MinimumHeightRequest = 48, CornerRadius = 24, Padding = new Thickness(24, 0), AutomationId = item.Id };
        button.SetAppThemeColor(VisualElement.BackgroundColorProperty, Color.FromArgb(colors.Text.Light), Color.FromArgb(colors.Text.Dark));
        button.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb(colors.Background.Light), Color.FromArgb(colors.Background.Dark));
        SemanticProperties.SetDescription(button, item.Spoken ?? item.Label);
        button.Clicked += async (_, _) => await address.RunAsync(item);
        return button;
    }
}
#endif
