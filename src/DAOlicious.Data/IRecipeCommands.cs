namespace DAOlicious.Data;

/// <summary>
/// The few writes the runtime may do on the recipe DB (ADR 0013): user actions that
/// score nothing and need no network. Everything that changes flags goes through the ingest.
/// </summary>
public interface IRecipeCommands
{
    /// <summary>Deletes one recipe for good (the trash purge, after the undo period).</summary>
    /// <returns>What was deleted (for cleaning up its image), or null if the id was not found.</returns>
    RecipeDeletion? Delete(string id);

    /// <summary>
    /// Gives household <paramref name="toHousehold"/> the recipe as well (wish 17e): one more
    /// membership, never a copy of the row (ADR 0036). Only a recipe the sharing household sees.
    /// </summary>
    /// <returns>True when the other household has the recipe afterwards.</returns>
    bool Share(string id, string toHousehold, DateTimeOffset at) => false;

    /// <summary>
    /// Removes the household's own version of the recipe (wish 43b, docs/features/our-version.md):
    /// the original shows again. Nothing is rated, the recipe row stays.
    /// </summary>
    /// <returns>True when an own version was removed.</returns>
    bool DeleteOwnVersion(string id) => false;
}

/// <summary>A deleted recipe.</summary>
/// <param name="Id">Recipe id.</param>
/// <param name="Title">Title, for the confirmation.</param>
/// <param name="ImagePath">Web path of its downloaded image (e.g. <c>/recipe-images/x.jpg</c>), if any.</param>
public sealed record RecipeDeletion(string Id, string Title, string? ImagePath);
