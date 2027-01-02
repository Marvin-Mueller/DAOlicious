using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>The search text read as a wish (docs/features/one-field.md).</summary>
public sealed partial record RecipeListView
{
    /// <summary>What the search text asks for; null for an ordinary search. Never part of the address, which keeps the text.</summary>
    public RecipeWish? Wish
    {
        // A copy with another text must not keep the old wish.
        get => field?.Text == Query ? field : null;
        init;
    }

    /// <summary>What narrows the list besides plain words: the filters and the understood parts of the search.</summary>
    public int NarrowingCount => FilterCount + (Wish?.Count ?? 0);

    /// <summary>The part of the search text that names a dish or an ingredient.</summary>
    public string? SearchWords => Wish is { } wish ? wish.Words : Query;

    /// <summary>Whether what is at home decides, by the filter or by the words.</summary>
    private bool UsesPantry => FromPantry || Wish is { FromPantry: true };

    /// <summary>The same view without one understood part (its chip's remove link).</summary>
    public RecipeListView WithoutPart(WishPart part)
    {
        // Filler left alone ("mit dem") asks for nothing and would be searched as it stands.
        var rest = Wish is { Words: null, Sentence.Parts.Count: 1 } ? "" : RecipeSentence.Without(Query ?? "", part);
        return this with { Query = rest.Length == 0 ? null : rest };
    }

    /// <summary>How well a recipe matches the search; 0 = not at all.</summary>
    private int SearchScore(RecipeSearch search, RecipeListItem recipe, IReadOnlyDictionary<string, RecipeExtras> extras, int? month) =>
        Wish is { } wish
            ? wish.Score(recipe, extras.GetValueOrDefault(recipe.Id), month, () => SearchTerms(recipe, extras))
            : search.Score(recipe.Title, SearchTerms(recipe, extras));
}
