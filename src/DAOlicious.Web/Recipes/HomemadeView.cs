using DAOlicious.Data;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The household's homemade links as the recipe page shows them (ADR 0073), read once per
/// request: which line counts as which own recipe, what an own recipe stands for, and whether a
/// link is being set right now. Moving an own recipe to the trash removes its links
/// (<see cref="HomemadeEndpoints.UnlinkAll"/>); until that job is done, a link to a recipe in the
/// trash is not shown. Reads only stored data.
/// </summary>
public sealed class HomemadeView(IRecipeQuery recipes, RecipeExtrasStore extras, IImportJobScheduler jobs, string householdId)
{
    /// <summary>How many recent jobs are searched for a running link.</summary>
    private const int RecentJobs = 50;

    /// <summary>How many own recipes a substitute sheet offers; more would bury the substitute.</summary>
    private const int MaxCandidates = 2;

    /// <summary>The household's links whose recipe is not in the trash.</summary>
    public IReadOnlyList<StoredHomemadeLink> Links => field ??= Load();

    /// <summary>The link a recipe line follows, by its canonical name; null when it is bought.</summary>
    public StoredHomemadeLink? ForLine(RecipeIngredientDto line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return For(line.CanonicalName);
    }

    /// <summary>The link of <paramref name="ingredient"/>; null when the household has none.</summary>
    public StoredHomemadeLink? For(string? ingredient)
    {
        var key = StoredHomemadeLink.Key(ingredient);
        return key.Length == 0 ? null : Links.FirstOrDefault(l => StoredHomemadeLink.Key(l.CanonicalName) == key);
    }

    /// <summary>How many of the household's recipes outside the trash have a line of <paramref name="ingredient"/>.</summary>
    public int Uses(string ingredient)
    {
        var deleted = extras.DeletedIds();
        return recipes.RecipesWith(ingredient).Count(id => !deleted.Contains(id));
    }

    /// <summary>
    /// Own recipes that can stand in for a flagged line of the recipe <paramref name="hostId"/>, by
    /// their title. None for a flag that already comes from an own recipe, or while its ingredient
    /// is linked (the rating follows as soon as the job is done). A recipe with a line of the
    /// ingredient itself ("Kräuterbutter" with butter) is none: the ingest drops such a cycle.
    /// </summary>
    public IReadOnlyList<RecipeDetail> CandidatesFor(FlaggedIngredientDto flag, string hostId)
    {
        ArgumentNullException.ThrowIfNull(flag);
        if (flag is not { Via: null, CanonicalName: { Length: > 0 and <= PythonRecipeImporter.MaxIngredientLength } ingredient } || For(ingredient) is not null)
        {
            return [];
        }

        var key = StoredHomemadeLink.Key(ingredient);
        var deleted = extras.DeletedIds();
        return [.. recipes.RecipesNamed(ingredient)
            .Where(id => !deleted.Contains(id) && !string.Equals(id, hostId, StringComparison.Ordinal))
            .Select(id => recipes.GetById(id))
            .OfType<RecipeDetail>()
            .Where(r => !r.Ingredients.Any(l => string.Equals(StoredHomemadeLink.Key(l.CanonicalName), key, StringComparison.Ordinal)))
            .Take(MaxCandidates)];
    }

    /// <summary>What the own recipe <paramref name="recipeId"/> stands for, by ingredient.</summary>
    public IReadOnlyList<StoredHomemadeLink> Of(string recipeId) =>
        [.. Links.Where(l => string.Equals(l.RecipeId, recipeId, StringComparison.Ordinal))];

    /// <summary>Title of the own recipe a carried flag came from (<c>via</c>); null when unknown.</summary>
    public string? TitleOf(string? recipeId) =>
        recipeId is null ? null : Links.FirstOrDefault(l => string.Equals(l.RecipeId, recipeId, StringComparison.Ordinal))?.Title;

    /// <summary>
    /// A link or unlink of this household is still queued or running: the ratings it changes
    /// are not written yet.
    /// </summary>
    public bool Busy => jobs.Recent(RecentJobs).Any(j => j.Kind == ImportJobKind.Homemade && !j.IsFinished && j.IsFor(householdId));

    private List<StoredHomemadeLink> Load()
    {
        var deleted = extras.DeletedIds();
        return [.. recipes.HomemadeLinks().Where(l => !deleted.Contains(l.RecipeId))];
    }
}
