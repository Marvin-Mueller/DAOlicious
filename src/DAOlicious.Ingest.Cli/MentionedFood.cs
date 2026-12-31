using DAOlicious.Domain;

namespace DAOlicious.Ingest.Cli;

/// <summary>One food only the steps or the title name.</summary>
/// <param name="Line">The mention as the line it stands for.</param>
/// <param name="NamedIn">"step" or "title".</param>
/// <param name="Food">The key all its wordings share.</param>
/// <param name="Flag">What it brings.</param>
/// <param name="Names">Every word for it, as a list writes it.</param>
internal sealed record MentionedFood(
    IngredientInputDto Line, string NamedIn, string? Food, FlaggedIngredient Flag, IReadOnlyList<string> Names)
{
    /// <summary>The words the flag's own names do not say; null = none.</summary>
    public IReadOnlyList<string>? OtherNames =>
        Names.Where(n => !Same(n, Line.CanonicalName) && !Same(n, Flag.DisplayName)).ToList() is { Count: > 0 } others ? others : null;

    public MentionedFood Also(string? name) =>
        name is null || Names.Any(n => Same(n, name)) ? this : this with { Names = [.. Names, name] };

    private static bool Same(string name, string? other) => string.Equals(name, other, StringComparison.OrdinalIgnoreCase);
}
