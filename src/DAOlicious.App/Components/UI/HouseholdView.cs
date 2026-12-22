using DAOlicious.App.Core;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.App.Components.UI;

/// <summary>
/// Base of pages that show the household's data: every page has a web view of its own, so each one
/// renders again when another page, the sign-in or a sync changed something.
/// </summary>
public abstract class HouseholdView : ComponentBase, IDisposable
{
    /// <summary>The household on the device.</summary>
    [Inject] protected HouseholdSync Household { get; set; } = null!;

    /// <summary>The app's sign-in.</summary>
    [Inject] protected AppSession Session { get; set; } = null!;

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        Household.Changed += Refresh;
        Read();
    }

    /// <summary>Reads what the page shows; called at the start and after every change.</summary>
    protected abstract void Read();

    /// <inheritdoc/>
    public void Dispose()
    {
        Household.Changed -= Refresh;
        GC.SuppressFinalize(this);
    }

    private void Refresh(object? sender, EventArgs e) => _ = InvokeAsync(() =>
    {
        Read();
        StateHasChanged();
    });
}
