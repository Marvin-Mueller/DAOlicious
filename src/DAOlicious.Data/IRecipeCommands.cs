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
}

/// <summary>A deleted recipe.</summary>
/// <param name="Id">Recipe id.</param>
/// <param name="Title">Title, for the confirmation.</param>
/// <param name="ImagePath">Web path of its downloaded image (e.g. <c>/recipe-images/x.jpg</c>), if any.</param>
public sealed record RecipeDeletion(string Id, string Title, string? ImagePath);
