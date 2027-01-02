using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Articles;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Journey;
using DAOlicious.Web.Navigation;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.Web.Components.Pages;

/// <summary>
/// Helpers of the recipe page that keep the markup file under the size limit.
/// </summary>
public partial class RecipeDetail
{
    /// <summary>The smallest "tolerated up to" amount someone of the party set for this line (docs/features/personal-thresholds.md), if any.</summary>
    private int? UpTo(FlaggedIngredientDto flag) =>
        _audience.Settings.Select(s => s.UpToFor(flag.CanonicalName)).OfType<int>().Order().FirstOrDefault() is var g and > 0 ? g : null;

    [Parameter] public string Id { get; set; } = "";

    [CascadingParameter] private HttpContext? HttpContext { get; set; }

    /// <summary>Bound as string: a malformed value ("?shopping=x") must not fail the page.</summary>
    [SupplyParameterFromQuery(Name = "shopping")]
    private string? AddedToListRaw { get; set; }

    private int? AddedToList =>
        int.TryParse(AddedToListRaw, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n)
            ? n
            : null;

    /// <summary>"?planned=&lt;day&gt;" after planning.</summary>
    [SupplyParameterFromQuery(Name = DAOlicious.Web.Planning.MealPlanEndpoints.PlannedParam)]
    private string? PlannedRaw { get; set; }

    private DateOnly? PlannedDay => DAOlicious.Web.Planning.MealPlanEndpoints.ParseDay(PlannedRaw);

    /// <summary>"?day-full=&lt;day&gt;" when nothing was planned because that day was full.</summary>
    [SupplyParameterFromQuery(Name = DAOlicious.Web.Planning.MealPlanEndpoints.DayFullParam)]
    private string? DayFullRaw { get; set; }

    private DateOnly? FullDay => DAOlicious.Web.Planning.MealPlanEndpoints.ParseDay(DayFullRaw);

    /// <summary>
    /// One-time "done" states (added to the list, planned, sent to a household): a later
    /// in-place post must not show them again or reopen their sheet.
    /// </summary>
    internal static readonly string[] DoneParams =
        ["shopping", DAOlicious.Web.Planning.MealPlanEndpoints.PlannedParam, DAOlicious.Web.Planning.MealPlanEndpoints.DayFullParam, DAOlicious.Web.Household.RecipeSharing.SentParam, RecipeVoiceEndpoints.Param, CookFinish.Param, DAOlicious.Web.Import.ImportJob.AddedParam];

    /// <summary>"?original=1": show the German original instead of a stored translation.</summary>
    [SupplyParameterFromQuery(Name = "original")]
    private string? OriginalRaw { get; set; }

    private bool ShowOriginal => OriginalRaw == "1";

    /// <summary>"?media=&lt;code&gt;": a photo or video could not be added (RecipeMediaEndpoints).</summary>
    [SupplyParameterFromQuery(Name = "media")]
    private string? MediaProblem { get; set; }

    /// <summary>"?voice=&lt;code&gt;": how adding a recording went (RecipeVoiceEndpoints).</summary>
    [SupplyParameterFromQuery(Name = RecipeVoiceEndpoints.Param)]
    private string? VoiceResult { get; set; }

    /// <summary>"?told=&lt;number&gt;", "?told-left=&lt;number&gt;": what became of a told recipe's recording (TellEndpoints.AfterSave).</summary>
    [SupplyParameterFromQuery(Name = TellEndpoints.TakenParam)]
    private long? ToldTaken { get; set; }

    [SupplyParameterFromQuery(Name = TellEndpoints.LeftParam)]
    private long? ToldLeft { get; set; }

    private ActiveAudience _audience = null!;
    /// <summary>The recipe evaluated for each person alone.</summary>
    private List<(PersonProfile Person, DAOlicious.Data.RecipeDetail Recipe)> _perPerson = [];
    private DAOlicious.Data.RecipeDetail? _stored;
    private List<(TasteNote Note, string Line)> _tastes = [];
    private IReadOnlyList<Recipes.TasteSplit> _tasteSplits = [];
    private IReadOnlyDictionary<string, IReadOnlyList<ToleranceSuspect>>? _suspects;

    private DAOlicious.Data.RecipeDetail? _recipe;
    private RecipeExtras _extras = new("");
    private IReadOnlyList<string> EffectiveTags => RecipeTags.Effective(_recipe?.Tags, _extras);
    private bool _loadError;

    /// <summary>Where the text comes from, when the household should know before it cooks.</summary>
    private string? OriginLine => _recipe?.Origin switch
    {
        "edited" => T["Recipe.Edited"],
        "generated" => T["Recipe.Generated"],
        JourneyRecipes.Origin => T["Recipe.Journey"],
        _ => null,
    };

