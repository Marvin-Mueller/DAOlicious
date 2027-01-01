using System.Data.Common;
using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Gives the lines of the shopping list their drawn icons (<see cref="ShoppingIcons"/>) from the
/// recipe DB. Icons are an ornament: with an unreadable DB the list comes without them.
/// </summary>
public sealed partial class ShoppingListIcons(IRecipeQuery recipes, ILogger<ShoppingListIcons> logger)
{
    /// <summary>The lines with the icon of each name.</summary>
    public IReadOnlyList<ShoppingLine> Mark(IReadOnlyList<ShoppingLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0)
        {
            return lines;
        }

        try
        {
            return ShoppingIcons.Mark(lines, recipes.IngredientIcons());
        }
        catch (Exception ex) when (ex is DbException or IOException or InvalidOperationException)
        {
            LogUnreadable(logger, ex);
            return lines;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Recipe DB unreadable; the shopping list comes without icons")]
    private static partial void LogUnreadable(ILogger logger, Exception exception);
}
