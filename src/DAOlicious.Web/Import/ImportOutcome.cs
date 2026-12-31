using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>
/// Discriminated result of a recipe import attempt.
/// No exceptions are thrown for expected failure cases (invalid URL, process failure,
/// timeout) — callers pattern-match on <see cref="Kind"/> instead.
/// </summary>
public sealed class ImportOutcome
{
    /// <summary>Discriminant for the import result.</summary>
    public enum ResultKind
    {
        /// <summary>The Python pipeline ran successfully and the recipe is in the DB.</summary>
        Success = 0,

        /// <summary>The URL failed server-side validation before the process was started.</summary>
        Invalid = 1,

        /// <summary>The Python process exited with a non-zero exit code or timed out.</summary>
        Failed = 2,
    }

    /// <summary>Gets the result kind.</summary>
    public ResultKind Kind { get; }

    /// <summary>
    /// Message for the user, rendered in their language. On <see cref="ResultKind.Success"/>
    /// it summarizes the pipeline output; on failure it carries the error detail.
    /// </summary>
    public TextRef Message { get; }

    private ImportOutcome(ResultKind kind, TextRef message)
    {
        Kind = kind;
        Message = message;
    }

    /// <summary>Creates a successful outcome with the given pipeline output.</summary>
    public static ImportOutcome Success(TextRef message) =>
        new(ResultKind.Success, message);

    /// <summary>Creates a success outcome that names the recipe that was written.</summary>
    public static ImportOutcome Success(TextRef message, string? recipeId, bool untranslated = false) =>
        new(ResultKind.Success, message) { RecipeId = recipeId, Untranslated = untranslated };

    /// <summary>Same with a text shown as-is (e.g. output of the Python pipeline).</summary>
    public static ImportOutcome Success(string message) =>
        new(ResultKind.Success, TextRef.Raw(message));

    /// <summary>Creates an invalid-URL outcome.</summary>
    public static ImportOutcome Invalid(TextRef message) =>
        new(ResultKind.Invalid, message);

    /// <summary>Same with a text shown as-is (e.g. output of the Python pipeline).</summary>
    public static ImportOutcome Invalid(string message) =>
        new(ResultKind.Invalid, TextRef.Raw(message));

    /// <summary>Creates a failed-process outcome.</summary>
    public static ImportOutcome Failed(TextRef message) =>
        new(ResultKind.Failed, message);

    /// <summary>Same with a text shown as-is (e.g. output of the Python pipeline).</summary>
    public static ImportOutcome Failed(string message) =>
        new(ResultKind.Failed, TextRef.Raw(message));

    /// <summary>Creates the outcome of a run that <see cref="MemoryGuard"/> stopped.</summary>
    public static ImportOutcome OutOfMemory() =>
        new(ResultKind.Failed, new TextRef("Import.Error.Memory")) { StoppedForMemory = true };

    /// <summary>
    /// The same failure in the words of the feature that started the run. Whether memory was the
    /// cause stays known, so the log can name it even where the person reads something else.
    /// </summary>
    public ImportOutcome FailedAs(TextRef message) =>
        new(ResultKind.Failed, message) { StoppedForMemory = StoppedForMemory };

    /// <summary>Returns true when the import succeeded.</summary>
    public bool IsSuccess => Kind == ResultKind.Success;

    /// <summary>True when <see cref="MemoryGuard"/> stopped the process.</summary>
    public bool StoppedForMemory { get; private init; }

    /// <summary>The recipe is stored, its translations are still to be made (<see cref="ImportJobKind.Translate"/>).</summary>
    public bool Untranslated { get; private init; }

    /// <summary>ID of the imported recipe as reported by the pipeline, if known.</summary>
    public string? RecipeId { get; private init; }
}
