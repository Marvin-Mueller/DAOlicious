using DAOlicious.Web.Navigation;
using DAOlicious.Web.Recipes;

namespace DAOlicious.App.Frame;

/// <summary>
/// The line between one web view and the native frame: the frame says which route to show, the
/// content hands back links that lead elsewhere and what its page puts on the bars. A spare web view
/// has no path yet.
/// </summary>
/// <param name="open">Carries out a link that leaves the content.</param>
public sealed class FrameAddress(Func<FrameAction, string, Task> open)
{
    /// <summary>The route the frame asked for, null while the web view waits as the spare.</summary>
    public string? Path { get; private set; }

    /// <summary>Raised when <see cref="Path"/> changed.</summary>
    public event Action? Changed;

    /// <summary>Shows a route in this web view.</summary>
    /// <param name="path">Path with an optional query, e.g. <c>/recipe/42</c>.</param>
    public void Show(string path)
    {
        Path = path;
        Changed?.Invoke();
    }

    /// <summary>Raised when the person pulled the page down.</summary>
    public event Func<Task>? Refreshing;

    /// <summary>Loads the shown page again.</summary>
    public Task RefreshAsync() => Refreshing?.Invoke() ?? Task.CompletedTask;

    /// <summary>What the page puts on the bars, null until it has rendered.</summary>
    public PageChrome? Chrome { get; private set; }

    /// <summary>Raised when <see cref="Chrome"/> changed.</summary>
    public event Action? ChromeChanged;

    /// <summary>Puts a page's title, buttons and menu on the native bars.</summary>
    /// <param name="chrome">The page's declaration.</param>
    public void ShowChrome(PageChrome chrome)
    {
        ArgumentNullException.ThrowIfNull(chrome);
        Chrome = chrome.ForApp();
        ChromeChanged?.Invoke();
    }

    /// <summary>Raised with the element id of the button on the page that a bar's button stands for.</summary>
    public event Action<string>? Pressed;

    /// <summary>Raised with a change to the recipe that the page makes on the device.</summary>
    public event Action<ChromeChange>? Changing;

    /// <summary>Carries out a tapped button or menu entry.</summary>
    /// <param name="item">One of <see cref="Chrome"/>'s items.</param>
    public Task RunAsync(ChromeItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        switch (item.Action)
        {
            case ChromeSource source:
                return open(FrameAction.OpenBrowser, source.Url);
            case ChromeWeb page:
                return open(FrameAction.OpenBrowser, page.Path);
            case ChromeOpen link when AppRoutes.Decide(Path ?? RecipeListView.Page, link.Path) is var action && action != FrameAction.Stay:
                return open(action, link.Path);
            case ChromeOpen link:
                Show(link.Path);
                return Task.CompletedTask;
            case ChromeSheet { AppPath: { } sheet }:
                return open(FrameAction.Present, sheet);
            case ChromeChange change:
                Changing?.Invoke(change);
                return Task.CompletedTask;
            case ChromePress button:
                Pressed?.Invoke(button.Id);
                return Task.CompletedTask;
            default:
                return Task.CompletedTask;
        }
    }

    /// <summary>Lets the frame open a link.</summary>
    /// <param name="action">What the route table says about it.</param>
    /// <param name="path">The link's path with its query.</param>
    public Task OpenAsync(FrameAction action, string path) => open(action, path);
}