    private bool HasSource => _recipe?.SourceUrl is { } url && !string.IsNullOrWhiteSpace(url) && url != "manual";

    /// <summary>The old-rating warning; the share text carries the same caveat.</summary>
    private bool ShowsLegacyWarning =>
        _recipe is { HasLegacyFlags: true } && RecipeEvaluation.NeedsFullFlags(_audience.Settings);

    /// <summary>Portions the amounts are for: the household's correction, else the imported number.</summary>
    private int? _servings;
    private DAOlicious.Web.Shopping.ShoppingCost? _cost;
    private double _factor = 1.0;

    private string Line(RecipeIngredientDto line) => Portions.ScaleLine(line.RawText, line.Amount, line.Unit, _factor);
    private string CookUrlFor(string? version) => $"/recipe/{Uri.EscapeDataString(Id)}/cook{UI.RecipeAdaptSwitch.Query(ShowOriginal, version)}";

    /// <summary>"?version=original|unsere": a text as written instead of the adapted view (ADR 0034).</summary>
    [SupplyParameterFromQuery(Name = UI.RecipeAdaptSwitch.Param)]
    private string? VersionRaw { get; set; }

    /// <summary>The chosen text (<see cref="Recipes.RecipeVersion"/>); null = the best one.</summary>
    private string? Version => Recipes.RecipeVersion.Normalize(VersionRaw);

    /// <summary>The recipe as the party can cook it.</summary>
    private AdaptedView _view = AdaptedView.None;

    /// <summary>The lines the shown text goes without, with their reasons, for "Warum?" and paper; none for the original.</summary>
    private IReadOnlyList<DAOlicious.Data.LeftOutReason> LeftOutFor(string? version) =>
        ShowAdaptedFor(version) ? LeftOutLines.ReasonsOf(SplitLines.WithoutPicked(ShownRecipeFor(version), _audience.People, _audience.Guests)) : [];

    /// <summary>
    /// What only the shown written version leaves out: a helper line it adds that somebody does not
    /// tolerate. The recipe's own <paramref name="flags"/> hold no reason for it.
    /// </summary>
    private List<FlaggedIngredientDto> WrittenLeftOut(List<FlaggedIngredientDto> flags, string? version) =>
        ShowAdaptedFor(version) && _writtenRecipe is not null
            ? [.. LeftOutFor(version).Select(l => l.Flag).Where(f => IngredientMarks.PositionOf(flags, f) < 0)]
            : [];

    /// <summary>Every reason the shown text can open, by the position of its sheet.</summary>
    private List<FlaggedIngredientDto> ReasonsFor(List<FlaggedIngredientDto> flags, string? version) => [.. flags, .. WrittenLeftOut(flags, version)];

    private bool ShowAdapted => ShowAdaptedFor(Version);

    private bool ShowAdaptedFor(string? version) => _view.Changes && version is null;

    /// <summary>
    /// The other text the switch can show in place, on the device: only the
    /// adapted view and the same base text as written ("Original · Angepasst", "Unsere · Angepasst"),
    /// which share verdict, reasons and everything else on the page. The original next to our
    /// version is another text and stays a page load. No alternative while the written version
    /// would be asked for by opening "Angepasst": that request needs the server.
    /// </summary>
    private (bool Has, string? Version) Alternative
    {
        get
        {
            if (!_view.Changes)
            {
                return (false, null);
            }

            if (Version is null)
            {
                return (true, _own is null ? Recipes.RecipeVersion.Original : Recipes.RecipeVersion.Ours);
            }

            var sameBase = _own is null || Version == Recipes.RecipeVersion.Ours;
            var asksServer = _written is { Step: Recipes.WrittenVariantStep.CanRequest, LastFailed: false };
            return (sameBase && !asksServer, null);
        }
    }

    /// <summary>What the household's own version changed; null when it keeps none.</summary>
    private DAOlicious.Data.OwnVersionNote? _own;

    /// <summary>
    /// The text to show, unevaluated: the household's base text (our version where it keeps one),
    /// or the original for "?version=original"; <see cref="_own"/> says whether our version exists.
    /// </summary>
    private DAOlicious.Data.RecipeDetail? LoadText(DAOlicious.Data.ContentLanguage language)
    {
        var text = RecipeQuery.GetById(Id, language);
        _own = text?.Own;
        return _own is not null && Version == Recipes.RecipeVersion.Original ? RecipeQuery.GetOriginal(Id, language) : text;
    }

