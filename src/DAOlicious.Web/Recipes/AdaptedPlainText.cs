using DAOlicious.Data;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The adapted view (ADR 0034) as plain text for the share text, with the same words as the
/// page (<c>AdaptedText</c>): in a line the substitute takes the original's place and the
/// original follows in brackets; in a step the original stays and the substitute follows it.
/// </summary>
public static class AdaptedPlainText
{
    /// <summary>"200 ml Laktosefreie Sahne (statt Sahne)".</summary>
    public static string AdaptedLine(this Texts t, AdaptedLine line)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(line);
        return string.Concat(line.Segments.Select(s => s.Substitute ?? s.Text))
            + $" ({t["Recipe.Adapt.Instead", line.Original]})";
    }

    /// <summary>"Sahne → Laktosefreie Sahne (Menge × 0,5) unterrühren."</summary>
    public static string AdaptedStep(this Texts t, IReadOnlyList<AdaptedSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(segments);
        return string.Concat(segments.Select(s => s switch
        {
            { Substitute: { } sub } => $"{s.Text} → {sub}" + (t.StepNote(s) is { } note ? " " + note : ""),
            { LeftOut: true } => $"{s.Text} ({t["Recipe.Adapt.LeaveOutStep"]})",
            _ => s.Text,
        }));
    }
}
