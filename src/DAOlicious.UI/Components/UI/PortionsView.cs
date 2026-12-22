using DAOlicious.Domain;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.Web.Components.UI;

/// <summary>What the sheet for a recipe's portions and the fields in it both need to know.</summary>
public abstract class PortionsView : ComponentBase
{
    /// <summary>Portions the amounts are written for; null when the recipe names none.</summary>
    [Parameter] public int? Servings { get; set; }

    /// <summary>Portions the people at the table eat together.</summary>
    [Parameter, EditorRequired] public double Eaten { get; set; }

    /// <summary>The people at the table, without guests.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<PersonProfile> People { get; set; } = [];
}
