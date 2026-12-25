namespace DAOlicious.Domain;

/// <summary>Kind of a line on the kitchen card.</summary>
public enum CardItemKind
{
    /// <summary>Something the kitchen should leave out.</summary>
    Avoid = 0,

    /// <summary>A question for the staff.</summary>
    Ask = 1,
}

/// <summary>
/// One line of the kitchen card as a language-neutral template key (ADR 0033). The sentence
/// in the restaurant's language comes from reviewed templates, never from code.
/// </summary>
/// <param name="Kind">Leave out or ask.</param>
/// <param name="Key">Template key.</param>
/// <param name="TracesToo">Someone avoids even traces of it (<see cref="IntoleranceSettings.TracesToo"/>).</param>
/// <param name="FineKey">Template key of the ending that names the grains that are fine; null when none may be named.</param>
public sealed record CardItem(CardItemKind Kind, string Key, bool TracesToo = false, string? FineKey = null);

/// <summary>
/// Composes the kitchen card for eating out (ADR 0033): from the intolerance
/// settings of a party, what must be left out and what to ask, merged and de-duplicated so
/// the strictest setting wins ("everyone together", ADR 0006). Pure and deterministic.
/// Dislikes are taste (ADR 0006) and never reach the card; own "not tolerated" words are
/// free text in the person's language and stay off it too.
/// </summary>
public static class AllergyCard
{
    /// <summary>Histamine: the hand-written categories (never from the SIGHI list, ADR 0016).</summary>
    public const string Histamine = "avoid.histamine";

    /// <summary>Lactose in normal amounts (milk, cream, soft cheese).</summary>
    public const string Lactose = "avoid.lactose";

    /// <summary>Lactose down to small amounts (butter and hard cheese too).</summary>
    public const string LactoseStrict = "avoid.lactose-strict";

    /// <summary>Question: is the fish fresh today?</summary>
    public const string AskFishFresh = "ask.fish-fresh";

    /// <summary>Question: freshly cooked, not kept warm or from the day before?</summary>
    public const string AskFreshlyCooked = "ask.freshly-cooked";

    /// <summary>Question: wine, vinegar or soy sauce in the dish?</summary>
    public const string AskWineVinegar = "ask.wine-vinegar";

    /// <summary>Question: cream, butter or cheese in sauce, soup or on the vegetables?</summary>
    public const string AskCreamButter = "ask.cream-butter";

    /// <summary>Question: stock or a stock cube in it?</summary>
    public const string AskStock = "ask.stock";

    /// <summary>Question: what is in the sauce, dressing or marinade?</summary>
    public const string AskSauce = "ask.sauce";

    /// <summary>Question: fried in the same oil as fish, seafood or breaded food?</summary>
    public const string AskFryer = "ask.fryer";

    /// <summary>Question: can it be prepared separately with clean utensils?</summary>
    public const string AskSeparate = "ask.separate";

    /// <summary>Order of the questions on the card.</summary>
    private static readonly string[] AskOrder =
        [AskFishFresh, AskFreshlyCooked, AskWineVinegar, AskCreamButter, AskStock, AskSauce, AskFryer, AskSeparate];

    /// <summary>Traits that hide in stock and stock cubes.</summary>
    private const FoodTraits InStock =
        FoodTraits.Celery | FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Rye | FoodTraits.Meat | FoodTraits.MammalMeat | FoodTraits.Pork | FoodTraits.Fish
        | FoodTraits.Fructans;

    /// <summary>Traits that hide in sauces, dressings and marinades.</summary>
    private const FoodTraits InSauce =
        FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Rye | FoodTraits.Egg | FoodTraits.Milk | FoodTraits.Mustard | FoodTraits.Soy | FoodTraits.Sesame
        | FoodTraits.Fish | FoodTraits.TreeNuts | FoodTraits.Peanut | FoodTraits.Alcohol | FoodTraits.Sulphites
        | FoodTraits.Honey | FoodTraits.Fructose | FoodTraits.Celery | FoodTraits.Nightshades | FoodTraits.Legumes | LegumeKinds.All
        | FoodTraits.Lupin | FoodTraits.Fructans | FoodTraits.PineNuts | FoodTraits.PollenFoods | PollenKinds.Kinds
        | FoodTraits.LatexFruits | FoodTraits.LtpFoods;

    /// <summary>Traits a shared fryer passes on.</summary>
    private const FoodTraits InFryer = FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Rye | FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs;

