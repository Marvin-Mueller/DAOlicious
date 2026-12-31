using DAOlicious.Data;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.Web.Components.UI;

/// <summary>What the rows of facts under a recipe's title share; the version switch swaps each as one part.</summary>
public abstract class RecipeFactsBase : ComponentBase
{
    /// <summary>Extra attributes on the wrapper (data-version-part on the recipe page).</summary>
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? Attributes { get; set; }

    /// <summary>The recipe as shown, evaluated for "Today for".</summary>
    [Parameter, EditorRequired] public RecipeDetail Recipe { get; set; } = null!;

    /// <summary>Servings the amounts are for; null when the recipe names none, then nothing scales.</summary>
    [Parameter] public int? Servings { get; set; }
}
