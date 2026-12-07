namespace DAOlicious.Web.Accounts;

/// <summary>
/// Machine command for the first account and for when nobody can sign in any more (all
/// devices lost): <c>dotnet DAOlicious.Web.dll invite [name]</c> prints a one-time link for a
/// new account. Run on the Fly machine
/// via <c>fly ssh console</c> (docs/automation/operations.md).
/// </summary>
public static class AccountCommands
{
    /// <summary>Runs a command from <paramref name="args"/>; false when there is none (start the web app).</summary>
    public static bool TryRun(string[] args, AccountStore store, TextWriter output, string? publicHost)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(output);
        if (args is not ["invite", .. var rest])
        {
            return false;
        }

        var token = store.Invite("setup", string.Join(' ', rest));
        var host = string.IsNullOrWhiteSpace(publicHost) ? "https://<host>" : $"https://{publicHost}";
        output.WriteLine($"{host}{AccountEndpoints.InvitationPath}/{token}");
        output.WriteLine($"Valid for {AccountStore.InvitationLifetime.TotalDays} days, once.");
        return true;
    }
}
