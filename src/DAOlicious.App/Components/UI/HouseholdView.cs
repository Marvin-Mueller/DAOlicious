using DAOlicious.App.Core;
using DAOlicious.App.Household;
using DAOlicious.Web.Navigation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace DAOlicious.App.Components.UI;

/// <summary>
/// Base of pages and sheets over the household's data: every web view keeps its own page, so
/// each one reads again when a sheet changed "Today for", a sync brought something or its address changed.
/// </summary>
public abstract class HouseholdView : ComponentBase, IDisposable
{
    /// <summary>The household on this device.</summary>
    [Inject] protected HouseholdSync Household { get; set; } = null!;

    /// <summary>The app's sign-in.</summary>
    [Inject] protected AppSession Session { get; set; } = null!;

    /// <summary>The recipes to show.</summary>
    [Inject] protected AppRecipes Recipes { get; set; } = null!;

    /// <summary>The web view's address.</summary>
    [Inject] protected NavigationManager Navigation { get; set; } = null!;

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        Household.Changed += Refresh;
        Navigation.LocationChanged += Follow;
        Read();
    }

    /// <summary>Reads what the page shows.</summary>
    protected abstract void Read();

    /// <inheritdoc/>
    public void Dispose()
    {
        Household.Changed -= Refresh;
        Navigation.LocationChanged -= Follow;
        GC.SuppressFinalize(this);
    }

    private void Refresh(object? sender, EventArgs e) => ReadAgain();

    /// <summary>The page's own path: the address may already belong to the next page while this one is being thrown away.</summary>
    private string _path = "";

    /// <inheritdoc/>
    protected override void OnParametersSet() => _path = AppRoutes.PathOnly(Address);

    /// <summary>The address as path and query.</summary>
    protected string Address => "/" + Navigation.ToBaseRelativePath(Navigation.Uri);

    private void Follow(object? sender, LocationChangedEventArgs e)
    {
        if (AppRoutes.PathOnly(Address) == _path)
        {
            ReadAgain();
        }
    }

    private void ReadAgain() => _ = InvokeAsync(() =>
    {
        Read();
        StateHasChanged();
    });
}
