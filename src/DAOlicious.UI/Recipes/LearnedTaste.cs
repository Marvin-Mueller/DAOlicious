using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>Where a dish stands for a party when several suit it equally well.</summary>
public enum TasteStep
{
    /// <summary>Probably to their taste.</summary>
    Liked = 0,

    /// <summary>Nothing known, or mixed.</summary>
    Open = 1,

    /// <summary>Probably not to somebody's taste: last, never hidden.</summary>
    Disliked = 2,
}

/// <summary>
/// What each person of a party likes, worked out from what the household stored anyway: stars, the
/// heart, dishes cooked again and past votes (docs/features/learned-taste.md). Nothing is kept, so taking
/// a star back takes back what was learned from it. Pure and deterministic. It only orders dishes that
/// suit equally well: it never touches a verdict, and a dish somebody did not tolerate teaches
/// nothing about their taste.
/// </summary>
public sealed class LearnedTaste
{
    /// <summary>Fewer dishes than this say something about themselves only, not about similar ones.</summary>
    public const int MinDishes = 3;

    /// <summary>From this score on a dish counts as liked, below its negative as disliked.</summary>
    public const double Clear = 0.15;

    /// <summary>Neutral evidence every ingredient starts with, so one dish does not decide about it.</summary>
    private const double Prior = 1.5;

    /// <summary>What one dish alone suggests may be the dish and not the ingredient: it takes two to name one.</summary>
    private const int MinDishesOfFood = 2;

    /// <summary>Repeats of a dish, and votes about it, that count at most.</summary>
    private const int MaxRepeats = 3;

    /// <summary>Nobody's taste is known: every dish is <see cref="TasteStep.Open"/>.</summary>
    public static readonly LearnedTaste Nothing = new([], [], [], []);

    private readonly IReadOnlyList<PersonTaste> _people;
    private readonly HashSet<string> _known;
    private readonly HashSet<string> _notTolerated;
    private readonly Dictionary<string, IReadOnlyDictionary<string, double>> _parts;
    private readonly Dictionary<string, int> _dishesWith;

    /// <summary>Scores of the dishes asked for so far: a week asks for the same dish on every evening.</summary>
    private readonly Dictionary<string, IReadOnlyList<double>> _scores = [with(StringComparer.Ordinal)];

    private LearnedTaste(
        IReadOnlyList<PersonTaste> people, HashSet<string> known, HashSet<string> notTolerated, Dictionary<string, IReadOnlyDictionary<string, double>> parts)
    {
        _people = people;
        _known = known;
        _notTolerated = notTolerated;
        _parts = parts;
        _dishesWith = parts.Values.SelectMany(p => p.Keys).CountBy(k => k, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);
    }

    /// <summary>How many people take turns (<see cref="ForTurn"/>).</summary>
    public int People => _people.Count;

    /// <summary>One person: what they said or showed per dish, and what follows for ingredients.</summary>
    private sealed record PersonTaste(PersonProfile Person, IReadOnlyDictionary<string, Evidence> Dishes, Dictionary<string, Learned> Parts)
    {
        /// <summary>What the person said is not so; it counts for nothing until they bring it back.</summary>
        public HashSet<string> TakenBack { get; } = [with(StringComparer.Ordinal), .. (Person.NotLearned ?? []).Select(TasteRule.Normalize)];

        /// <summary>How much they like an ingredient or category, 0 when nothing is known or it was taken back.</summary>
        public double Liking(string part) => TakenBack.Contains(part) ? 0 : Parts.GetValueOrDefault(part).Value;

        /// <summary>Whether the person's own "does not like" list names it.</summary>
        public bool Dislikes(string food) => Person.Dislikes is { Count: > 0 } && IsDisliked(food, translated: false);

        private readonly Dictionary<(string Name, bool Translated), bool> _disliked = [];

        /// <summary>
        /// Whether something in the dish is on the person's "does not like" list, in any language it was
        /// typed in. Dishes share most of their ingredients, so each name is compared once.
        /// </summary>
        public bool Dislikes(TasteDish dish) =>
            Person.Dislikes is { Count: > 0 }
            && (dish.Names.Any(n => IsDisliked(n, translated: false)) || dish.TranslatedNames?.Any(n => IsDisliked(n, translated: true)) == true);

