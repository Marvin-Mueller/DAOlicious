using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.History;

/// <summary>Undo and "put back" of a history entry. The message after cooking has an address of its own, <see cref="Recipes.CookFinish.UndoPath"/>.</summary>
public static class HistoryEndpoints
{
    /// <summary>The page.</summary>
    public const string PagePath = "/history";

    /// <summary>Query parameter naming the page the history was opened from.</summary>
    public const string FromParam = "from";

    /// <summary><see cref="FromParam"/> for the camera page.</summary>
    public const string FromScan = "scan";

    /// <summary>The page, opened from the camera.</summary>
    public const string FromScanPath = $"{PagePath}?{FromParam}={FromScan}";

    /// <summary><see cref="FromParam"/> for "At home".</summary>
    public const string FromPantry = "pantry";

    /// <summary>The page, opened from "At home".</summary>
    public const string FromPantryPath = $"{PagePath}?{FromParam}={FromPantry}";

    /// <summary>Form target of "undo"; fields <see cref="IdField"/> and, to return elsewhere, <see cref="BackField"/>.</summary>
    public const string UndoPath = "/history/undo";

    /// <summary>Form target of "put back"; same fields.</summary>
    public const string RedoPath = "/history/redo";

    /// <summary>The entry's id.</summary>
    public const string IdField = "id";

    /// <summary>The page to return to; the history when empty.</summary>
    public const string BackField = "back";

    /// <summary>Maps both routes.</summary>
    public static IEndpointRouteBuilder MapHistoryEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(UndoPath, (IFormCollection form, HistoryUndo history) => Move(form, history, undo: true));
        _ = app.MapPost(RedoPath, (IFormCollection form, HistoryUndo history) => Move(form, history, undo: false));
        return app;
    }

    private static IResult Move(IFormCollection form, HistoryUndo history, bool undo)
    {
        _ = history.Move(form[IdField].ToString(), undo);
        var back = form[BackField].ToString();
        return Results.LocalRedirect(back.Length == 0 ? PagePath : ProfileEndpoints.SafeReturnUrl(back));
    }
}
