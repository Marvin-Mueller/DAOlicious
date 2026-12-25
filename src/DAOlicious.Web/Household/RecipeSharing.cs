using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Household;

/// <summary>A household a recipe can be sent to.</summary>
/// <param name="Id">Its id (<see cref="HouseholdRegistry.HomeId"/> for household one).</param>
/// <param name="Name">The name it was created with; empty for household one, which has none.</param>
public sealed record ShareTarget(string Id, string Name);

/// <summary>
/// Sends a vetted recipe to another household (ADR 0036 consequences): the receiver
/// gets a membership of the same recipe row (no copy, no public link) plus a copy of the
/// sender's note, categories and own photos and how many of the sender's people tolerated it.
/// Only between households that know each other: household one and the households it started
/// (17c). Runtime path: file and membership writes, no scoring.
/// </summary>
/// <param name="registry">All households.</param>
/// <param name="shared">The shared recipe DB (memberships, photos).</param>
/// <param name="clock">Clock for the membership and the "sent on" day.</param>
public sealed class RecipeSharing(HouseholdRegistry registry, SharedRecipes shared, TimeProvider clock)
{
    /// <summary>Form target of "Send to another household".</summary>
    public const string Path = "/recipes/share/household";

    /// <summary>Query key on the recipe page after sending: the receiving household's id.</summary>
    public const string SentParam = "sent";

    /// <summary>
    /// The households <paramref name="from"/> may send to: household one sends to every
    /// household it started, a started household to household one. None for a household with
    /// its own recipe DB (the agent's demo household) or an unknown one.
    /// </summary>
    public IReadOnlyList<ShareTarget> Targets(HouseholdStores from)
    {
        ArgumentNullException.ThrowIfNull(from);
        var index = from.Recipes is null ? registry.Index : null;
        return (index, from.Id) switch
        {
            (null, _) => [],
            (_, HouseholdRegistry.HomeId) => [.. index.All().Select(e => new ShareTarget(e.Id, e.Name))],
            _ when index.Find(from.Id) is not null => [new ShareTarget(HouseholdRegistry.HomeId, "")],
            _ => [],
        };
    }

    /// <summary>The target with this id that <paramref name="from"/> may send to, or null.</summary>
    public ShareTarget? Target(HouseholdStores from, string? id) =>
        Targets(from).FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal));

    /// <summary>
    /// A recipe written down from a cookbook stays in its household (docs/features/cookbook-pages.md point 4): the
    /// book's text is not this household's to pass on.
    /// </summary>
    public static bool IsFromBook(HouseholdStores from, string recipeId)
    {
        ArgumentNullException.ThrowIfNull(from);
        return from.Extras.Get(recipeId).Book is not null;
    }

    /// <summary>
    /// Sends the recipe: membership first (only a recipe <paramref name="from"/> has), then the
    /// extras. True when the receiver has it afterwards.
    /// </summary>
    public bool Send(HouseholdStores from, string recipeId, string toId)
    {
        ArgumentNullException.ThrowIfNull(from);
        if (IsFromBook(from, recipeId) || Target(from, toId) is null || registry.Find(toId) is not { } to
            || !shared.For(from.Id).Commands.Share(recipeId, toId, clock.GetUtcNow()))
        {
            return false;
        }

        var sent = from.Extras.Get(recipeId);
        var room = RecipePhotoStore.MaxPerRecipe - to.Extras.Get(recipeId).PhotoCount;
        var photos = CopyPhotos(sent.Photos ?? [], Math.Max(room, 0));
        var tried = (sent.Tried ?? []).Where(t => !t.Early).ToList();
        var day = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        to.Extras.Receive(recipeId, sent, photos, new RecipeSharedFrom(from.Id, day, tried.Count(t => t.Tolerated), tried.Count));
        return true;
    }

    /// <summary>
    /// Copies the sender's photo files under new names, so deleting a photo on one side never
    /// takes it from the other.
    /// </summary>
    private List<string> CopyPhotos(IReadOnlyList<string> names, int room)
    {
        var store = shared.Value.Photos;
        var copies = new List<string>();
        foreach (var name in names.Take(room))
        {
            if (store.Find(name) is not { } file)
            {
                continue;
            }

            using var content = File.OpenRead(file.Path);
            if (store.Save(content, content.Length) is (RecipePhotoStore.SaveResult.Saved, { } copy))
            {
                copies.Add(copy);
            }
        }

        return copies;
    }
}

/// <summary>The route of <see cref="RecipeSharing"/>.</summary>
public static class RecipeSharingEndpoints
{
    /// <summary>Maps <see cref="RecipeSharing.Path"/>; called from <see cref="RecipeEndpoints.MapRecipeEndpoints"/>.</summary>
    internal static IEndpointRouteBuilder MapRecipeSharing(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(RecipeSharing.Path, (IFormCollection form, HttpContext ctx, HouseholdRegistry households, RecipeSharing sharing) =>
        {
            var id = form["recipeId"].ToString();
            var to = form["haushalt"].ToString();
            var sent = sharing.Send(households.For(ctx), id, to);
            return Results.LocalRedirect(sent
                ? $"{RecipeEndpoints.RecipePath(id)}?{RecipeSharing.SentParam}={Uri.EscapeDataString(to)}"
                : RecipeEndpoints.RecipePath(id));
        });

        return app;
    }
}
