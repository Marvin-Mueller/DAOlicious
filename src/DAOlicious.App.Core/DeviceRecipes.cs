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
/// <param name="Homemade">The household's own recipes that stand for lines of this one (ADR 0073).</param>
public sealed record ShownRecipe(
    RecipeDetail Recipe,
    PartySelection Party,
    double Factor,
    IReadOnlyList<(PersonProfile Person, RecipeDetail Recipe)> Each,
    OwnVersionNote? Own,
    AppRecipeExtras? Extras,
    IReadOnlyList<StoredHomemadeLink> Homemade);

/// <summary>Whether there are recipes to show.</summary>
public enum DeviceRecipesState
{
    /// <summary>On their way, or the kept sign-in has not been read yet.</summary>
    Loading = 0,

    /// <summary>They never arrived, for <see cref="DeviceRecipes.Problem"/>.</summary>
    Failed = 1,

    /// <summary>The household has none.</summary>
    Empty = 2,

    /// <summary>There are some, though maybe none that fits.</summary>
    Ready = 3,
}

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
    private bool _restored;
    private string? _account;

    /// <summary>Follows <paramref name="session"/> from now on.</summary>
    public DeviceRecipes(AppSession session, DeviceData data, SampleRecipes samples)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(samples);
        (_session, _data, _samples) = (session, data, samples);
        _sampleParty = PartySelection.Resolve(null, samples.Person.Id, [samples.Person], []);
        _restored = session.State != AppSessionState.Starting;
        _account = session.Account?.Id;
        session.Changed += Follow;
    }

    /// <summary>Raised when the screens should read again, on any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>Why the last <see cref="RefreshAsync"/> did not get everything; null when it did.</summary>
    public AppApiFailure? Problem { get; private set; }

    /// <summary>What <see cref="Changed"/> last set off, for tests.</summary>
    internal Task Following { get; private set; } = Task.CompletedTask;

    /// <summary>Whether there is something to show, and if not, why.</summary>
    public DeviceRecipesState State => _session.State switch
    {
        AppSessionState.SignedOut => DeviceRecipesState.Ready,
        AppSessionState.SignedIn when Arrived => _data.Recipes().Count > 0 ? DeviceRecipesState.Ready : DeviceRecipesState.Empty,
        AppSessionState.SignedIn when Problem is not null => DeviceRecipesState.Failed,
        AppSessionState.SignedIn or AppSessionState.Starting or _ => DeviceRecipesState.Loading,
    };

    /// <summary>
    /// What the device holds is this account's, complete and readable by this build: the household
    /// comes first, its recipes last, and what an earlier account left behind is nobody's to see.
    /// </summary>
    private bool Arrived => _session.Account?.Id is { } id && id == _data.AccountId && _data.HasRecipes && _data.Household is not null;

    /// <summary>The recipe list for the party without red ones and in the web's order; null until the recipes have arrived.</summary>
    public IReadOnlyList<RecipeListItem>? List()
    {
        if (Party() is not { } party)
        {
            return null;
        }

        if (_session.State != AppSessionState.SignedIn)
        {
            // The samples keep their own order and their red one: it shows what the light means.
            return [.. _samples.Recipes.Select(r => Item(DeviceHousehold.Rate(r.Recipe, party), r.AddedAt))];
        }

        return
        [
            .. _data.Recipes()
                .Select(r => Item(DeviceHousehold.Rate(r.Recipe, party), r.AddedAt))
                .Where(r => r.Verdict != Verdict.Red)
                .OrderBy(r => r.Verdict)
                .ThenBy(r => r.Title, StringComparer.CurrentCulture),
        ];
    }

    /// <summary>One recipe; null when the device does not have it.</summary>
    /// <param name="id">The recipe.</param>
    /// <param name="original">The original instead of the household's own version.</param>
    public ShownRecipe? Find(string id, bool original = false)
    {
        if (Party() is not { } party
            || (_session.State == AppSessionState.SignedIn ? _data.StoredRecipe(id) : _samples.Recipes.FirstOrDefault(r => r.Recipe.Id == id)) is not { } stored)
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
            stored.Extras,
            stored.Homemade ?? []);
    }

    /// <summary>Sends what waits and loads what changed; nothing to do while nobody is signed in.</summary>
    public async Task RefreshAsync(CancellationToken cancel = default)
    {
        if (_session.State != AppSessionState.SignedIn)
        {
            return;
        }

        if (Problem is not null)
        {
            Problem = null;
            Changed?.Invoke(this, EventArgs.Empty);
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

    private PartySelection? Party() => _session.State switch
    {
        AppSessionState.SignedOut => _sampleParty,
        AppSessionState.SignedIn when Arrived => _data.Household?.Party(null),
        AppSessionState.SignedIn or AppSessionState.Starting or _ => null,
    };

    private void Follow(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            // The first answer counts too: a start without a kept sign-in deletes what an earlier
            // one may have left, because the app was closed before it was done.
            var account = _session.Account?.Id;
            if (!_restored || account != _account)
            {
                (_restored, _account) = (true, account);
                Following = account is not null ? RefreshAsync() : ForgetAsync();
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task ForgetAsync()
    {
        Problem = null;
        if (_session.KeptUnread)
        {
            // The sign-in may still be there: its data stays, unseen, for the next start.
            return;
        }

        await _data.ForgetAsync().ConfigureAwait(false);
    }

    private static RecipeListItem Item(RecipeDetail recipe, string? addedAt) =>
        new(recipe.Id, recipe.Title, recipe.SourceUrl, recipe.Verdict, recipe.HasUnfixableCore, [.. recipe.Flags.Select(f => f.DisplayName)],
            TotalTimeMinutes: recipe.TotalTimeMinutes, Tags: recipe.Tags, AddedAt: addedAt, Season: recipe.Season,
            Unchecked: recipe.Uncertain ? [.. (recipe.GapFlags ?? []).Select(f => f.DisplayName)] : null);
}
