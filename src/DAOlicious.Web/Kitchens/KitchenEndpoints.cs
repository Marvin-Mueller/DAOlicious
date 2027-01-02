using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Kitchens;

/// <summary>
/// <c>POST /kitchen/oven</c>: the household says how its oven heats, from the sheet of a temperature
/// in a step or from the settings (docs/plans/kitchen-fit.md). Antiforgery-validated by <c>UseAntiforgery()</c>.
/// </summary>
public static class KitchenEndpoints
{
    /// <summary>The form's target.</summary>
    public const string OvenPath = "/kitchen/oven";

    /// <summary>Form field of the mode: <see cref="Fan"/>, <see cref="Conventional"/> or <see cref="Forget"/>.</summary>
    public const string OvenField = "oven";

    /// <summary>The oven heats with a fan.</summary>
    public const string Fan = "fan";

    /// <summary>The oven heats from above and below.</summary>
    public const string Conventional = "conventional";

    /// <summary>The recipes read as written again.</summary>
    public const string Forget = "none";

    /// <summary>The form value of a mode.</summary>
    public static string ValueOf(OvenMode mode) => mode == OvenMode.Fan ? Fan : Conventional;

    /// <summary>Maps the endpoint.</summary>
    public static IEndpointRouteBuilder MapKitchenEndpoints(this IEndpointRouteBuilder app)
    {
        // Back to where the temperature stands: its changed number is the answer.
        _ = app.MapPost(OvenPath, (IFormCollection form, KitchenStore kitchen) =>
        {
            switch (form[OvenField].ToString())
            {
                case Fan:
                    kitchen.SetOven(OvenMode.Fan);
                    break;
                case Conventional:
                    kitchen.SetOven(OvenMode.Conventional);
                    break;
                case Forget:
                    kitchen.SetOven(null);
                    break;
                default:
                    break;
            }

            return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(form["returnUrl"].ToString()));
        });
        return app;
    }
}
