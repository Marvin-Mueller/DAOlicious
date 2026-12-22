using DAOlicious.Data;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;

namespace DAOlicious.Web.Recipes;

/// <summary>The cooking mode's bar in the native app; the web page draws its own slim one.</summary>
public static class CookChrome
{
    /// <summary>Id of the page's button that opens the large timer to set by hand (js/timer-hero.js).</summary>
    public const string TimerButton = "cook-timer-new";

    /// <summary>The bar while cooking one recipe.</summary>
    /// <param name="t">Texts in the reader's language.</param>
    /// <param name="title">The recipe's title.</param>
    public static PageChrome For(Texts t, string title)
    {
        ArgumentNullException.ThrowIfNull(t);
        return new(title)
        {
            Actions = [new("timer", "clock", t["Cook.Timer.New"], new ChromePress(TimerButton))],
            Focus = true,
        };
    }

    /// <summary>Address of the native sheet about a flag's substitute, null when it has none.</summary>
    /// <param name="recipe">The recipe being cooked.</param>
    /// <param name="flag">One of its flags.</param>
    /// <param name="version">The text being cooked (<see cref="RecipeVersion"/>).</param>
    public static string? SwapHref(RecipeDetail recipe, FlaggedIngredientDto flag, string? version = null)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return FlagText.HasSwap(flag)
            ? AppRoutes.Swap(recipe.Id, FlagText.BlockingFirst(recipe.Flags).ToList().IndexOf(flag) + 1, version)
            : null;
    }
}
