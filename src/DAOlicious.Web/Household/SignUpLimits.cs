namespace DAOlicious.Web.Household;

/// <summary>
/// How far sign-up may grow on the one Fly machine (wish 17f, ADR 0036 decision 10): how many
/// further households exist, how many links that start one an account may hold open, and how
/// many accounts a household may have. An open link reserves its household, so a link that was
/// handed out can still be used. Defaults fit the one machine and volume; the operator can set
/// them under <c>SignUp</c> in the configuration (e.g. <c>SignUp__Households</c>).
/// </summary>
/// <param name="Households">Most further households (household one not counted).</param>
/// <param name="OpenStartLinks">Most open links per account that start a new household.</param>
/// <param name="AccountsPerHousehold">Most accounts per household, open invitations included.</param>
public sealed record SignUpLimits(int Households = 20, int OpenStartLinks = 3, int AccountsPerHousehold = 12)
{
    /// <summary>Configuration section of the limits.</summary>
    public const string Section = "SignUp";

    /// <summary>The configured limits; missing or invalid values keep the defaults.</summary>
    public static SignUpLimits From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var defaults = new SignUpLimits();
        var section = configuration.GetSection(Section);
        return new SignUpLimits(
            Read(section, nameof(Households), defaults.Households),
            Read(section, nameof(OpenStartLinks), defaults.OpenStartLinks),
            Read(section, nameof(AccountsPerHousehold), defaults.AccountsPerHousehold));
    }

    /// <summary>
    /// Whether another link that starts a household may be made.
    /// </summary>
    /// <param name="households">Further households that exist.</param>
    /// <param name="openStartLinks">Open links that start a household, from every account.</param>
    /// <param name="openOfAccount">Those of them the asking account made.</param>
    public bool MayCreateStartLink(int households, int openStartLinks, int openOfAccount) =>
        households + openStartLinks < Households && openOfAccount < OpenStartLinks;

    /// <summary>Whether a link may still create its household when it is used.</summary>
    /// <param name="households">Further households that exist.</param>
    public bool MayStartHousehold(int households) => households < Households;

    /// <summary>Whether a household may invite one more account.</summary>
    /// <param name="accounts">Accounts of the household.</param>
    /// <param name="openInvitations">Its open invitations for new accounts.</param>
    public bool MayInviteAccount(int accounts, int openInvitations) =>
        accounts + openInvitations < AccountsPerHousehold;

    private static int Read(IConfigurationSection section, string key, int fallback) =>
        int.TryParse(section[key], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var value) && value >= 0
            ? value
            : fallback;
}
