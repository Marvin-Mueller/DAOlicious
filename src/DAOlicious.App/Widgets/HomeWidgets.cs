#if ANDROID || IOS
using DAOlicious.App.Core;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Widgets;
using Microsoft.Data.Sqlite;

namespace DAOlicious.App.Widgets;

/// <summary>
/// Keeps the home screen widgets in step with the household on the device: writes a
/// <see cref="HomeGlance"/> when something changed. The widgets are drawn from the written one, also
/// when the system asks for them while the app is not running: on Android here, on the iPhone by the
/// widget extension in <c>native/apple/Phone</c>.
/// </summary>
/// <param name="household">The household on the device.</param>
/// <param name="session">Whether someone is signed in.</param>
/// <param name="texts">The words in the device's language.</param>
public sealed partial class HomeWidgets(HouseholdSync household, AppSession session, Texts texts)
{
    private readonly Lock _writing = new();
    private bool _following;
    private int _asked;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>
    /// Follows the household from now on. Called whenever the app comes to the front, because the days
    /// a glance covers move on without any change.
    /// </summary>
    public void Follow()
    {
        if (!_following)
        {
            _following = true;
            household.Changed += (_, _) => Update();
        }

        Update();
    }

    /// <summary>Changes come in bursts and on any thread: one writing serves all that arrived before it began.</summary>
    private void Update()
    {
        if (Interlocked.Exchange(ref _asked, 1) == 0)
        {
            _ = Task.Run(Write);
        }
    }

    private void Write()
    {
        lock (_writing)
        {
            _ = Interlocked.Exchange(ref _asked, 0);

            // Until the sign-in is read, or when it cannot be, nothing says that the last state is wrong.
            if (session.State == AppSessionState.Starting || session.KeptUnread)
            {
                return;
            }

            try
            {
                if (session.State == AppSessionState.SignedOut)
                {
                    Keep(HomeGlance.ForNobody);
                }
                else if (household.Data is not { } data)
                {
                    Keep(null); // what is stored belongs to somebody else
                }
                else if (Glance(data) is { } glance)
                {
                    Keep(glance);
                }

                // Otherwise the first sync is still bringing the parts.
            }
            catch (Exception e) when (e is SqliteException or IOException or InvalidOperationException or NotSupportedException)
            {
                // The widgets keep the last state; the app's own pages say what is wrong.
                Complain($"No new widgets: {e.GetType().Name}");
            }
        }
    }

    private partial void Keep(HomeGlance? glance);

    private static partial void Complain(string message);

    /// <summary>Null until all of the household that the widgets show has arrived.</summary>
    /// <param name="data">The household on the device.</param>
    private HomeGlance? Glance(DeviceData data) =>
        data.Household is { } home && data.WeekPlan() is { } plan && data.ShoppingList() is { } list
            ? HomeGlance.Of(plan.Meals, list.Lines, Today, home.People.Count, home.Party, data.Recipe, texts)
            : null;
}
#endif
