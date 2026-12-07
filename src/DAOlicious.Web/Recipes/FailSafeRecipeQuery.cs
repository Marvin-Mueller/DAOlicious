using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Read path for pages whose own data lives elsewhere (the diary in its JSON file): when the
/// recipe DB cannot be read (missing, locked, broken), every call answers as if the recipe
/// were unknown instead of throwing, and <see cref="Failed"/> says so, so the page can keep
/// its own data on screen with a calm notice. Logs the first failure only; one instance per
/// request.
/// </summary>
public sealed partial class FailSafeRecipeQuery(IRecipeQuery inner, ILogger logger) : IRecipeQuery
{
    /// <summary>True once a call to the recipe DB failed.</summary>
    public bool Failed { get; private set; }

    /// <inheritdoc/>
    public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => Guard(() => inner.Query(filter), []);

    /// <inheritdoc/>
    public RecipeDetail? GetById(string id, ContentLanguage? language = null) => Guard(() => inner.GetById(id, language), null);

    /// <inheritdoc/>
    public IReadOnlyList<string> IngredientNames(int max = 800) => Guard(() => inner.IngredientNames(max), []);

    private T Guard<T>(Func<T> read, T fallback)
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (!Failed)
            {
                LogFailed(logger, ex);
            }

            Failed = true;
            return fallback;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Reading the recipe DB failed; showing stored data only")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
