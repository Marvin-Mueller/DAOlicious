using DAOlicious.App.Core;
using DAOlicious.App.Demo;
using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.App.Household;

/// <summary>
/// The recipes the pages and sheets show: the household's from this device, rated for today's
/// party, or the samples while nobody is signed in.
/// </summary>
/// <param name="keeper">The household on this device.</param>
/// <param name="session">Whether someone is signed in.</param>
/// <param name="demo">The samples.</param>
public sealed class AppRecipes(HouseholdKeeper keeper, AppSession session, DemoRecipes demo)
{
    /// <summary>The samples are shown, because nobody is signed in.</summary>
    public bool Samples => session.State != AppSessionState.SignedIn;

    /// <summary>Today's party; null with the samples and before the first sync.</summary>
    public DeviceParty? Today() => Samples ? null : keeper.Data?.Today();

    /// <summary>Every recipe rated for the party, in the server's order.</summary>
    public IReadOnlyList<RecipeListItem> All() => Samples ? demo.All : HouseholdRecipes();

    /// <summary>Whom the recipes are rated for.</summary>
    public IReadOnlyList<PersonProfile> People => Samples ? demo.People : Today()?.Party.People ?? [];

    /// <summary>One recipe as the list shows it; null when there is none.</summary>
    /// <param name="recipeId">The recipe.</param>
    public RecipeListItem? Find(string recipeId) => All().FirstOrDefault(r => r.Id == recipeId);

    /// <summary>What is marked in a recipe, blocking ingredients first.</summary>
    /// <param name="recipeId">The recipe.</param>
    public IReadOnlyList<FlaggedIngredientDto> FlagsOf(string recipeId) =>
        Samples ? demo.FlagsOf(recipeId) : HouseholdFlags(recipeId);

    /// <summary>One reason of a recipe, null when there is none.</summary>
    /// <param name="recipeId">The recipe.</param>
    /// <param name="number">Its position, from 1.</param>
    public FlaggedIngredientDto? Flag(string recipeId, int number) => FlagsOf(recipeId).ElementAtOrDefault(number - 1);

    private IReadOnlyList<RecipeListItem> HouseholdRecipes() =>
        keeper.Data is { } data && data.Today() is { } today ? data.RecipesFor(today.Party) : [];

    private IReadOnlyList<FlaggedIngredientDto> HouseholdFlags(string recipeId) =>
        keeper.Data is { } data && data.Recipe(recipeId) is { } stored && data.Today() is { } today
            ? DeviceHousehold.Rate(stored, today.Party).Flags
            : [];
}
