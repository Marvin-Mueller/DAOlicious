using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>Setting and removing homemade links (ADR 0073).</summary>
public sealed partial class PythonRecipeImporter
{
    /// <summary>Longest ingredient name a link takes; longer input is not an ingredient.</summary>
    internal const int MaxIngredientLength = 60;

    /// <inheritdoc />
    public async Task<ImportOutcome> HomemadeAsync(string? householdId, string? ingredient, string? recipeId, CancellationToken ct)
    {
        var (pythonPath, workingDir, dbPath) = ResolvePaths(_options);
        if ((ingredient is null ? RefreshArguments(dbPath, householdId) : HomemadeArguments(dbPath, householdId, ingredient, recipeId)) is not { } args)
        {
            return ImportOutcome.Failed(new TextRef("Homemade.Failed"));
        }

        var outcome = await RunPipelineAsync(
            pythonPath,
            workingDir,
            args,
            timeoutSeconds: _options.RefreshTimeoutSeconds,
            successFallback: new TextRef("Homemade.Done"),
            progress: null,
            ct,
            background: true).ConfigureAwait(false);
        return outcome.IsSuccess
            ? ImportOutcome.Success(new TextRef("Homemade.Done"), recipeId)
            : ImportOutcome.Failed(outcome.StoppedForMemory ? outcome.Message : new TextRef("Homemade.Failed"));
    }

    /// <summary>
    /// <c>-m daolicious_ingest.homemade --db … [--household …] link|unlink …</c>, or null when the
    /// ingredient or recipe id is not safe to pass (defense in depth: each value is its own
    /// argument, never through a shell, and none may read as an option).
    /// </summary>
    internal static IReadOnlyList<string>? HomemadeArguments(string dbPath, string? householdId, string? ingredient, string? recipeId)
    {
        var name = string.Join(' ', (ingredient ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (name.Length is 0 or > MaxIngredientLength || name[0] == '-' || name.Any(char.IsControl)
            || (recipeId is not null && (string.IsNullOrWhiteSpace(recipeId) || recipeId[0] == '-')))
        {
            return null;
        }

        List<string> args = ["-m", "daolicious_ingest.homemade", "--db", dbPath, .. HouseholdArgs(householdId)];
        args.AddRange(recipeId is null ? ["unlink", name] : ["link", name, recipeId]);
        return args;
    }

    /// <summary><c>-m daolicious_ingest.homemade --db … [--household …] refresh</c>.</summary>
    internal static IReadOnlyList<string> RefreshArguments(string dbPath, string? householdId) =>
        ["-m", "daolicious_ingest.homemade", "--db", dbPath, .. HouseholdArgs(householdId), "refresh"];
}
