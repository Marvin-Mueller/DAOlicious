using DAOlicious.Data;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>Wording of a substitute inside a cooking step (docs/features/substitutes.md).</summary>
public static class StepNoteText
{
    /// <summary>
    /// What a step adds after a substitute, because an amount written in the step stays the
    /// original's: "(¾ TL statt 6 Blatt)" for its own unit, "(Menge × 0,5)" for a ratio, else null.
    /// </summary>
    public static string? StepNote(this Texts t, AdaptedSegment segment)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(segment);
        return segment switch
        {
            { Substitute: null } => null,
            { InUnit: { } unit } => $"({t.InUnit(unit)})",
            { HasRatio: true } => t["Adapted.StepRatio", segment.Ratio.ToString("0.##", t.Language.Culture)],
            _ => null,
        };
    }
}
