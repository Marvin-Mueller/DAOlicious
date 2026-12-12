using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Articles;

/// <summary>
/// A cooking course path (docs/features/course-paths.md): a short, ordered series of knowledge articles and kinds of
/// dishes, read from <c>Articles/Paths/&lt;id&gt;.md</c>. Never a fixed recipe: a
/// <see cref="CourseStep"/> to cook names stored fields, and the household's own recipes fill it.
/// </summary>
/// <param name="Id">File name without extension, also the URL: <c>/knowledge/course/&lt;id&gt;</c>.</param>
/// <param name="For">The elimination diet whose phase card links the path; null for none.</param>
/// <param name="Reviewed">Month of the last check of the why lines (day is always 1).</param>
/// <param name="Steps">The steps in order (3 to 7).</param>
/// <param name="Texts">Text per language code (de, en, es).</param>
public sealed record CoursePath(
    string Id,
    EliminationDiet? For,
    DateOnly Reviewed,
    IReadOnlyList<CourseStep> Steps,
    IReadOnlyDictionary<string, CoursePathText> Texts)
{
    /// <summary>The steps one cooks (the ones that carry progress).</summary>
    public IEnumerable<CourseStep> CookSteps => Steps.Where(s => s.Article is null);
}

/// <summary>One language of a path: title, short title, intro lines and one why line per step.</summary>
public sealed record CoursePathText(string Title, string ShortTitle, IReadOnlyList<string> Intro, IReadOnlyList<string> Why);

/// <summary>
/// One step of a path: either an article to read (<see cref="Article"/>) or a kind of dish to
/// cook, described only by stored fields (docs/features/course-paths.md point 2). The words of a cook step all
/// have to hold:
/// <list type="bullet">
/// <item><c>green</c>: Green for the party as it is; <c>yellow</c>: Yellow, so with a marked substitute.</item>
/// <item><c>category:&lt;key&gt;</c>: the recipe carries this category (the household's own choice first).</item>
/// <item><c>main:&lt;name&gt;</c>: a line that defines the dish has this canonical name.</item>
/// <item><c>fresh</c>: the dish has fish, seafood or meat, the foods whose histamine rises with storage.</item>
/// </list>
/// </summary>
/// <param name="Article">Article id for a read step; null for a cook step.</param>
/// <param name="Words">The criteria of a cook step; empty for a read step.</param>
public sealed record CourseStep(string? Article, IReadOnlyList<string> Words)
{
    /// <summary>Foods the <c>fresh</c> word looks for in the stored traits.</summary>
    public const FoodTraits FreshTraits = FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs | FoodTraits.Meat;

    /// <summary>true for a word of the cook vocabulary (the parser rejects all others).</summary>
    public static bool IsKnown(string? word) =>
        word is "green" or "yellow" or "fresh"
        || (word?.StartsWith("category:", StringComparison.Ordinal) == true && word.Length > 9)
        || (word?.StartsWith("main:", StringComparison.Ordinal) == true && word.Length > 5);

    /// <summary>
    /// Whether <paramref name="recipe"/> is a dish of this step. <paramref name="recipe"/>'s
    /// verdict is the one for the party it was queried for; <paramref name="extras"/> carries
    /// the household's own categories. Pure: only stored fields, no lookup.
    /// </summary>
    public bool Matches(RecipeListItem recipe, RecipeExtras? extras)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return Article is null && Words.All(word => word switch
        {
            "green" => recipe.Verdict == Verdict.Green,
            "yellow" => recipe.Verdict == Verdict.Yellow,
            "fresh" => recipe.Traits is { } traits && (traits & FreshTraits) != 0,
            _ when word.StartsWith("category:", StringComparison.Ordinal) =>
                RecipeTags.Has(RecipeTags.Effective(recipe.Tags, extras), word[9..]),
            _ when word.StartsWith("main:", StringComparison.Ordinal) =>
                (recipe.MainIngredients ?? []).Contains(word[5..], StringComparer.OrdinalIgnoreCase),
            _ => false,
        });
    }
}
