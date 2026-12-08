using System.Data.Common;
using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Department of an own shopping list entry: the one picked in the form, or, with "Guess",
/// the department the household chose for the same item before (<see cref="ShoppingAisleMemory"/>),
/// else a plain guess from the departments the ingest stored for ingredient names
/// (<see cref="ShoppingDepartments.Guess"/>). Only stored names are compared; an unreadable
/// recipe DB never blocks adding the entry, it then lands under "Other".
/// </summary>
public sealed partial class OwnEntryDepartment(
    IRecipeQuery recipes, ShoppingAisleMemory memory, ILogger<OwnEntryDepartment> logger)
{
    /// <summary>Form value of the "Guess" option.</summary>
    public const string GuessValue = "";

    private IReadOnlyDictionary<string, string>? _known;

    /// <summary>
    /// A known department picked in the form as it is; anything else is the remembered
    /// department of the item or a guess from the name.
    /// </summary>
    public string For(string? chosen, string? name) =>
        IsKnown(chosen) ? chosen! : memory.For(name) ?? ShoppingDepartments.Guess(name, Known());

    /// <summary>True when <paramref name="chosen"/> is a department picked by hand (not "Guess").</summary>
    public static bool IsKnown(string? chosen) =>
        chosen is not null && ShoppingDepartments.Order.Contains(chosen, StringComparer.Ordinal);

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
