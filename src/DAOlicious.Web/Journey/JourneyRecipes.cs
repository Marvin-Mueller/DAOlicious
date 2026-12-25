using DAOlicious.Data;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Journey;

/// <summary>
/// How the culinary journey's recipes are told apart (docs/features/journey.md): the ingest
/// (<c>journey.py</c>) stores them in the shared recipe DB as members of a reserved household.
/// </summary>
public static class JourneyRecipes
{
    /// <summary>The reserved household the recipes belong to; ids of real ones are longer.</summary>
    public const string Household = "journey";

    /// <summary>Stored origin of the recipes.</summary>
    public const string Origin = "journey";

    private const string IdPrefix = "journey-";

    /// <summary>Whether <paramref name="recipeId"/> is one of the journey's recipes.</summary>
    public static bool Is(string? recipeId) => recipeId?.StartsWith(IdPrefix, StringComparison.Ordinal) == true;

    /// <summary>The country of a journey recipe, as in <see cref="MapCountry.Code"/>.</summary>
    public static string CountryOf(string recipeId)
    {
        ArgumentNullException.ThrowIfNull(recipeId);
        return recipeId[IdPrefix.Length..];
    }

    /// <summary>
    /// The journey as the request's household sees it; null when the household reads a recipe
    /// DB of its own, which the journey is not part of.
    /// </summary>
    public static HouseholdRecipes? CurrentJourney(this IServiceProvider services) =>
        services.CurrentHousehold().Recipes is null ? services.GetRequiredService<SharedRecipes>().For(Household) : null;
}

/// <summary>
/// A household's recipes, plus single journey recipes it has not taken yet: the recipe page,
/// the plan and the shopping list open them like any other. Lists stay the household's own.
/// </summary>
/// <param name="inner">The household's recipes.</param>
/// <param name="journey">The journey's recipes; null when the household has none.</param>
public sealed class JourneyRecipeQuery(IRecipeQuery inner, IRecipeQuery? journey) : RecipeQueryDecorator(inner)
{
    /// <inheritdoc />
    public override RecipeDetail? GetById(string id, ContentLanguage? language = null) =>
        Inner.GetById(id, language) ?? (JourneyRecipes.Is(id) ? journey?.GetById(id, language) : null);

    /// <inheritdoc />
    public override RecipeDetail? GetOriginal(string id, ContentLanguage? language = null) =>
        Inner.GetOriginal(id, language) ?? (JourneyRecipes.Is(id) ? journey?.GetOriginal(id, language) : null);

    /// <inheritdoc />
    /// <remarks>
    /// Without the written versions the recipe page would take each one for missing and order it again.
    /// </remarks>
    public override IReadOnlyList<StoredVariant> Variants(string recipeId) =>
        Inner.Variants(recipeId) is { Count: > 0 } own
            ? own
            : JourneyRecipes.Is(recipeId) && journey is not null ? journey.Variants(recipeId) : [];
}
