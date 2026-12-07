namespace DAOlicious.Web.Accounts;

/// <summary>Rules for the name a person gives their account.</summary>
public static class AccountNames
{
    /// <summary>Longest accepted name.</summary>
    public const int MaxLength = 40;

    /// <summary>The trimmed name, or null when it is empty, too long or has control characters.</summary>
    public static string? Clean(string? name)
    {
        var trimmed = name?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength || trimmed.Any(char.IsControl)
            ? null
            : trimmed;
    }
}