        private bool IsDisliked(string name, bool translated) =>
            _disliked.TryGetValue((name, translated), out var known)
                ? known
                : _disliked[(name, translated)] = TasteRule.Find([Person], translated ? [] : [name], translated ? [name] : null).Count > 0;
    }

    /// <summary>What was learned about one ingredient or category, and from how many dishes.</summary>
    private readonly record struct Learned(double Value, int Dishes);

    /// <summary>What speaks for (1) or against (-1) a dish and how much there is of it.</summary>
    private readonly record struct Evidence(double Value, double Weight, bool ByHand = false);

    /// <summary>Learns the taste of <paramref name="people"/>.</summary>
    /// <param name="people">The party.</param>
    /// <param name="dishes">Every dish of the household.</param>
    /// <param name="extras">Stars, hearts and "Tolerated it?" answers per recipe id.</param>
    /// <param name="eaten">Planned dishes of past days, cooked fresh.</param>
    /// <param name="ballots">Picks of votes that are over.</param>
    /// <param name="swapped">Dishes of past days that were exchanged for another one.</param>
    public static LearnedTaste Learn(
        IReadOnlyList<PersonProfile> people,
        IReadOnlyList<TasteDish> dishes,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<EatenDish> eaten,
        IReadOnlyList<TasteBallot> ballots,
        IReadOnlyList<SwappedDish>? swapped = null)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(dishes);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(eaten);
        ArgumentNullException.ThrowIfNull(ballots);

        var parts = dishes.DistinctBy(d => d.Id).ToDictionary(d => d.Id, d => d.Parts(), StringComparer.Ordinal);
        var tastes = people.Select(p => Of(p, parts, extras, eaten, ballots, swapped ?? [])).ToList();

