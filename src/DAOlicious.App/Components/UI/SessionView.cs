using DAOlicious.App.Core;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.App.Components.UI;

/// <summary>
/// Base of components that show the sign-in: every page has a web view of its own, so each one
/// renders again when another signs in or out.
/// </summary>
public abstract class SessionView : ComponentBase, IDisposable
{
    /// <summary>The app's sign-in.</summary>
    [Inject] protected AppSession Session { get; set; } = null!;

    /// <inheritdoc/>
    protected override void OnInitialized() => Session.Changed += Refresh;

    /// <inheritdoc/>
    public void Dispose()
    {
        Session.Changed -= Refresh;
        GC.SuppressFinalize(this);
    }

    private void Refresh(object? sender, EventArgs e) => _ = InvokeAsync(StateHasChanged);
}
