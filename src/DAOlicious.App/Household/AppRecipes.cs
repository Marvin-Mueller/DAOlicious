using DAOlicious.App.Core;
using DAOlicious.App.Demo;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.App.Household;

/// <summary>
/// The recipes the pages and sheets show: the household's from this device, rated for today's
/// party, or the samples while nobody is signed in.
/// </summary>
/// <param name="household">The household on this device.</param>
/// <param name="session">Whether someone is signed in.</param>
/// <param name="demo">The samples.</param>
public sealed class AppRecipes(HouseholdSync household, AppSession session, DemoRecipes demo)
{
    /// <summary>The samples are shown, because nobody is signed in.</summary>
    public bool Samples => session.State != AppSessionState.SignedIn;

    /// <summary>Today's party; null with the samples and before the first sync.</summary>
    public DeviceParty? Today() => Samples ? null : household.Data?.Today();

    /// <summary>Every recipe rated for the party, in the server's order.</summary>
    public IReadOnlyList<RecipeListItem> All() => Samples ? demo.All : HouseholdRecipes();

    /// <summary>Whom the recipes are rated for.</summary>
    public IReadOnlyList<PersonProfile> People => Samples ? DemoRecipes.People : Today()?.Party.People ?? [];

    /// <summary>One recipe rated for the party; null when there is none.</summary>
    /// <param name="recipeId">The recipe.</param>
    public RecipeDetail? Find(string recipeId) =>
        Samples ? demo.Find(recipeId) : HouseholdRecipe(recipeId);

    /// <summary>One reason of a recipe, null when there is none.</summary>
    /// <param name="recipeId">The recipe.</param>
    /// <param name="number">Its position, from 1, blocking ingredients first.</param>
    public FlaggedIngredientDto? Flag(string recipeId, int number) =>
        Find(recipeId) is { } recipe ? FlagText.BlockingFirst(recipe.Flags).ElementAtOrDefault(number - 1) : null;

    private IReadOnlyList<RecipeListItem> HouseholdRecipes() =>
        household.Data is { } data && data.Today() is { } today ? data.RecipesFor(today.Party) : [];

    private RecipeDetail? HouseholdRecipe(string recipeId) =>
        household.Data is { } data && data.Recipe(recipeId) is { } stored && data.Today() is { } today
            ? DeviceHousehold.Rate(stored, today.Party)
            : null;
}