    /// <summary>Allergens where traces matter, so separate preparation is worth asking for.</summary>
    private const FoodTraits Traces =
        FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Rye | FoodTraits.Crustaceans | FoodTraits.Egg | FoodTraits.Fish | FoodTraits.Peanut
        | FoodTraits.Soy | FoodTraits.Milk | FoodTraits.TreeNuts | FoodTraits.Celery | FoodTraits.Mustard
        | FoodTraits.Sesame | FoodTraits.Lupin | FoodTraits.Molluscs | TreeNutKinds.All | FoodTraits.PineNuts
        | FoodTraits.Buckwheat | FoodTraits.LatexFruits | FoodTraits.LtpFoods | LegumeKinds.All;

    /// <summary>Traits that wine, vinegar and soy sauce bring.</summary>
    private const FoodTraits InWine = FoodTraits.Alcohol | FoodTraits.Sulphites;

    /// <summary>
    /// Traits avoided by choice (diet, faith, abstinence), not because the body reacts:
    /// a card with only these must not claim an intolerance or allergy.
    /// </summary>
    public const FoodTraits ChoiceTraits =
        FoodTraits.Meat | FoodTraits.Pork | FoodTraits.Honey | FoodTraits.AnimalRennet | FoodTraits.Alcohol
        | FoodTraits.Insects;

    /// <summary>
    /// Whether a person's card lines include an intolerance or allergy (histamine, lactose or
    /// a trait that is no choice), so the card may say so; diet and choice alone do not.
    /// </summary>
    public static bool IsMedical(IntoleranceSettings person)
    {
        ArgumentNullException.ThrowIfNull(person);
        return person.HistamineActive || person.LactoseActive
            || (TraitFamilies.Expand(person.Avoid) & ~ChoiceTraits) != FoodTraits.None;
    }

    /// <summary>Every named trait in declaration order (one card line each).</summary>
    public static IReadOnlyList<FoodTraits> Traits { get; } =
        [.. Enum.GetValues<FoodTraits>().Where(t => t != FoodTraits.None)];

    /// <summary>Diets that leave something out, mildest first.</summary>
    private static readonly Diet[] Diets = [Diet.Pescetarian, Diet.Vegetarian, Diet.Vegan];

    /// <summary>Template key of a trait ("avoid.trait.TreeNuts").</summary>
    public static string TraitKey(FoodTraits trait) => $"avoid.trait.{trait}";

    /// <summary>Template key of a diet ("avoid.diet.Vegan").</summary>
    public static string DietKey(Diet diet) => $"avoid.diet.{diet}";

    /// <summary>Avoided on its own, one of these leaves the other grains fine, and the card says so.</summary>
    private const FoodTraits SingleGrains = FoodTraits.Wheat | FoodTraits.Rye;

    /// <summary>Traits whose own line rules out several grains, so no line may call a grain fine.</summary>
    private const FoodTraits ManyGrains = FoodTraits.Gluten | FoodTraits.Fructans | FoodTraits.Nickel;

    /// <summary>Every key <see cref="Compose"/> can return (for the template completeness test).</summary>
    public static IReadOnlyList<string> AllKeys { get; } =
    [
        Histamine, Lactose, LactoseStrict,
        .. Diets.Select(DietKey),
        .. Traits.Select(TraitKey),
        .. Traits.Where(t => SingleGrains.HasFlag(t)).SelectMany(t => new[] { $"{TraitKey(t)}.fine", $"{TraitKey(t)}.fine-both" }),
        .. AskOrder,
    ];

