using System.Data.Common;
using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Read path for pages whose own data lives elsewhere (the diary in its JSON file): when the
/// recipe DB cannot be read (missing, locked, broken), every call answers as if the recipe
/// were unknown instead of throwing, and <see cref="Failed"/> says so, so the page can keep
/// its own data on screen with a calm notice. After the first failure it stops asking the DB
/// (a locked file would otherwise wait for the command timeout on every call). Logs the first
/// failure only; one instance per request. Only DB and file errors count as an outage;
/// cancellation and programming errors still throw.
/// </summary>
public sealed partial class FailSafeRecipeQuery(IRecipeQuery inner, ILogger logger) : IRecipeQuery
{
    /// <summary>True once a call to the recipe DB failed.</summary>
    public bool Failed { get; private set; }

    /// <inheritdoc/>
    public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => Guard(() => inner.Query(filter), []);

    /// <inheritdoc/>
    public RecipeDetail? GetById(string id, ContentLanguage? language = null) => Guard(() => inner.GetById(id, language), null);

    /// <inheritdoc />
    public RecipeDetail? GetOriginal(string id, ContentLanguage? language = null) => Guard(() => inner.GetOriginal(id, language), null);

    /// <inheritdoc/>
    public IReadOnlyList<string> IngredientNames(int max = 800) => Guard(() => inner.IngredientNames(max), []);

    /// <inheritdoc />
    public IReadOnlyList<string> TranslatedIngredientNames(ContentLanguage language) => Guard(() => inner.TranslatedIngredientNames(language), []);

    /// <inheritdoc/>
    public bool IsShared(string id) => Guard(() => inner.IsShared(id), false);

    /// <inheritdoc/>
    public IReadOnlyList<StoredVariant> Variants(string recipeId) => Guard(() => inner.Variants(recipeId), []);

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> ImageTones() => Guard(inner.ImageTones, new Dictionary<string, string>());

    /// <inheritdoc/>
    public IReadOnlyList<StoredHomemadeLink> HomemadeLinks() => Guard(inner.HomemadeLinks, []);

    /// <inheritdoc/>
    public IReadOnlyList<string> RecipesWith(string ingredient) => Guard(() => inner.RecipesWith(ingredient), []);

    /// <inheritdoc/>
    public IReadOnlyList<string> RecipesNamed(string ingredient) => Guard(() => inner.RecipesNamed(ingredient), []);

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> TranslatedIngredients() =>
        Guard(inner.TranslatedIngredients, new Dictionary<string, IReadOnlyList<string>>());

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> IngredientIcons() => Guard(inner.IngredientIcons, new Dictionary<string, string>());

    private T Guard<T>(Func<T> read, T fallback)
    {
        if (Failed)
        {
            return fallback;
        }

        try
        {
            return read();
        }
        catch (Exception ex) when (IsOutage(ex))
        {
            LogFailed(logger, ex);
            Failed = true;
            return fallback;
        }
    }

    /// <summary>
    /// SqliteException is a DbException; a missing or locked file can also surface as
    /// IOException or InvalidOperationException (connection could not be opened).
    /// </summary>
    internal static bool IsOutage(Exception ex) =>
        ex is DbException or IOException or (InvalidOperationException and not ObjectDisposedException);

    [LoggerMessage(Level = LogLevel.Error, Message = "Reading the recipe DB failed; showing stored data only")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
