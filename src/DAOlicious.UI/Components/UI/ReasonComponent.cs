using DAOlicious.Data;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.Web.Components.UI;

/// <summary>A component that names ingredients whose tap opens their reason.</summary>
public abstract class ReasonComponent : ComponentBase
{
    /// <summary>All reasons, blocking first; a sheet goes by its position.</summary>
    [Parameter, EditorRequired] public List<FlaggedIngredientDto> Reasons { get; set; } = [];

    /// <summary>Address of a reason's sheet route by its position; null = the sheets are on this page.</summary>
    [Parameter] public Func<int, string>? SheetHref { get; set; }
}
