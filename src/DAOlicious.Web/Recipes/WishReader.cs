using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles.Words;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Reads the recipe search as a wish (docs/features/one-field.md). Words only name what is meant; what a
/// recipe contains is answered by its stored flags, with the same rule as for a person (ADR 0001).
/// </summary>
public sealed class WishReader(IRecipeQuery recipes)
{
    private static readonly Lazy<PersonVocabulary> Vocabulary = new();

    /// <summary>Endings of "glutenfreier", "glutenfreies", which the vocabulary knows as "glutenfrei".</summary>
    private static readonly string[] FreeEndings = ["freier", "freies", "freiem"];

    /// <summary>The view with its search text understood; unchanged for an ordinary search.</summary>
    public RecipeListView Read(RecipeListView view, UiLanguage language)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(language);
        if (view.Query is not { } text)
        {
            return view;
        }

        var foods = new Lazy<IReadOnlyList<string>>(() => recipes.IngredientNames());
        var translated = new Lazy<IReadOnlyList<string>>(() =>
            language.Content.IsOriginal ? [] : recipes.TranslatedIngredientNames(language.Content));
        var sentence = RecipeSentence.Read(text, RecipeWords.For(language.BaseLanguage), IsFood, word => FreeOf(word, IsFood));
        if (sentence.IsPlain)
        {
            return view;
        }

        var terms = sentence.Parts.Where(p => p.Kind == WishKind.Without)
            .Select(p => (p.Word, Term: Vocabulary.Value.Term(PersonVocabulary.Key(p.Word)))).ToList();
        string[] settings = [.. terms.SelectMany(t => t.Term is { } term ? [.. term.Keys, .. term.AsAllergy ?? []] : Array.Empty<string>()).Distinct(StringComparer.Ordinal)];
        return view with
        {
            Wish = new RecipeWish(
                text,
                sentence,
                [.. terms.Where(t => t.Term is not { Keys.Count: > 0 }).Select(t => new LeftOut(Names(t.Word, t.Term?.Food), t.Term is null && !IsGerman(t.Word)))],
                settings.Length == 0 ? null : Suiting(settings, language.Content)),
        };

        bool IsGerman(string word)
        {
            return foods.Value.Any(name => TasteRule.Matches(word, name));
        }

        bool IsFood(string word)
        {
            return Vocabulary.Value.Term(PersonVocabulary.Key(word)) is not null
                || IsGerman(word)
                || translated.Value.Any(name => TasteRule.MatchesTranslated(word, name));
        }
    }

    /// <summary>"Gluten" for "glutenfreier", "Sahne" for "sahnefrei"; null for a word that is free of nothing the app knows.</summary>
    private static string? FreeOf(string word, Func<string, bool> isFood)
    {
        var key = PersonVocabulary.Key(word);
        if (Array.Exists(FreeEndings, e => key.EndsWith(e, StringComparison.Ordinal)))
        {
            key = key[..^2];
        }

        var stems = Vocabulary.Value.FreeStems(key);
        return stems.FirstOrDefault(stem => Vocabulary.Value.Term(stem) is not null) ?? stems.FirstOrDefault(isFood);
    }

    /// <summary>The word as typed, and the food's German names, which recipes are matched with.</summary>
    private static IReadOnlyList<string> Names(string word, string? food) =>
        [.. PersonVocabulary.Names(food ?? word).Append(word).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// The recipes somebody who avoids these could eat as written: no swap, nothing unchecked, no old rating.
    /// </summary>
    private HashSet<string> Suiting(IEnumerable<string> settings, ContentLanguage language)
    {
        var person = PersonChoice.Apply(IntoleranceSettings.Unrestricted with { AvoidLowLactose = true }, null, settings);
        return person is null
            ? []
            : [.. recipes.Query(new RecipeFilter(HideRed: true, Audience: [person.Value.Settings], Language: language))
                .Where(r => r is { Verdict: Verdict.Green, Uncertain: false, HasLegacyFlags: false })
                .Select(r => r.Id)];
    }
}
