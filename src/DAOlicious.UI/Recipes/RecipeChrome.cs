using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;

namespace DAOlicious.Web.Recipes;

/// <summary>What the recipe page's bars depend on.</summary>
/// <param name="Id">The recipe.</param>
/// <param name="Title">Its title in the reader's language.</param>
public sealed record RecipeChromeState(string Id, string Title)
{
    /// <summary>The household marked it as a favourite.</summary>
    public bool Favorite { get; init; }

    /// <summary>One of the app's samples: it belongs to no household that could keep something with it.</summary>
    public bool Sample { get; init; }

    /// <summary>In the trash: no edit or delete, the page offers "Restore".</summary>
    public bool Deleted { get; init; }

    /// <summary>The household keeps its own version ("Unsere Fassung").</summary>
    public bool HasOwn { get; init; }

    /// <summary>The household already wrote a note: "change" instead of "add".</summary>
    public bool HasNote { get; init; }

    /// <summary>There is room for another own photo.</summary>
    public bool CanAddPhoto { get; init; }

    /// <summary>There is room for another recording of someone telling the recipe.</summary>
    public bool CanAddVoice { get; init; }

    /// <summary>There is room for another video link.</summary>
    public bool CanAddVideo { get; init; }

    /// <summary>Web page the recipe came from; null for own, book and generated recipes.</summary>
    public string? SourceUrl { get; init; }

    /// <summary>Link to "How was it?" on the page; null where the page does not have that section.</summary>
    public string? TriedPath { get; init; }

    /// <summary>Link into cooking mode; null without steps to cook along.</summary>
    public string? CookPath { get; init; }

    /// <summary>Planning is offered.</summary>
    public bool CanPlan { get; init; }

    /// <summary>Label of the plan button when a day was picked; null for the usual one.</summary>
    public string? PlanLabel { get; init; }

    /// <summary>Id of the form that puts the ingredients on the shopping list; null when not offered.</summary>
    public string? ShopForm { get; init; }

    /// <summary>The recipe is already on the shopping list: the button updates it.</summary>
    public bool OnList { get; init; }
}

/// <summary>
/// The recipe page's bars (ADR 0088, point 3): favourite on top, the rarer actions behind "⋯",
/// cooking, planning and shopping at the bottom.
/// </summary>
public static class RecipeChrome
{
    /// <summary>Ids of the page's sheets the bars open.</summary>
    public const string ShareSheet = "recipe-share", NoteSheet = "note-sheet", PortionsSheet = "portions-sheet",
        PhotoSheet = "photo-add", VoiceSheet = "voice-add", VideoSheet = "video-add", HomemadeSheet = "homemade-sheet", PlanSheet = "plan-sheet";

    /// <summary>Where the page's changes are posted.</summary>
    public const string FavoritePath = "/recipes/favorite", DeletePath = "/recipes/delete", DeleteOwnPath = "/recipes/our-version/delete";

    /// <summary>The bars for one recipe.</summary>
    /// <param name="t">Texts in the reader's language.</param>
    /// <param name="recipe">What they depend on.</param>
    public static PageChrome For(Texts t, RecipeChromeState recipe)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(recipe);
        return new(recipe.Title)
        {
            Actions = recipe.Sample ? [] :
            [
                new("favorite", "heart", t["Recipe.Favorite"], new ChromeChange(FavoritePath, recipe.Id) { OnDevice = true })
                {
                    Pressed = recipe.Favorite,
                    Spoken = recipe.Favorite ? t["Recipe.Favorite.Remove"] : null,
                },
            ],
            Menu = [.. Menu(t, recipe)],
            Dock = [.. Dock(t, recipe)],
        };
    }

    private static IEnumerable<ChromeItem> Menu(Texts t, RecipeChromeState recipe)
    {
        yield return new("share", "share", t["Recipe.Share"], new ChromeSheet(ShareSheet));
        if (!recipe.Sample)
        {
            yield return new("note", "notebook", recipe.HasNote ? t["Recipe.More.NoteEdit"] : t["Recipe.Note.Add"], new ChromeSheet(NoteSheet, AppRoutes.Note(recipe.Id)));
            yield return new("portions", "users", t["Portions.Fix"], new ChromeSheet(PortionsSheet, AppRoutes.Portions(recipe.Id)));
        }

        if (recipe.CanAddPhoto)
        {
            yield return new("photo", "camera", t["Recipe.Media.AddPhoto"], new ChromeSheet(PhotoSheet));
        }

        if (recipe.CanAddVoice)
        {
            yield return new("voice", "mic", t["Recipe.Voice.Add"], new ChromeSheet(VoiceSheet));
        }

        if (recipe.CanAddVideo)
        {
            yield return new("video", "play", t["Recipe.Media.AddVideo"], new ChromeSheet(VideoSheet));
        }

        if (recipe.TriedPath is { } tried)
        {
            yield return new("tried", "star", t["Recipe.Tried"], new ChromeOpen(tried));
        }

        yield return new("print", "printer", t["Recipe.Print"], new ChromePrint());
        if (recipe.SourceUrl is { } source)
        {
            yield return new("source", "external", t["Recipe.More.Original"], new ChromeSource(source));
        }

        if (recipe.Deleted)
        {
            yield break;
        }

        yield return new("homemade", "bowl", t["Homemade.Title"], new ChromeSheet(HomemadeSheet));
        yield return new("edit", "pencil", t["Recipe.Edit"], new ChromeOpen($"/recipe/{Uri.EscapeDataString(recipe.Id)}/edit"));
        if (recipe.HasOwn)
        {
            // The original shows again and our version is gone for good, so this one asks first.
            var confirm = new ChromeConfirm(t["Recipe.DeleteOurs.Text"], t["Recipe.DeleteOurs.Confirm"]);
            yield return new("delete-own", "trash", t["Recipe.DeleteOurs"], new ChromeChange(DeleteOwnPath, recipe.Id, confirm)) { Destructive = true };
        }

        // No question before: the recipe list offers "Undo" right after.
        yield return new("delete", "trash", t["Recipe.Delete"], new ChromeChange(DeletePath, recipe.Id)) { Destructive = true };
    }

    private static IEnumerable<ChromeItem> Dock(Texts t, RecipeChromeState recipe)
    {
        if (recipe.CookPath is { } cook)
        {
            yield return new("cook", "play", t["Recipe.Dock.Cook"], new ChromeOpen(cook));
        }

        if (recipe.CanPlan)
        {
            yield return new("plan", "calendar", recipe.PlanLabel ?? t["Plan.Cta"], new ChromeSheet(PlanSheet, AppRoutes.Plan(recipe.Id)));
        }

        if (recipe.ShopForm is { } form)
        {
            yield return recipe.OnList
                ? new("list", "check-strong", t["Recipe.ShoppingUpdate"], new ChromeSubmit(form)) { Done = true }
                : new("list", "bag", t["Recipe.Dock.List"], new ChromeSubmit(form)) { Spoken = t["Recipe.ShoppingAdd"] };
        }
    }
}