    [Inject] private DAOlicious.Web.Import.IImportJobScheduler Jobs { get; set; } = null!;

    [Inject] private DAOlicious.Web.Import.DraftReading Reading { get; set; } = null!;
    [Inject] private IServiceProvider Services { get; set; } = null!;

    /// <summary>Where the written version stands for the party.</summary>
    private Recipes.WrittenVariantState _written = Recipes.WrittenVariantState.Nothing;

    /// <summary>The accepted written version, evaluated for the party; null when there is none.</summary>
    private DAOlicious.Data.RecipeDetail? _writtenRecipe;

    /// <summary>The text shown: the accepted written version under "Angepasst", else the recipe.</summary>
    private DAOlicious.Data.RecipeDetail ShownRecipeFor(string? version) =>
        ShowAdaptedFor(version) && _writtenRecipe is { } written ? written : _recipe!;

    /// <summary>The written version as stored, when it is the text shown; its evaluated flags lack what concerns nobody at the table.</summary>
    private DAOlicious.Data.RecipeDetail? ShownWrittenFor(string? version) =>
        ShowAdaptedFor(version) && _writtenRecipe is not null ? _written.Variant?.On(_stored!) : null;

    /// <summary>The household's own photos in viewer order (docs/features/own-photos.md).</summary>
    private IReadOnlyList<GalleryPhoto> Photos => RecipeGalleryItems.For(_recipe!.ImagePath, _extras);

    /// <summary>
    /// The own photos the steps' marks open (docs/features/step-media.md point 4); step pictures follow the
    /// stored step numbers, so a written version with another step count marks none.
    /// </summary>
    private IReadOnlyList<GalleryPhoto> StepMarkPhotosFor(string? version) =>
        ShownRecipeFor(version).Instructions.Count == _recipe!.Instructions.Count ? Photos : [];

    /// <summary>The picture that stands for the recipe: an own photo or the source's (docs/features/own-photos.md).</summary>
    private string? ShownImage => RecipeImage.For(_recipe!.ImagePath, _extras);

    /// <summary>The hero opens the photo viewer when an own photo stands for the recipe.</summary>
    private int? HeroViewerIndex => Photos is [{ Shown: true }, ..] ? 0 : null;

    /// <summary>The derived adapted view, unless the accepted written version replaces it.</summary>
    private DAOlicious.Data.AdaptedRecipe? ShownAdaptedFor(string? version) =>
        ShowAdaptedFor(version) && _writtenRecipe is null ? _view.Swaps : null;

    /// <summary>
    /// Portions taken out for the share text, as the adapted ingredient list shows them; none for the
    /// original or a written version (docs/features/split-portion.md).
    /// </summary>
    private IReadOnlyDictionary<DAOlicious.Data.FlaggedIngredientDto, Recipes.PickedSplit>? SplitShareFor(string? version) =>
        ShowAdaptedFor(version) && _writtenRecipe is null ? Recipes.SplitLines.Picked(_recipe!, _audience.People, _audience.Guests) : null;

    /// <summary>
    /// The lines a portion can be offered for: none beside our version, whose original shows no changed
    /// amounts, so the choice would only be bought, never said (docs/features/split-portion.md).
    /// </summary>
    private IReadOnlyList<DAOlicious.Data.RecipeIngredientDto> SplittableLines => _own is null ? _recipe!.Ingredients : [];

    /// <summary>
    /// The left-out names the shown steps drop; none for the original. A written version only works the
    /// substitutes in, so its steps still ask for what is left out.
    /// </summary>
    private IReadOnlyList<string> ShownLeftOutFor(string? version) =>
        ShowAdaptedFor(version) ? LeftOutLines.NamesOf(SplitLines.WithoutPicked(ShownRecipeFor(version), _audience.People, _audience.Guests)) : [];

    /// <summary>The lines the shown list goes without, for the share text; none for the original.</summary>
    private HashSet<int>? ShownLeftOutLinesFor(string? version) =>
        ShowAdaptedFor(version) ? LeftOutLines.IndexesOf(SplitLines.WithoutPicked(ShownRecipeFor(version), _audience.People, _audience.Guests)) : null;

