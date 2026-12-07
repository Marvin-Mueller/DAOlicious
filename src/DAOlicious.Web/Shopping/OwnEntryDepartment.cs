using System.Data.Common;
using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Department of an own shopping list entry: the one picked in the form, or, with "Guess",
/// a plain guess from the departments the ingest stored for ingredient names
/// (<see cref="ShoppingDepartments.Guess"/>). Only stored names are compared; an unreadable
/// recipe DB never blocks adding the entry, it then lands under "Other".
/// </summary>
public sealed partial class OwnEntryDepartment(IRecipeQuery recipes, ILogger<OwnEntryDepartment> logger)
{
    /// <summary>Form value of the "Guess" option.</summary>
    public const string GuessValue = "";

    private IReadOnlyDictionary<string, string>? _known;

    /// <summary>A known department picked in the form as it is; anything else is guessed from the name.</summary>
    public string For(string? chosen, string? name) =>
        chosen is not null && ShoppingDepartments.Order.Contains(chosen, StringComparer.Ordinal)
            ? chosen
            : ShoppingDepartments.Guess(name, Known());

    private IReadOnlyDictionary<string, string> Known()
    {
        if (_known is null)
        {
            try
            {
                _known = recipes.IngredientDepartments();
            }
            catch (Exception ex) when (ex is DbException or IOException or InvalidOperationException)
            {
                LogUnreadable(logger, ex);
                _known = new Dictionary<string, string>();
            }
        }

        return _known;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Recipe DB unreadable; own shopping entry goes under 'other'")]
    private static partial void LogUnreadable(ILogger logger, Exception exception);
}
