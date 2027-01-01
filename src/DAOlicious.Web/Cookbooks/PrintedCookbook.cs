using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Cookbooks;

/// <summary>A favourite, as the choice of recipes lists it.</summary>
/// <param name="Id">The recipe.</param>
/// <param name="Title">Title in the reader's language.</param>
/// <param name="Chapter">Its chapter: a category (<see cref="Recipes.RecipeTags"/>); null for recipes without one.</param>
/// <param name="Included">Whether it is in the book.</param>
/// <param name="HasPhoto">Whether it has a photo large enough for the cover.</param>
public sealed record CookbookChoice(string Id, string Title, string? Chapter, bool Included, bool HasPhoto);

/// <summary>A recipe of the book.</summary>
/// <param name="Id">The recipe.</param>
/// <param name="Chapter">Its chapter; null for recipes without a category.</param>
/// <param name="Sheet">What its sheet prints.</param>
public sealed record CookbookRecipe(string Id, string? Chapter, MenuRecipe Sheet)
{
    /// <summary>The household's note; null without one and in a book to give away.</summary>
    public string? Note { get; init; }

    /// <summary>More own photos, below the text.</summary>
    public IReadOnlyList<string> Photos { get; init; } = [];

    /// <summary>Web address it was imported from; null for the household's own recipes.</summary>
    public string? Address { get; init; }

    /// <summary>The printed book it comes from; null when none is named.</summary>
    public Recipes.BookReference? Book { get; init; }

    /// <summary>Its steps belong to someone else and stay out: the sheet leads to them instead.</summary>
    public bool StepsElsewhere { get; init; }
}

/// <summary>The household's cookbook, ready to print (docs/features/printed-cookbook.md).</summary>
/// <param name="Choices">Every favourite, by chapter and title.</param>
/// <param name="Recipes">The recipes in the book, numbered in this order.</param>
/// <param name="Household">Whom the substitutes and verdicts are for.</param>
/// <param name="Cover">Recipe whose photo is on the cover; null without one.</param>
/// <param name="UsualCover">Recipe whose photo is there unless another one was chosen.</param>
public sealed record PrintedCookbook(
    IReadOnlyList<CookbookChoice> Choices, IReadOnlyList<CookbookRecipe> Recipes, ActiveAudience Household, CookbookRecipe? Cover, CookbookRecipe? UsualCover)
{
    /// <summary>Most recipes of one book: a phone has to hold every photo at once to print it.</summary>
    public const int MaxRecipes = 60;

    /// <summary>More favourites were chosen than the book holds.</summary>
    public bool Overfull { get; init; }

    /// <summary>Chosen recipes a gift leaves out: another household wrote them, and nothing says where to find them.</summary>
    public int NotGiven { get; init; }
}