        var ids = people.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        // "Tolerated it" says nothing about taste, but it does say they have had the dish. Only offered in a
        // vote and passed over, or exchanged on the week, is the other way round: a light sign against it, but nobody has had it.
        HashSet<string> known =
        [
            with(StringComparer.Ordinal),
            .. ballots.Where(b => ids.Contains(b.PersonId)).Select(b => b.Picked),
            .. eaten.Where(e => e.People.Any(ids.Contains)).Select(e => e.RecipeId),
            .. extras.Values
                .Where(e => e.Favorite
                    || e.Ratings?.Any(r => ids.Contains(r.PersonId)) == true
                    || e.Tried?.Any(t => ids.Contains(t.PersonId)) == true)
                .Select(e => e.RecipeId),
        ];
        HashSet<string> notTolerated = [with(StringComparer.Ordinal), .. extras.Values.Where(e => ids.Any(id => NotTolerated(e, id))).Select(e => e.RecipeId)];
        return new LearnedTaste(tastes, known, notTolerated, parts);
    }

    /// <summary>
    /// How much a person probably likes a dish, from -1 to 1; 0 when nothing is known. What they set by
    /// hand decides alone: their stars for this dish first, then a word on their "does not like" list.
    /// </summary>
    public double Score(string personId, TasteDish dish)
    {
        ArgumentNullException.ThrowIfNull(dish);
        if (_people.FirstOrDefault(p => p.Person.Id == personId) is not { } taste)
        {
            return 0;
        }

        var own = taste.Dishes.GetValueOrDefault(dish.Id);
        if (own.ByHand)
        {
            return own.Value;
        }

        if (taste.Dislikes(dish))
        {
            return -1;
        }

        double sum = 0, weights = 0;
        foreach (var (part, inDish) in _parts.GetValueOrDefault(dish.Id) ?? dish.Parts())
        {
            var weight = inDish * Rarity(part);
            sum += weight * taste.Liking(part);
            weights += weight;
        }

        var similar = weights > 0 ? sum / weights : 0;
        return (similar + (own.Weight * own.Value)) / (1 + own.Weight);
    }

    /// <summary>
    /// The ingredients the app thinks a person likes or does not like, the clearest first, then those they
    /// took back. What is in very many dishes (salt, onion) is left out, and so is what the person said
    /// themselves ("does not like").
    /// </summary>
    public IReadOnlyList<LearnedFood> Foods(string personId)
    {
        if (_people.FirstOrDefault(p => p.Person.Id == personId) is not { } taste)
        {
            return [];
        }

        var common = Math.Max(3, _parts.Count / 4);
        var clear = taste.Parts
            .Where(p => p.Key[0] != '#'
                && p.Value.Dishes >= MinDishesOfFood
                && Math.Abs(p.Value.Value) >= Clear
                && _dishesWith.GetValueOrDefault(p.Key) <= common
                && !taste.TakenBack.Contains(p.Key)
                && !taste.Dislikes(p.Key))
            .OrderByDescending(p => Math.Abs(p.Value.Value) * Rarity(p.Key))
            .ThenBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => new LearnedFood(p.Key, p.Value.Value))
            .ToList();
        return
        [
            .. clear,
            .. taste.TakenBack.Order(StringComparer.Ordinal).Select(f => new LearnedFood(f, taste.Parts.GetValueOrDefault(f).Value, TakenBack: true)),
        ];
    }

    /// <summary>
    /// Where the dish stands for the whole party: disliked when it is for one of them, liked when they
    /// like it on average, so everybody's own favourites are among the liked ones.
    /// </summary>
    public TasteStep For(TasteDish dish) => Step(dish, scores => scores.Average());

    /// <summary>
    /// The same when it is one person's turn: their taste counts, but still nothing another one dislikes.
    /// The turns go round, so people with different tastes both get theirs.
    /// </summary>
    /// <param name="dish">The dish.</param>
    /// <param name="turn">Number of the turn, 0 or more.</param>
    public TasteStep ForTurn(TasteDish dish, int turn) => Step(dish, scores => scores[turn % scores.Count]);

    /// <summary>
    /// The same when it is time for something new: dishes nobody of the party has had or judged come
    /// first, whatever they are made of.
    /// </summary>
    public TasteStep ForSomethingNew(TasteDish dish)
    {
        ArgumentNullException.ThrowIfNull(dish);
        return Step(dish, _ => IsNew(dish) ? 1 : 0);
    }

    /// <summary>Who of the party probably likes the dish, to say why it is offered; nobody when somebody did not tolerate it.</summary>
    public IReadOnlyList<PersonProfile> LikedBy(TasteDish dish)
    {
        ArgumentNullException.ThrowIfNull(dish);
        return _notTolerated.Contains(dish.Id) ? [] : [.. _people.Select(p => p.Person).Where(p => Score(p.Id, dish) >= Clear)];
    }

    /// <summary>Whether nobody of the party has had or judged the dish; false while nothing is known about any dish.</summary>
    public bool IsNew(TasteDish dish)
    {
        ArgumentNullException.ThrowIfNull(dish);
        return _known.Count > 0 && !_known.Contains(dish.Id);
    }

    private TasteStep Step(TasteDish dish, Func<IReadOnlyList<double>, double> liking)
    {
        ArgumentNullException.ThrowIfNull(dish);
        if (_people.Count == 0)
        {
            return TasteStep.Open;
        }

        if (!_scores.TryGetValue(dish.Id, out var scores))
        {
            _scores[dish.Id] = scores = [.. _people.Select(p => Score(p.Person.Id, dish))];
        }

        return scores.Min() switch
        {
            <= -Clear => TasteStep.Disliked,
            _ when liking(scores) >= Clear && !_notTolerated.Contains(dish.Id) => TasteStep.Liked,
            _ => TasteStep.Open,
        };
    }

    /// <summary>What is in nearly every dish (onion, salt) says little about taste; what is rare says much.</summary>
    private double Rarity(string part) =>
        Math.Log(1 + ((double)_parts.Count / Math.Max(1, _dishesWith.GetValueOrDefault(part))));

    private static PersonTaste Of(
        PersonProfile person,
        Dictionary<string, IReadOnlyDictionary<string, double>> parts,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<EatenDish> eaten,
        IReadOnlyList<TasteBallot> ballots,
        IReadOnlyList<SwappedDish> swapped)
    {
        var days = eaten.Where(e => e.People.Contains(person.Id))
            .GroupBy(e => e.RecipeId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Day).Distinct().Count(), StringComparer.Ordinal);
        var own = ballots.Where(b => b.PersonId == person.Id).ToList();
        var picked = own.CountBy(b => b.Picked, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);
        // Exchanged or passed over in a vote: there was something they would rather have that day.
        var passed = own.SelectMany(b => b.Offered.Where(o => o != b.Picked))
            .Concat(swapped.Where(s => s.People.Contains(person.Id)).Select(s => s.RecipeId))
            .CountBy(id => id, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);

        var dishes = new Dictionary<string, Evidence>(StringComparer.Ordinal);
        foreach (var id in extras.Keys.Concat(days.Keys).Concat(picked.Keys).Concat(passed.Keys).Distinct(StringComparer.Ordinal))
        {
            var evidence = About(person.Id, extras.GetValueOrDefault(id), days.GetValueOrDefault(id), picked.GetValueOrDefault(id), passed.GetValueOrDefault(id));
            if (evidence.Weight > 0)
            {
                dishes[id] = evidence;
            }
        }

        var learned = dishes.Where(d => parts.ContainsKey(d.Key)).ToList();
        return new PersonTaste(person, dishes, learned.Count < MinDishes ? [] : PartsOf(learned, parts));
    }

    /// <summary>Per ingredient the mean of its dishes, pulled towards neutral while there are few.</summary>
    private static Dictionary<string, Learned> PartsOf(
        List<KeyValuePair<string, Evidence>> learned, Dictionary<string, IReadOnlyDictionary<string, double>> parts)
    {
        var sums = new Dictionary<string, (double Value, double Weight, int Dishes)>(StringComparer.Ordinal);
        foreach (var (id, evidence) in learned)
        {
            foreach (var part in parts[id].Keys)
            {
                var (value, weight, count) = sums.GetValueOrDefault(part);
                sums[part] = (value + (evidence.Weight * evidence.Value), weight + evidence.Weight, count + 1);
            }
        }

        return sums.ToDictionary(s => s.Key, s => new Learned(s.Value.Value / (s.Value.Weight + Prior), s.Value.Dishes), StringComparer.Ordinal);
    }

    /// <summary>What one person said or showed about one dish; no weight when nothing.</summary>
    private static Evidence About(string personId, RecipeExtras? extras, int days, int picked, int passed)
    {
        var stars = extras?.Ratings?.FirstOrDefault(r => r.PersonId == personId)?.Stars;
        if (extras is not null && NotTolerated(extras, personId))
        {
            // Few stars, few repeats and no votes may all come from the reaction. Praise cannot.
            return stars >= RatingEntry.Liked ? new Evidence(Praise(stars.Value), 1, ByHand: true) : default;
        }

        if (stars is { } given)
        {
            return new Evidence(Praise(given), 1, ByHand: true);
        }

        // Once may be the app's own suggestion; coming back to a dish is the household's choice.
        ReadOnlySpan<(double Value, double Weight)> signs =
        [
            (1, extras?.Favorite == true ? 0.5 : 0),
            (0.6, 0.3 * Math.Clamp(days - 1, 0, MaxRepeats)),
            (0.6, 0.3 * Math.Min(picked, MaxRepeats)),
            (-0.3, 0.1 * Math.Min(passed, MaxRepeats)),
        ];
        double sum = 0, weight = 0;
        foreach (var (value, much) in signs)
        {
            sum += value * much;
            weight += much;
        }

        return weight > 0 ? new Evidence(sum / weight, weight) : default;
    }

    /// <summary>
    /// Stars as a value. Four stars are half of five: one tap after cooking gives them to everybody at
    /// the table.
    /// </summary>
    private static double Praise(int stars) => (stars - 3) / 2.0;

    private static bool NotTolerated(RecipeExtras extras, string personId) =>
        extras.Tried?.Any(t => t.Doubtful && t.PersonId == personId) == true;
}
