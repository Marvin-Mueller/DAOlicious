using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core;

/// <summary>Recipes to look at while nobody is signed in.</summary>
/// <param name="Recipes">Made-up recipes, stored with flags like real ones.</param>
/// <param name="Person">Whom they are rated for.</param>
public sealed record SampleRecipes(IReadOnlyList<AppStoredRecipe> Recipes, PersonProfile Person);

/// <summary>A recipe as a screen shows it.</summary>
/// <param name="Recipe">The chosen text, rated for the party.</param>
/// <param name="Party">Who it is rated for.</param>
/// <param name="Guests">Guests who only count for the amounts.</param>
/// <param name="Servings">Portions the household set for the recipe, else those of the version it keeps, also while the original is shown; null when neither is known.</param>
/// <param name="Factor">What its amounts are multiplied by for everyone at the table.</param>
/// <param name="Unscaled">The amounts are as written, because the text shown names no portions and nobody set any.</param>
/// <param name="Each">The recipe rated for each person alone.</param>
/// <param name="Own">What the household's own version changed, also while the original is shown; null without one.</param>
/// <param name="Extras">The household's additions, if any.</param>
/// <param name="Homemade">The household's own recipes that stand for lines of this one (ADR 0073).</param>
public sealed record ShownRecipe(
    RecipeDetail Recipe,
    PartySelection Party,
    int Guests,
    int? Servings,
    double Factor,
    bool Unscaled,
    IReadOnlyList<(PersonProfile Person, RecipeDetail Recipe)> Each,
    OwnVersionNote? Own,
    AppRecipeExtras? Extras,
    IReadOnlyList<StoredHomemadeLink> Homemade)
{
    /// <summary>Portions the people at the table eat together, guests included.</summary>
    public double Eaten => PortionFactors.Default.Sum(Party.People, Guests);
}

/// <summary>Whether there are recipes to show.</summary>
public enum AppRecipesState
{
    /// <summary>On their way, or the kept sign-in has not been read yet.</summary>
    Loading = 0,

    /// <summary>They never arrived; <see cref="HouseholdSync.Problem"/> says why.</summary>
    Failed = 1,

    /// <summary>The household has none.</summary>
    Empty = 2,

    /// <summary>There are some, though maybe none that fits.</summary>
    Ready = 3,
}

/// <summary>
/// The recipes the pages and sheets show: the household's from this device, rated for today's
/// party, or the samples while nobody is signed in. Only reads; <see cref="HouseholdSync"/> loads
/// them and says when to read again.
/// </summary>
/// <param name="household">The household on this device.</param>
/// <param name="session">Whether someone is signed in.</param>
/// <param name="samples">The samples.</param>
public sealed class AppRecipes(HouseholdSync household, AppSession session, SampleRecipes samples)
{
    private readonly PartySelection _sampleParty = PartySelection.Resolve(null, samples.Person.Id, [samples.Person], []);

    /// <summary>The samples are shown, because nobody is signed in.</summary>
    public bool Samples => session.State == AppSessionState.SignedOut;

    /// <summary>Whether there is something to show, and if not, why.</summary>
    public AppRecipesState State => (Samples, Arrived) switch
    {
        (true, _) => AppRecipesState.Ready,
        (_, { } data) when data.Recipes().Count > 0 => AppRecipesState.Ready,
        (_, not null) => AppRecipesState.Empty,
        _ when session.State == AppSessionState.Starting || household.Syncing => AppRecipesState.Loading,
        _ => AppRecipesState.Failed,
    };

    /// <summary>The household's data once it is complete and readable by this build: people first, recipes last.</summary>
    private DeviceData? Arrived => household.Data is { HasRecipes: true, Household: not null } data ? data : null;

    /// <summary>Today's party; null with the samples and before the first sync.</summary>
    public DeviceParty? Today() => household.Data?.Today();

    /// <summary>Every recipe rated for the party, in the server's order.</summary>
    public IReadOnlyList<RecipeListItem> All() =>
        Samples ? [.. samples.Recipes.Select(r => r.Recipe.ListItem(r.AddedAt, _sampleParty.Settings))] : HouseholdRecipes();

    /// <summary>Whom the recipes are rated for.</summary>
    public IReadOnlyList<PersonProfile> People => Samples ? _sampleParty.People : Today()?.Party.People ?? [];

    /// <summary>What the household keeps with its recipes, by recipe; those without anything are left out.</summary>
    public IReadOnlyDictionary<string, AppRecipeExtras> Kept() =>
        (Arrived?.Recipes() ?? []).Where(r => r.Extras is not null).ToDictionary(r => r.Recipe.Id, r => r.Extras!, StringComparer.Ordinal);

    /// <summary>
    /// The notes among the recipe changes the server did not take, so nobody loses what they wrote; empty
    /// when only other changes were refused, null when it took all.
    /// </summary>
    public IReadOnlyList<string>? RefusedNotes() =>
        household.Data?.Refused().OfType<RecipeChange>().ToList() is { Count: > 0 } refused
            ? [.. refused.OfType<NoteWritten>().Select(n => n.Note).OfType<string>()]
            : null;

    /// <summary>One recipe rated for the party; null when the device does not have it.</summary>
    /// <param name="recipeId">The recipe.</param>
    /// <param name="original">The original instead of the household's own version.</param>
    public ShownRecipe? Find(string recipeId, bool original = false)
    {
        var (stored, party, guests) = Samples
            ? (samples.Recipes.FirstOrDefault(r => r.Recipe.Id == recipeId), _sampleParty, 0)
            : (Arrived?.StoredRecipe(recipeId), Today()?.Party, Today()?.Guests ?? 0);
        return stored is null || party is null
            ? null
            : Show(stored, party, guests, original, Samples ? null : household.Data?.Photos.Shown(DeviceData.PhotoOf(stored)));
    }

    private IReadOnlyList<RecipeListItem> HouseholdRecipes() =>
        Arrived is { } data && data.Today() is { } today ? data.RecipesFor(today.Party) : [];

    private static ShownRecipe Show(AppStoredRecipe stored, PartySelection party, int guests, bool original, string? photo)
    {
        // One picture for both versions, as on the web. The stored colour is the source picture's.
        var text = (original && stored.Original is { } first ? first : stored.Recipe) with
        {
            ImagePath = photo,
            ImageTone = stored.Photo is null ? stored.Recipe.ImageTone : null,
        };
        // The portions sheet sets one number for the recipe, not for a version, so it is only offered when the kept one has none.
        var servings = stored.Extras?.Servings ?? stored.Recipe.Servings;
        // Each text's amounts belong to its own number: our version may be written for other portions than the original.
        var written = stored.Extras?.Servings ?? text.Servings;
        return new(
            DeviceHousehold.Rate(text, party),
            party,
            guests,
            servings,
            Portions.Factor(written, PortionFactors.Default.Sum(party.People, guests)),
            written is null,
            [.. party.People.Select(p => (p, text.EvaluatedFor([p.Settings])))],
            stored.Recipe.Own,
            stored.Extras,
            stored.Homemade ?? []);
    }
}
