namespace DAOlicious.Web.Recipes;

/// <summary>One screen of the cooking mode: a step, or a part of a long one (docs/features/cooking-mode.md).</summary>
/// <param name="Number">Position of the screen, from 1; 0 is the preparation screen.</param>
/// <param name="Step">The step as the recipe page numbers it, from 1.</param>
/// <param name="Part">Which part of the step, from 1.</param>
/// <param name="PartCount">How many parts the step has.</param>
/// <param name="Text">What to do.</param>
/// <param name="Note">The step's remark, on its last part.</param>
/// <param name="Parts">The texts of all parts of the step.</param>
public sealed record CookScreen(int Number, int Step, int Part, int PartCount, string Text, string? Note, IReadOnlyList<string> Parts)
{
    /// <summary>The step ends here: its picture and remark belong on this screen.</summary>
    public bool IsLastPart => Part == PartCount;

    /// <summary>The screens of a recipe's steps in order.</summary>
    /// <param name="instructions">The steps as written.</param>
    /// <param name="mayJoin">Whether a sentence may share the screen with the ones before it; null = by length alone.</param>
    public static IReadOnlyList<CookScreen> Of(IReadOnlyList<string> instructions, Func<string, string, bool>? mayJoin = null) =>
    [
        .. instructions.Index()
            .SelectMany(step => Of(step.Index + 1, StepSplitter.Split(step.Item, mayJoin)))
            .Select((screen, i) => screen with { Number = i + 1 }),
    ];

    private static IEnumerable<CookScreen> Of(int step, SplitStep split) =>
        split.Parts.Select((text, i) => new CookScreen(0, step, i + 1, split.Parts.Count, text,
            i == split.Parts.Count - 1 ? split.Note : null, split.Parts));
}
