using DAOlicious.App.Core;
using DAOlicious.Data;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.App.Components.UI;

/// <summary>Base of the sheets about one reason of a recipe.</summary>
public abstract class ReasonView : HouseholdView
{
    /// <summary>The recipe.</summary>
    [Parameter] public string Id { get; set; } = "";

    /// <summary>Position of the reason, from 1, blocking ones first.</summary>
    [Parameter] public int Number { get; set; }

    /// <summary>The text the reason is in, as on the recipe page.</summary>
    [SupplyParameterFromQuery(Name = RecipeAdaptSwitch.Param)] public string? Version { get; set; }

    /// <summary>The recipe; null when the device does not have it.</summary>
    protected ShownRecipe? Shown { get; private set; }

    /// <summary>The reason; null when there is none with this number.</summary>
    protected FlaggedIngredientDto? Flag { get; private set; }

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        Read();
    }

    /// <inheritdoc/>
    protected override void Read()
    {
        Shown = Recipes.Find(Id, original: RecipeVersion.Normalize(Version) == RecipeVersion.Original);
        Flag = Shown is null ? null : FlagText.BlockingFirst(Shown.Recipe.Flags).ElementAtOrDefault(Number - 1);
    }
}
