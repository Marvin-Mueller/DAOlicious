using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.History;

/// <summary>How an undo went, for <c>js/pages/added-note.js</c>.</summary>
/// <param name="Undone">Whether the entry is undone now, by whatever way.</param>
/// <param name="Stays">What stayed and why, in the reader's language; null when all of it is gone.</param>
public sealed record UndoAnswer(bool Undone, string? Stays);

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
        _ = app.MapPost(UndoPath, (IFormCollection form, HttpRequest request, HistoryUndo history, Texts t) => Undo(form, request, history, t));
        _ = app.MapPost(RedoPath, (IFormCollection form, HistoryUndo history) => Move(form, history, undo: false));
        return app;
    }

    /// <summary>The message about what was just added stays on its page and has to know how the undo went.</summary>
    private static IResult Undo(IFormCollection form, HttpRequest request, HistoryUndo history, Texts t)
    {
        if (!request.Headers.Accept.ToString().StartsWith("application/json", StringComparison.Ordinal))
        {
            return Move(form, history, undo: true);
        }

        var id = form[IdField].ToString();
        var moved = history.Move(id, undo: true);
        var item = history.Items().FirstOrDefault(i => i.Entry.Id == id);
        return Results.Json((moved || item is { Undone: true }) switch
        {
            false => new UndoAnswer(false, t["History.Changed"]),
            true when item is { Kept: { Count: > 0 } kept } => new UndoAnswer(true, t["History.Kept", string.Join(", ", kept)]),
            true => new UndoAnswer(true, null),
        });
    }

    private static IResult Move(IFormCollection form, HistoryUndo history, bool undo)
    {
        _ = history.Move(form[IdField].ToString(), undo);
        var back = form[BackField].ToString();
        return Results.LocalRedirect(back.Length == 0 ? PagePath : ProfileEndpoints.SafeReturnUrl(back));
    }
}
