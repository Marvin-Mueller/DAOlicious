using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>A timer of a cooking, as <c>js/cooking.js</c> keeps it on the device.</summary>
/// <param name="Id">The device's id of the timer.</param>
/// <param name="Label">What it is for.</param>
/// <param name="Start">When it started, in milliseconds since 1970.</param>
/// <param name="End">When it is over, in the same measure.</param>
/// <param name="Rung">It has rung (or was over unheard) on the device that has the cooking.</param>
/// <param name="Url">The step that started it.</param>
public sealed record CookTimer(string Id, string Label, long Start, long End, bool Rung, string Url);

/// <summary>What a device says about the recipe it is cooking.</summary>
/// <param name="Screen">The screen on show, 0 for laying things out.</param>
/// <param name="Step">The recipe's step on it: another language cuts the steps into other screens.</param>
/// <param name="Timers">The recipe's timers.</param>
/// <param name="Checks">The ingredient lines ticked off.</param>
public sealed record CookPlace(int Screen, int Step, IReadOnlyList<CookTimer> Timers, IReadOnlyList<string> Checks);

/// <summary>A recipe being cooked on one device (<c>cook-now.json</c>, docs/features/cooking-on-another-device.md).</summary>
/// <param name="Id">Tells this cooking from an earlier one of the recipe.</param>
/// <param name="RecipeId">The recipe.</param>
/// <param name="Original">The original language was chosen, as in the page's address.</param>
/// <param name="Version">The text as written that was chosen (<see cref="RecipeVersion"/>), or null.</param>
/// <param name="Party">Who eats (<see cref="ActiveAudience.Key"/>).</param>
/// <param name="Guests">Guests at the table.</param>
/// <param name="Person">Who cooks: signed in on the device that has it, or null.</param>
/// <param name="Device">The device that has the cooking, and with it the timers.</param>
/// <param name="Kind">What that device is.</param>
/// <param name="Held">That device has the timers. Until it says so, the one before keeps ringing.</param>
/// <param name="Before">Devices that had it earlier.</param>
/// <param name="Place">Where the cook is.</param>
/// <param name="SeenAt">The device's last word.</param>
public sealed record CookNow(
    string Id,
    string RecipeId,
    bool Original,
    string? Version,
    string Party,
    int Guests,
    string? Person,
    string Device,
    CookDevice Kind,
    bool Held,
    IReadOnlyList<string> Before,
    CookPlace Place,
    DateTimeOffset SeenAt)
{
    /// <summary>A timer of this cooking still runs or waits to be heard.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Ringing => Place.Timers.Any(t => !t.Rung);
}

/// <summary>What a cooking runs on; the offer shows it as a small picture.</summary>
public enum CookDevice
{
    /// <summary>A phone.</summary>
    Phone = 0,

    /// <summary>A tablet.</summary>
    Tablet = 1,

    /// <summary>A computer.</summary>
    Computer = 2,
}

/// <summary>
/// What the household's devices are cooking right now, so that another one can go on with it.
/// Turned steps are saved without raising the household's stamp: open pages only care that a
/// cooking began, moved or ended.
/// </summary>
public sealed class CookNowStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder.</summary>
    public const string FileName = "cook-now.json";

    /// <summary>A cooking nobody touched for this long (after its last timer) is over.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(90);

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<CookNow> _file = household.ListFile<CookNow>(FileName);

    /// <summary>Everything being cooked, latest first.</summary>
    public IReadOnlyList<CookNow> Running(DateTimeOffset now)
    {
        lock (_gate)
        {
            return Load(now);
        }
    }

    /// <summary>
    /// Writes down a cooking that began; the device's earlier one of the same recipe is over. One that
    /// just moved there and whose timers it does not hold yet goes on instead: they would be lost.
    /// </summary>
    public CookNow Start(CookNow cooking, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(cooking);
        lock (_gate)
        {
            var running = Load(now);
            if (running.Find(c => c.RecipeId == cooking.RecipeId && c.Device == cooking.Device && !c.Held) is { } arriving)
            {
                return arriving;
            }

            _file.Save([cooking, .. running.Where(c => c.RecipeId != cooking.RecipeId || c.Device != cooking.Device)]);
            return cooking;
        }
    }

    /// <summary>
    /// Where the cook is now. Only the device that has the cooking changes it; the answer says who
    /// that is. Null when there is no such cooking (any more).
    /// </summary>
    public CookNow? Keep(string id, string device, CookPlace place, DateTimeOffset now)
    {
        lock (_gate)
        {
            var running = Load(now);
            if (running.Find(c => c.Id == id) is not { } cooking || cooking.Device != device)
            {
                return running.Find(c => c.Id == id);
            }

            var next = cooking with { Place = place, Held = true, SeenAt = now };
            // The device before may forget the timers now.
            _file.Save([next, .. running.Where(c => c.Id != id)], quiet: cooking.Held);
            return next;
        }
    }

    /// <summary>Moves a cooking to <paramref name="device"/>, where <paramref name="person"/> is signed in; null when it is over.</summary>
    public CookNow? Take(string id, string device, CookDevice kind, string? person, DateTimeOffset now)
    {
        lock (_gate)
        {
            var running = Load(now);
            if (running.Find(c => c.Id == id) is not { } cooking || cooking.Device == device)
            {
                return running.Find(c => c.Id == id);
            }

            var next = cooking with
            {
                Device = device,
                Kind = kind,
                Person = person ?? cooking.Person,
                Held = false,
                Before = [.. cooking.Before.Where(d => d != device), cooking.Device],
                SeenAt = now,
            };
            _file.Save([next, .. running.Where(c => c.Id != id && (c.RecipeId != cooking.RecipeId || c.Device != device))]);
            return next;
        }
    }

    /// <summary>The device that has it is done.</summary>
    public void End(string id, string device, DateTimeOffset now) => Remove(c => c.Id == id && c.Device == device, now);

    /// <summary>Two people go on with the recipe together (<see cref="CookTogetherStore"/>).</summary>
    public void EndRecipe(string recipeId, DateTimeOffset now) => Remove(c => c.RecipeId == recipeId, now);

    private void Remove(Predicate<CookNow> over, DateTimeOffset now)
    {
        lock (_gate)
        {
            var running = Load(now);
            if (running.Exists(over))
            {
                _file.Save([.. running.Where(c => !over(c))]);
            }
        }
    }

    private List<CookNow> Load(DateTimeOffset now) =>
        [.. (_file.Load(c => c is { Id: not null, RecipeId: not null, Party: not null, Device: not null, Before: not null, Place: { Timers: not null, Checks: not null } }) ?? [])
            .Where(c => now - LastSign(c) < Lifetime)];

    private static DateTimeOffset LastSign(CookNow cooking) =>
        cooking.Place.Timers.Where(t => !t.Rung).Select(t => DateTimeOffset.FromUnixTimeMilliseconds(t.End)).Append(cooking.SeenAt).Max();
}