    /// <summary>Card lines for a party: "leave out" first, then the questions.</summary>
    public static IReadOnlyList<CardItem> Compose(IEnumerable<IntoleranceSettings> party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var people = party.ToList();
        var histamine = people.Any(p => p.HistamineActive);
        var lactose = people.Any(p => p.LactoseActive);
        var lactoseStrict = people.Any(p => p.LactoseActive && p.AvoidLowLactose);
        var diet = people.Select(p => p.Diet).DefaultIfEmpty(Diet.Omnivore).Max();
        // Ticked by the person themselves: always named, even when a diet line covers it
        // (a fish allergy next to a vegetarian must not read as a diet choice).
        var ticked = people.Aggregate(FoodTraits.None, (all, p) => all | TraitFamilies.Expand(p.Avoid));
        var avoided = people.Aggregate(FoodTraits.None, (all, p) => all | p.EffectiveAvoid);
        // As for scanned products: a switch counts only for what its person avoids.
        var strict = people.Aggregate(FoodTraits.None, (all, p) => all | (TraitFamilies.Expand(p.TracesToo) & p.EffectiveAvoid));

        List<CardItem> items = [];
        if (histamine)
        {
            items.Add(new(CardItemKind.Avoid, Histamine));
        }

        if (lactose)
        {
            items.Add(new(CardItemKind.Avoid, lactoseStrict ? LactoseStrict : Lactose));
        }

        if (diet != Diet.Omnivore)
        {
            items.Add(new(CardItemKind.Avoid, DietKey(diet)));
        }

        foreach (var trait in ShownTraits(avoided, ticked, diet))
        {
            items.Add(new(CardItemKind.Avoid, TraitKey(trait), NamesTraces(trait, strict), FineKey(trait, avoided)));
        }

        var asks = Questions(histamine, lactose, avoided, strict);
        items.AddRange(AskOrder.Where(asks.Contains).Select(k => new CardItem(CardItemKind.Ask, k)));
        return items;
    }

    /// <summary>
    /// Traits named on their own: what only the diet leaves out is said by the diet line,
    /// but a trait someone ticked themselves is always named. Single nuts are dropped when
    /// "nuts" covers them, the single pulses when "legumes" does, the pollen kinds when "pollen allergy" does. Animal rennet stays with a meat-free diet unless everyone allows
    /// it (<see cref="IntoleranceSettings.EffectiveAvoid"/>), because kitchens rarely think of it.
    /// Insects get no line: hardly any dish has them, and every extra line hides the ones that matter.
    /// </summary>
    private static IEnumerable<FoodTraits> ShownTraits(FoodTraits avoided, FoodTraits ticked, Diet diet)
    {
        var covered = DietRules.Excludes(diet) & ~FoodTraits.AnimalRennet & ~ticked;
        if (avoided.HasFlag(FoodTraits.TreeNuts))
        {
            covered |= TreeNutKinds.All;
        }

        if (avoided.HasFlag(FoodTraits.PollenFoods))
        {
            covered |= PollenKinds.Kinds;
        }

        if (avoided.HasFlag(FoodTraits.Legumes))
        {
            covered |= LegumeKinds.All;
        }

        return Traits.Where(t => avoided.HasFlag(t) && !covered.HasFlag(t));
    }

    /// <summary>
    /// Whether a trait's line also rules out traces. The "nuts" line stands in for the single nuts
    /// and "legumes" for the single pulses (<see cref="ShownTraits"/>), so they take over their
    /// switches; other families name their members on lines of their own.
    /// </summary>
    private static bool NamesTraces(FoodTraits trait, FoodTraits strict) =>
        strict.HasFlag(trait)
        || (trait == FoodTraits.TreeNuts && (strict & TreeNutKinds.All) != FoodTraits.None)
        || (trait == FoodTraits.Legumes && (strict & LegumeKinds.All) != FoodTraits.None);

    /// <summary>
    /// The ending "rye, barley and oats are fine" of a single grain's line. It never names a grain the
    /// same card rules out: wheat and rye together leave barley and oats, and next to gluten, fructans
    /// or nickel there is no ending at all.
    /// </summary>
    private static string? FineKey(FoodTraits trait, FoodTraits avoided)
    {
        var ending = avoided.HasFlag(SingleGrains) ? "fine-both" : "fine";
        return SingleGrains.HasFlag(trait) && (avoided & ManyGrains) == FoodTraits.None
            ? $"{TraitKey(trait)}.{ending}"
            : null;
    }

    private static HashSet<string> Questions(bool histamine, bool lactose, FoodTraits avoided, FoodTraits strict)
    {
        bool Any(FoodTraits traits)
        {
            return (avoided & traits) != FoodTraits.None;
        }

        (bool When, string Key)[] rules =
        [
            (histamine, AskFishFresh),
            (histamine, AskFreshlyCooked),
            (histamine || Any(InWine), AskWineVinegar),
            (lactose || Any(FoodTraits.Milk), AskCreamButter),
            (histamine || Any(InStock), AskStock),
            (lactose || Any(InSauce), AskSauce),
            (Any(InFryer), AskFryer),
            (Any(Traces) || strict != FoodTraits.None, AskSeparate),
        ];
        return [.. rules.Where(r => r.When).Select(r => r.Key)];
    }
}
