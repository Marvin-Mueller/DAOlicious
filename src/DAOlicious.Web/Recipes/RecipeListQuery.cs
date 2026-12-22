namespace DAOlicious.Web.Recipes;

/// <summary>Reads the recipe list's view from a request.</summary>
public static class RecipeListQuery
{
    extension(RecipeListView)
    {
        /// <summary>The view a request's query describes; the default view without one.</summary>
        /// <param name="query">The request's query.</param>
        public static RecipeListView From(IQueryCollection? query) =>
            query is null ? new RecipeListView() : RecipeListView.From(name => query[name]);
    }
}