    private void LoadWritten()
    {
        // Written versions adapt the household's base text: our version where it keeps
        // one, else the original. "?version=" shows a text as written, so no adapted view.
        // It has its own steps, so it steps back while a portion is taken out for a taste (CookingMode).
        _written = _view.Swaps is null || _tasteSplits.Any(s => s.Picked)
            ? Recipes.WrittenVariantState.Nothing
            : Recipes.RecipeVariantEndpoints.StateFor(Id, RecipeQuery, Extras, _audience, Jobs, Reading, Services.CurrentHousehold().Id) ?? Recipes.WrittenVariantState.Nothing;
        // Opening "Angepasst" asks for the written version by itself: one
        // background job per recipe and swaps, written at ingest, stored, never at render time.
        // After a failure it waits for a tap, so a broken call is not repeated on every visit.
        if (ShowAdapted && _written is { Step: Recipes.WrittenVariantStep.CanRequest, LastFailed: false } ask)
        {
            // A page loaded ahead was not opened by anyone: the paid call waits for the real view.
            if (HttpContext is not { } context || !Operations.UsageCounting.IsPrefetch(context.Request))
            {
                _ = Jobs.EnqueueVariant(Id, ask.SwapKey, ask.Base);
            }

            _written = ask with { Step = Recipes.WrittenVariantStep.Writing };
        }
        _writtenRecipe = Recipes.RecipeVariantEndpoints.AcceptedVersion(_written, Id, RecipeQuery, _audience);
    }

    /// <summary>
    /// Only compares the people's dislikes with the canonical names stored at import and, when
    /// shown translated, the translated items of the lines (no lookup); each note names the
    /// recipe's own line in the shown language. Hot lines (stamped at ingest, docs/features/kids.md point 4)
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

    /// <summary>Swapping a candidate of tonight's vote: "Zur Wahl" replaces planning (VoteSwapRecipe).</summary>
    private bool Swapping => _swapping ??= DAOlicious.Web.Planning.VoteSwap.Active(HttpContext, Votes, Audiences.Today()) is not null;
    private bool? _swapping;

    /// <summary>Coming from "+" on a day of the week: the dock names the day it plans for.</summary>
    private string? PlanLabel => DAOlicious.Web.Planning.MealPlanEndpoints.Pick(HttpContext, Audiences.Today()) is { } pick
        ? T["Plan.PickFor", DAOlicious.Web.Planning.PlanDates.Relative(pick.Day, Audiences.Today(), T, inline: true)]
        : null;

    /// <summary>Id of the shopping form that the dock's list button submits.</summary>
    private const string ShopFormId = "shop-cta";

    [Inject] private FeatureAreaStore Areas { get; set; } = null!;

    [Inject] private DAOlicious.Web.Kitchens.KitchenStore KitchenStore { get; set; } = null!;

    [Inject] private DeviceMeasures Device { get; set; } = null!;

    /// <summary>How the household's kitchen cooks (docs/plans/kitchen-fit.md); a text as written stays as written.</summary>
    private Kitchen? KitchenFor(string? version) => Recipes.RecipeVersion.AsWritten(version) ? null : KitchenStore.Get();

    /// <summary>The oven temperatures to set in the text shown and in the one that can be swapped in.</summary>
    private IEnumerable<OvenSetting> OvenSettings =>
        new[] { Version }.Concat(Alternative is (true, var other) ? [other] : [])
            .SelectMany(version => ShownRecipeFor(version).Instructions.SelectMany(step => Device.Step(step, KitchenFor(version)).Oven));

    /// <summary>The page's bars, declared once for the web and the native app (ADR 0088).</summary>
    private PageChrome Chrome(string? version)
    {
        var areas = Areas.Get();
        return RecipeChrome.For(T, new(_recipe!.Id, _recipe.Title)
        {
            Favorite = _extras.Favorite,
            Deleted = _extras.DeletedAt is not null,
            HasOwn = _own is not null,
            HasNote = !string.IsNullOrEmpty(_extras.Note),
            CanAddPhoto = _extras.PhotoCount < RecipePhotoStore.MaxPerRecipe,
            CanAddVoice = RecipeVoiceStore.CanAdd(_extras.Voices),
            CanAddVideo = (_extras.Videos?.Count ?? 0) < RecipeVideo.MaxPerRecipe,
            SourceUrl = HasSource ? _recipe.SourceUrl : null,
            // The page's own URL with the anchor: a bare "#vertragen" resolves against <base href="/">
            // and would leave for the recipe list; the query keeps the version shown (?original=1).
            TriedPath = $"{UI.ReturnUrl.Without(HttpContext, DoneParams)}#vertragen",
            CookPath = _recipe.Instructions.Count > 0 ? CookUrlFor(version) : null,
            CanPlan = !Swapping && areas.Shows(FeatureArea.WeekPlan),
            PlanLabel = PlanLabel,
            ShopForm = areas.Shows(FeatureArea.Shopping) && _recipe.Ingredients.Count > 0 ? ShopFormId : null,
            OnList = AddedToList is not null,
        });
    }

