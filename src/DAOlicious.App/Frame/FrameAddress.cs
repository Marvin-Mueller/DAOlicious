using DAOlicious.Web.Navigation;

namespace DAOlicious.App.Frame;

/// <summary>
/// The line between one web view and the native frame: the frame says which route to show, the
/// content hands back links that lead elsewhere. A spare web view has no path yet.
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

    /// <summary>Lets the frame open a link.</summary>
    /// <param name="action">What the route table says about it.</param>
    /// <param name="path">The link's path with its query.</param>
    public Task OpenAsync(FrameAction action, string path) => open(action, path);
}
