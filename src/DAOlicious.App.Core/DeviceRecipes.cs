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
/// <param name="Factor">What its amounts are multiplied by for the party.</param>
/// <param name="Each">The recipe rated for each person alone.</param>
/// <param name="Own">What the household's own version changed, also while the original is shown; null without one.</param>
/// <param name="Extras">The household's additions, if any.</param>
public sealed record ShownRecipe(
    RecipeDetail Recipe,
    PartySelection Party,
    double Factor,
    IReadOnlyList<(PersonProfile Person, RecipeDetail Recipe)> Each,
    OwnVersionNote? Own,
    AppRecipeExtras? Extras);

/// <summary>
/// The recipes the app's screens show, rated on the device for the default "Today for": the
/// household's from <see cref="DeviceData"/> when signed in, else the samples. Loads them after a
/// sign-in and deletes them after a sign-out.
/// </summary>
public sealed class DeviceRecipes : IDisposable
{
    private readonly AppSession _session;
    private readonly DeviceData _data;
    private readonly SampleRecipes _samples;
    private readonly PartySelection _sampleParty;
    private readonly Lock _gate = new();
    private bool _signedIn;

    /// <summary>Follows <paramref name="session"/> from now on.</summary>
    public DeviceRecipes(AppSession session, DeviceData data, SampleRecipes samples)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(samples);
        (_session, _data, _samples) = (session, data, samples);
        _sampleParty = PartySelection.Resolve(null, samples.Person.Id, [samples.Person], []);
        _signedIn = session.State == AppSessionState.SignedIn;
        session.Changed += Follow;
    }

    /// <summary>Raised when the screens should read again, on any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>Why the last <see cref="RefreshAsync"/> did not get everything; null when it did.</summary>
    public AppApiFailure? Problem { get; private set; }

    /// <summary>What <see cref="Changed"/> last set off, for tests.</summary>
    internal Task Following { get; private set; } = Task.CompletedTask;

    /// <summary>The recipe list for the party without red ones, as the web's first look; null until the household has arrived.</summary>
    public IReadOnlyList<RecipeListItem>? List()
    {
        if (Party() is not { } party)
        {
            return null;
        }

        var stored = _session.State == AppSessionState.SignedIn ? _data.Recipes() : _samples.Recipes;
        var rated = stored.Select(r => (r.AddedAt, Recipe: DeviceHousehold.Rate(r.Recipe, party)));
        // The samples keep their red one: it shows what the light means.
        return [.. rated.Where(r => _session.State != AppSessionState.SignedIn || r.Recipe.Verdict != Verdict.Red).Select(r => Item(r.Recipe, r.AddedAt))];
    }

    /// <summary>One recipe; null when the device does not have it.</summary>
    /// <param name="id">The recipe.</param>
    /// <param name="original">The original instead of the household's own version.</param>
    public ShownRecipe? Find(string id, bool original = false)
    {
        var stored = _session.State == AppSessionState.SignedIn
            ? _data.StoredRecipe(id)
            : _samples.Recipes.FirstOrDefault(r => r.Recipe.Id == id);
        if (stored is null || Party() is not { } party)
        {
            return null;
        }

        var text = original && stored.Original is { } first ? first : stored.Recipe;
        return new(
            DeviceHousehold.Rate(text, party),
            party,
            Portions.Factor(stored.Extras?.Servings ?? text.Servings, PortionFactors.Default.Sum(party.People)),
            [.. party.People.Select(p => (p, text.EvaluatedFor([p.Settings])))],
            stored.Recipe.Own,
            stored.Extras);
    }

    /// <summary>Sends what waits and loads what changed; nothing to do while nobody is signed in.</summary>
    public async Task RefreshAsync(CancellationToken cancel = default)
    {
        if (_session.State != AppSessionState.SignedIn)
        {
            return;
        }

        Problem = await _data.SyncAsync(cancel).ConfigureAwait(false);
        if (Problem == AppApiFailure.SignedOut)
        {
            // Ended on the server, e.g. from another device: the session finds out and forgets it.
            await _session.RestoreAsync(cancel).ConfigureAwait(false);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc/>
    public void Dispose() => _session.Changed -= Follow;

    private PartySelection? Party() =>
        _session.State == AppSessionState.SignedIn ? _data.Household?.Party(null) : _sampleParty;

    private void Follow(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            var signedIn = _session.State == AppSessionState.SignedIn;
            if (signedIn != _signedIn)
            {
                _signedIn = signedIn;
                Following = signedIn ? RefreshAsync() : ForgetAsync();
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task ForgetAsync()
    {
        Problem = null;
        await _data.ForgetAsync().ConfigureAwait(false);
    }

    private static RecipeListItem Item(RecipeDetail recipe, string? addedAt) =>
        new(recipe.Id, recipe.Title, recipe.SourceUrl, recipe.Verdict, recipe.HasUnfixableCore, [.. recipe.Flags.Select(f => f.DisplayName)],
            TotalTimeMinutes: recipe.TotalTimeMinutes, Tags: recipe.Tags, AddedAt: addedAt, Season: recipe.Season,
            Unchecked: recipe.Uncertain ? [.. (recipe.GapFlags ?? []).Select(f => f.DisplayName)] : null);
}
