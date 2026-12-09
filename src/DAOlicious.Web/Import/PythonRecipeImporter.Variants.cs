using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>Writing an adapted version of a recipe on request (ADR 0034, wish 15c stage 2).</summary>
public sealed partial class PythonRecipeImporter
{
    /// <inheritdoc />
    public async Task<ImportOutcome> WriteVariantAsync(string recipeId, string swaps, CancellationToken ct)
    {
        if (VariantArguments(recipeId, swaps) is not { } swapArgs)
        {
            return ImportOutcome.Failed(new TextRef("Recipe.Variant.Failed"));
        }

        var (pythonPath, workingDir, dbPath) = ResolvePaths(_options);
        var outcome = await RunPipelineAsync(
            pythonPath,
            workingDir,
            ["-m", "daolicious_ingest.write_variant", "--db", dbPath, "--recipe", recipeId, .. swapArgs],
            timeoutSeconds: _options.TimeoutSeconds,
            successFallback: new TextRef("Recipe.Variant.Written"),
            progress: null,
            ct,
            background: true).ConfigureAwait(false);
        return VariantOutcome(outcome, recipeId);
    }

    /// <summary>
    /// The <c>--swap LINE=SUBSTITUTE</c> arguments of a swap key, or null when the key is
    /// malformed or the recipe id is unsafe (defense in depth: only values the page derived reach
    /// the argument list, each as its own argument, never through a shell).
    /// </summary>
    internal static IReadOnlyList<string>? VariantArguments(string? recipeId, string? swaps)
    {
        if (string.IsNullOrWhiteSpace(recipeId) || recipeId[0] == '-' || string.IsNullOrWhiteSpace(swaps))
        {
            return null;
        }

        var args = new List<string>();
        foreach (var swap in swaps.Split('|'))
        {
            var parts = swap.Split('=', 2);
            var line = parts[0];
            var substitute = parts.Length == 2 ? parts[1] : "";
            if (!int.TryParse(line, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out _)
                || string.IsNullOrWhiteSpace(substitute))
            {
                return null;
            }

            args.Add("--swap");
            args.Add($"{line}={substitute.Trim()}");
        }

        return args;
    }

    /// <summary>The script prints <c>written</c>, <c>off</c>, <c>failed</c> or <c>missing</c>; only <c>written</c> is a success.</summary>
    internal static ImportOutcome VariantOutcome(ImportOutcome outcome, string recipeId)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        var last = outcome.Message.Key == TextRef.RawKey ? ((outcome.Message.Args.Count > 0 ? outcome.Message.Args[0] : null) as string ?? "").Trim() : "";
        return outcome.IsSuccess && last.EndsWith("written", StringComparison.Ordinal)
            ? ImportOutcome.Success(new TextRef("Recipe.Variant.Written"), recipeId)
            : ImportOutcome.Failed(new TextRef("Recipe.Variant.Failed"));
    }
}
