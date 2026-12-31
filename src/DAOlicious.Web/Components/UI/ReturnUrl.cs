namespace DAOlicious.Web.Components.UI;

/// <summary>
/// Where a one-tap link (choice, "Got it") sends the reader back to: the current path and
/// query, minus keys that only describe the last action (a notice or toast would come back).
/// </summary>
public static class ReturnUrl
{
    /// <summary>Current path and query without <paramref name="drop"/> (case-insensitive); "/" without a request.</summary>
    public static string Without(HttpContext? ctx, IEnumerable<string> drop)
    {
        if (ctx is null)
        {
            return "/";
        }

        // Never the undo of a just added recipe: coming back later, one tap there would delete it.
        var dropped = drop.Append(Import.ImportJob.AddedParam).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var query = ctx.Request.Query
            .Where(q => !dropped.Contains(q.Key))
            .SelectMany(q => q.Value.Select(v => new KeyValuePair<string, string?>(q.Key, v)));
        return $"{ctx.Request.Path}{QueryString.Create(query)}";
    }
}
