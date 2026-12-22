using DAOlicious.App.Core;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.App.Components.UI;

/// <summary>
/// Base of pages and sheets that show recipes: each has a web view of its own, so each one reads
/// again when the household arrived, changed or left the device.
/// </summary>
public abstract class RecipesView : ComponentBase, IDisposable
{
    /// <summary>The recipes on the device.</summary>
    [Inject] protected DeviceRecipes Recipes { get; set; } = null!;

    /// <summary>Reads what the page shows; also called when its address changed.</summary>
    protected abstract void Read();

    /// <inheritdoc/>
    protected override void OnInitialized() => Recipes.Changed += Refresh;

    /// <inheritdoc/>
    protected override void OnParametersSet() => Read();

    /// <inheritdoc/>
    public void Dispose()
    {
        Recipes.Changed -= Refresh;
        GC.SuppressFinalize(this);
    }

    private void Refresh(object? sender, EventArgs e) => _ = InvokeAsync(() =>
    {
        Read();
        StateHasChanged();
    });
}
