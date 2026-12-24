using DAOlicious.Domain;

namespace DAOlicious.Ingest.Cli;

/// <summary>Reads an ingredient line of the JSON contract into the domain; unknown values fail fast.</summary>
internal static class IngredientMapping
{
    public static RecipeIngredient Map(IngredientInputDto dto)
    {
        var role = MapRole(dto.Role);
        var amount = dto.Amount.HasValue
            ? new Quantity((decimal)dto.Amount.Value, dto.Unit ?? string.Empty)
            : null;

        return new RecipeIngredient(
            RawText: dto.Raw,
            CanonicalName: dto.CanonicalName,
            Amount: amount,
            Role: role,
            Context: MapContext(dto.Context),
            Heat: MapHeat(dto.Heat))
        {
            RatedAs = dto.RatedAs,
        };
    }

    /// <summary>
    /// Maps the optional heat state from the JSON contract (ADR 0071). Missing = unknown; an
    /// unknown value fails fast like the context, so a typo never reads as "heated".
    /// </summary>
    private static HeatState MapHeat(string? heat)
    {
        if (string.IsNullOrWhiteSpace(heat))
        {
            return HeatState.Unknown;
        }

        foreach (var value in Enum.GetValues<HeatState>())
        {
            if (string.Equals(value.ToString(), heat.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(heat), $"Unknown heat state: '{heat}'. Expected: heated | raw | unknown");
    }

    /// <summary>
    /// Maps the optional context string from the JSON contract to the CookingContext enum.
    /// Missing/empty = Any (backwards compatible). Fail-fast on unknown values.
    /// </summary>
    private static CookingContext MapContext(string? context)
    {
        if (string.IsNullOrWhiteSpace(context))
        {
            return CookingContext.Any;
        }

        // Exact name match only: Enum.TryParse would also accept numbers and
        // comma lists ("searing,baking"), which must fail fast instead.
        var normalized = context.Replace("_", string.Empty, StringComparison.Ordinal).Trim();
        foreach (var value in Enum.GetValues<CookingContext>())
        {
            if (string.Equals(value.ToString(), normalized, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(context),
                $"Unknown cooking context: '{context}'. Expected: any | searing | baking | raw_topping | sauce");
    }

    /// <summary>
    /// Maps the Role string from the JSON contract to the StructuralRole enum.
    /// Fail-fast on unknown values.
    /// </summary>
#pragma warning disable CA1308 // Normalisation to lowercase is intentional; not a globalisation concern
    private static StructuralRole MapRole(string role) => role.ToLowerInvariant() switch
#pragma warning restore CA1308
    {
        "defining" => StructuralRole.Defining,
        "supporting" => StructuralRole.Supporting,
        "garnish" => StructuralRole.Garnish,
        _ => throw new ArgumentOutOfRangeException(nameof(role),
                $"Unknown structural role: '{role}'. Expected: defining | supporting | garnish"),
    };
}