    /// <summary>The verdict card's line per person; empty for a party of one.</summary>
    private List<UI.VerdictLines.Person> _verdictPeople = [];

    /// <summary>Each person's own verdict (no scoring: the stored flags against their settings).</summary>
    private void LoadPerPerson(DAOlicious.Data.RecipeDetail? stored)
    {
        _perPerson = stored is null ? [] : [.. _audience.People.Select(p => (p, stored.EvaluatedFor([p.Settings])))];
        _verdictPeople = [.. _perPerson.Select(p => UI.VerdictLines.Person.For(p.Person.Name, p.Recipe))];
    }

    /// <summary>
    /// The "Warum?" rows per person. Under the adapted view the list of changes names what was replaced
    /// or left out, so a row keeps only the ingredients that list misses.
    /// </summary>
    private List<UI.RecipePeopleRows.Person> PeopleRows(List<FlaggedIngredientDto> flags, string? version)
    {
        List<FlaggedIngredientDto> changed = ShowAdaptedFor(version)
            ? [.. LeftOutFor(version).Select(l => l.Flag), .. flags.Where(f => _view.Swaps?.SwapOf(f) is not null)]
            : [];
        return
        [
            .. _perPerson.Select(p => new UI.RecipePeopleRows.Person(p.Person.Name, p.Recipe.Verdict, p.Recipe.Uncertain,
                [
                    .. Deciding(p.Recipe)
                        .Where(f => !changed.Exists(c => IngredientMarks.SameFood(c, f)))
                        .DistinctBy(f => f.DisplayName, StringComparer.OrdinalIgnoreCase)
                        .Select(f => (f.DisplayName, flags.FindIndex(r => IngredientMarks.SameFood(r, f)))),
                ],
                p.Person.Photo)),
        ];
    }

    /// <summary>Who a reason of the whole party concerns.</summary>
    private IReadOnlyList<PersonProfile> ConcernedBy(FlaggedIngredientDto flag) =>
        [.. _perPerson.Where(p => p.Recipe.Flags.Concat(WrittenFlagsOf(p.Person)).Any(f => IngredientMarks.SameFood(f, flag))).Select(p => p.Person)];

    /// <summary>What the shown written version holds for one person alone; empty without one.</summary>
    private IReadOnlyList<FlaggedIngredientDto> WrittenFlagsOf(PersonProfile person) => ShownWrittenFor(null)?.EvaluatedFor([person.Settings]).Flags ?? [];

    /// <summary>
    /// The ingredients behind one person's verdict, as the verdict sentence names them: for red
    /// only the blocking ones (all of them when too many go without a substitute, ADR 0086).
    /// </summary>
    private static IReadOnlyList<FlaggedIngredientDto> Deciding(DAOlicious.Data.RecipeDetail recipe) =>
        recipe.Verdict == Verdict.Red && recipe.Flags.Where(DAOlicious.Web.Components.UI.FlagText.Blocks).ToList() is { Count: > 0 } blocking
            ? blocking
            : recipe.Flags;

    /// <summary>Back from a "Vertrage ich" chip: the sheet opens again on its confirmation.</summary>
    private bool GapNoted => HttpContext!.Request.Query.ContainsKey(DAOlicious.Web.Recipes.RecipeGapEndpoints.PersonParam);

    /// <summary>Id of the "Warum?" sheet with the whole background.</summary>
    internal const string WhySheetId = "why-sheet";

    /// <summary>This page with a text: as requested for the text it opened with, else where the switch leads (js/version-swap.js).</summary>
    private string AddressOf(string? version) =>
        version == Version ? Nav.Uri.Split('#')[0] : UI.RecipeAdaptSwitch.Href(Nav, DoneParams, version);

    /// <summary>"Saison" goes with the seasonal line's substitute, so the chips are a part of each version. The letter stays the party's, as in the nutrition label.</summary>
    private Microsoft.AspNetCore.Components.RenderFragment Facts(string? version) => builder =>
    {
        builder.OpenComponent<UI.RecipeFactChips>(0);
        builder.AddAttribute(1, "data-version-part", "facts");
        builder.AddAttribute(2, nameof(UI.RecipeFactChips.Recipe), ShownRecipeFor(version));
        builder.AddAttribute(3, nameof(UI.RecipeFactChips.Score), _stored?.Scores?.For(_stored.Flags, _audience.Settings));
        builder.AddAttribute(4, nameof(UI.RecipeFactChips.Adapted), ShownAdaptedFor(version));
        builder.AddAttribute(5, nameof(UI.RecipeFactChips.Servings), _servings);
        builder.CloseComponent();
    };
}
