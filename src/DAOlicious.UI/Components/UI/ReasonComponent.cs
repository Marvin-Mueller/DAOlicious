using DAOlicious.Data;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.Web.Components.UI;

/// <summary>A component that names ingredients whose tap opens their reason.</summary>
public abstract class ReasonComponent : ComponentBase
{
    /// <summary>All reasons, blocking first; a sheet goes by its position.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<FlaggedIngredientDto> Reasons { get; set; } = [];

    /// <summary>Address of a reason's sheet route by its position; null = the sheets are on this page.</summary>
    [Parameter] public Func<int, string>? SheetHref { get; set; }

    /// <summary>
    /// Position of the reason for <paramref name="flag"/>, or -1. A written version brings flags of its
    /// own, whose reason is the one for the same food.
    /// </summary>
    /// <param name="flag">The flag to find.</param>
    protected int PositionOf(FlaggedIngredientDto flag)
    {
        var own = Position(r => r == flag);
        return own >= 0 ? own : Position(r => IngredientMarks.SameFood(r, flag));
    }

    private int Position(Func<FlaggedIngredientDto, bool> found) =>
        Reasons.Index().Where(r => found(r.Item)).Select(r => r.Index).FirstOrDefault(-1);
}
