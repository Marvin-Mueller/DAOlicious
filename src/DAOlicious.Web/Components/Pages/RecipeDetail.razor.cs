using DAOlicious.Domain;
using DAOlicious.Web.Household;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.Web.Components.Pages;

/// <summary>
/// Helpers of the recipe page that keep the markup file under the size limit.
/// </summary>
public partial class RecipeDetail
{
    /// <summary>"?fassung=original": the recipe as written instead of the adapted view (ADR 0034).</summary>
    [SupplyParameterFromQuery(Name = UI.RecipeAdaptSwitch.Param)]
    private string? VersionRaw { get; set; }

    /// <summary>The recipe as the party can cook it; null when no substitute changes anything or Red.</summary>
    private DAOlicious.Data.AdaptedRecipe? _adapted;

    private bool ShowAdapted => _adapted is not null && VersionRaw != "original";

    [Inject] private DAOlicious.Web.Import.IImportJobScheduler Jobs { get; set; } = null!;

    [Inject] private DAOlicious.Web.Import.DraftReading Reading { get; set; } = null!;
    [Inject] private IServiceProvider Services { get; set; } = null!;

    /// <summary>Where the written version stands for the party (wish 15c stage 2).</summary>
    private Recipes.WrittenVariantState _written = Recipes.WrittenVariantState.Nothing;

    /// <summary>The accepted written version, evaluated for the party; null when there is none.</summary>
    private DAOlicious.Data.RecipeDetail? _writtenRecipe;

    /// <summary>The text shown: the accepted written version under "Angepasst", else the recipe.</summary>
    private DAOlicious.Data.RecipeDetail ShownRecipe => ShowAdapted && _writtenRecipe is { } written ? written : _recipe!;

    /// <summary>
    /// Steps with the household's own picture (docs/features/step-media.md point 4); they follow the stored
    /// step numbers, so a written version with another step count shows none.
    /// </summary>
    private IReadOnlyCollection<int> OwnPhotoSteps =>
        ShownRecipe.Instructions.Count == _recipe!.Instructions.Count ? [.. _extras.StepPhotos?.Select(p => p.Step) ?? []] : [];

    /// <summary>The derived adapted view, unless the accepted written version replaces it.</summary>
    private DAOlicious.Data.AdaptedRecipe? ShownAdapted => ShowAdapted && _writtenRecipe is null ? _adapted : null;

    private void LoadWritten()
    {
        _written = _adapted is null
            ? Recipes.WrittenVariantState.Nothing
            : Recipes.RecipeVariantEndpoints.StateFor(Id, RecipeQuery, Extras, _audience, Jobs, Reading, Services.CurrentHousehold().Id) ?? Recipes.WrittenVariantState.Nothing;
        _writtenRecipe = Recipes.RecipeVariantEndpoints.AcceptedVersion(_written, Id, RecipeQuery, _audience);
    }

    /// <summary>
    /// Only compares the people's dislikes with the canonical names stored at import and, when
    /// shown translated, the translated items of the lines (no lookup); each note names the
    /// recipe's own line in the shown language. Hot lines (stamped at ingest, docs/plans/kids.md point 4)
    /// follow for each person who likes it mild, unless a dislike note already names that line
    /// for the same person.
    /// </summary>
    private static List<(TasteNote, string)> TasteNotes(DAOlicious.Data.RecipeDetail recipe, IReadOnlyList<PersonProfile> people)
    {
        List<(TasteNote Note, string Line)> dislikes =
        [
            .. TasteRule.Find(people, recipe.Ingredients.Select(i => i.CanonicalName),
                    recipe.IsTranslated ? recipe.Ingredients.Select(i => i.Item) : null)
                .Select(note => (note, recipe.Ingredients.First(i =>
                    string.Equals(i.CanonicalName.Trim(), note.Ingredient, StringComparison.Ordinal)
                    || string.Equals(i.Item?.Trim(), note.Ingredient, StringComparison.Ordinal)).RawText)),
        ];
        var hot = TasteRule.FindHot(people, recipe.Ingredients.Where(i => i.Hot).Select(i => i.RawText))
            .Where(note => !dislikes.Exists(d => d.Note.Person == note.Person && d.Line == note.Ingredient))
            .Select(note => (note, note.Ingredient));
        return [.. dislikes, .. hot];
    }
}
