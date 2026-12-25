using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Recipes;

/// <summary>A recipe two people are cooking right now (<c>cook-together.json</c>, docs/features/cooking-together.md).</summary>
/// <param name="StartedAt">When it began; it ends on its own after <see cref="CookTogetherStore.Lifetime"/>.</param>
/// <param name="RecipeId">The recipe.</param>
/// <param name="Original">The original language was chosen, as in the page's address.</param>
/// <param name="Version">The text as written that was chosen (<see cref="RecipeVersion"/>), or null.</param>
/// <param name="Language">The language of the steps. Both phones show the same text: another language is cut into other screens.</param>
/// <param name="Party">Who eats (<see cref="ActiveAudience.Key"/>), so both phones show the same substitutes and amounts.</param>
/// <param name="Guests">Guests at the table.</param>
/// <param name="People">The two people: at the stove, beside it.</param>
/// <param name="Owners">Who has each screen, as a position in <paramref name="People"/>.</param>
/// <param name="Done">Numbers (from 1) of the screens that are done.</param>
/// <param name="EndedAt">When it ended; null while it runs. Kept for the end of the cooking, which counts for this party on every phone.</param>
public sealed record CookTogether(
    DateTimeOffset StartedAt,
    string RecipeId,
    bool Original,
    string? Version,
    ContentLanguage Language,
    string Party,
    int Guests,
    IReadOnlyList<string> People,
    IReadOnlyList<int> Owners,
    IReadOnlyList<int> Done,
    DateTimeOffset? EndedAt = null)
{
    /// <summary>Tells this cooking from an earlier one, so a late tap of that one changes nothing.</summary>
    public string Id => StartedAt.ToUnixTimeMilliseconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// Cooking together (docs/features/cooking-together.md): at most one recipe per household. Every
/// change raises the household's stamp, which open phones follow (ADR 0089). It ends with the last
/// screen, with "Beenden", and on its own after <see cref="Lifetime"/>.
/// </summary>
public sealed class CookTogetherStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder.</summary>
    public const string FileName = "cook-together.json";

    /// <summary>A forgotten one must not shape tomorrow's cooking.</summary>
    public static readonly TimeSpan Lifetime = ShoppingListStore.TogetherLifetime;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<CookTogether> _file = household.ListFile<CookTogether>(FileName);

    /// <summary>What is being cooked together, or null.</summary>
    public CookTogether? Running(DateTimeOffset now)
    {
        lock (_gate)
        {
            return Load(now);
        }
    }

    /// <summary>The cooking of this recipe that has just ended, or null.</summary>
    public CookTogether? Ended(string recipeId, DateTimeOffset now)
    {
        lock (_gate)
        {
            return Stored(now) is { EndedAt: not null } ended && ended.RecipeId == recipeId ? ended : null;
        }
    }

    /// <summary>Starts cooking together; replaces what ran before.</summary>
    public void Start(CookTogether cooking)
    {
        ArgumentNullException.ThrowIfNull(cooking);
        lock (_gate)
        {
            _file.Save([cooking]);
        }
    }

    /// <summary>Marks a screen as done or open again. The last one ends the cooking.</summary>
    public void Mark(string id, int screen, bool done, DateTimeOffset now) =>
        Change(id, now, c => screen < 1 || screen > c.Owners.Count ? c : c with
        {
            Done = done ? [.. c.Done.Append(screen).Distinct().Order()] : [.. c.Done.Where(n => n != screen)],
        });

    /// <summary>Gives a screen that is still open to one of the two (position in <see cref="CookTogether.People"/>).</summary>
    public void Give(string id, int screen, int person, DateTimeOffset now) =>
        Change(id, now, c => screen < 1 || screen > c.Owners.Count || person < 0 || person >= c.People.Count || c.Done.Contains(screen)
            ? c
            : c with { Owners = [.. c.Owners.Select((owner, i) => i == screen - 1 ? person : owner)] });

    /// <summary>Ends the cooking with this id; a later one goes on.</summary>
    public void End(string id, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (Load(now) is { } running && running.Id == id)
            {
                _file.Save([running with { EndedAt = now }]);
            }
        }
    }

    private void Change(string id, DateTimeOffset now, Func<CookTogether, CookTogether> change)
    {
        lock (_gate)
        {
            if (Load(now) is not { } running || running.Id != id)
            {
                return;
            }

            var next = change(running);
            if (!ReferenceEquals(next, running))
            {
                _file.Save(next.Done.Count == next.Owners.Count ? [next with { EndedAt = now }] : [next]);
            }
        }
    }

    private CookTogether? Load(DateTimeOffset now) => Stored(now) is { EndedAt: null } running ? running : null;

    private CookTogether? Stored(DateTimeOffset now) =>
        _file.Load(c => c is { RecipeId: not null, Language.Chain: not null, Party: not null, People.Count: 2, Owners.Count: > 0, Done: not null })
            ?.FirstOrDefault() is { } c && now - c.StartedAt < Lifetime && now >= c.StartedAt
            ? c
            : null;
}
