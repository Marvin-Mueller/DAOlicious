using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Lines that name more than one food: joined by "und" (<see cref="JoinedFoods"/>) or a food and
/// what it lies in (<see cref="FoodInMedium"/>). Every food is rated, the line carries the worst.
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// The foods of a joined line ("salz und pfeffer", "tomaten in olivenöl"), or none when the
    /// name is one food or the lists know the whole name (a neutral food or an exact histamine
    /// entry or alias).
    /// </summary>
    private IReadOnlyList<string> Joined(string canonicalName)
    {
        if (IsKnownWhole(canonicalName))
        {
            return [];
        }

        var name = FoodInMedium.WithoutJoinedStates(SaltedFish.WithSeasoningJoined(canonicalName, IsFish));
        var joined = WithPreparationsAtTheirFood(JoinedFoods.Parts(name));
        return joined.Count == 0
            ? [.. FoodAndMedium(name).Select(f => f.Name)]
            : [.. joined.SelectMany(p => FoodAndMedium(p) is { Count: > 0 } foods ? foods.Select(f => f.Name) : [p])];
    }

    /// <summary>
    /// A fish the list rates by how it is kept in the medium ("Hering in Essig", "Lachs in der Dose")
    /// stays one food: its fresh entry does not count for it. A fish whose own name says how it is
    /// kept ("Fischstäbchen in Tomatensauce") keeps that entry next to its medium. Meat that says
    /// how it is kept ("Rindfleisch getrocknet") is one food too.
    /// </summary>
    private IReadOnlyList<FoodPart> FoodAndMedium(string name)
    {
        if (IsKnownWhole(name))
        {
            return [];
        }

        if (KeptMeat(name) is not null)
        {
            return BesideKeptMeat(name) is { Count: > 0 } beside ? beside : InFrontOfKeptMeat(name);
        }

        if (FoodInMedium.PartsAsWritten(name) is not { Count: > 0 } foods)
        {
            return FlaggedFromPickleJar(name);
        }

        if (KeptFish(name) is { } kept && kept != KeptFish(foods[0].Name))
        {
            return [];
        }

        // "Rindfleisch in Öl mariniert": what stands behind the medium is said of the meat. The food in
        // front may also name its own pack ("Tomaten aus dem Glas in Öl").
        var front = FoodInMedium.WithStateBehindMedium(name, foods[0].Name) is var treated && KeptMeat(treated) is not null
            ? foods[0] with { Name = treated }
            : foods[0];
        return [.. foods.Skip(1).Prepend(front).SelectMany(FoodsOf)];
    }

    /// <summary>
    /// "Nudeln in Tomatensauce mit gehacktem Rindfleisch": the kept meat is only the last food, and
    /// those in front of it count too, each with its own note. None when the meat is the whole name.
    /// </summary>
    private IReadOnlyList<FoodPart> BesideKeptMeat(string name)
    {
        const string With = " mit ";
        var end = name.LastIndexOf(With, StringComparison.Ordinal);
        if (end < 0 || !FoodInMedium.NamesMedium(name[..end]))
        {
            return [];
        }

        var (front, meat) = (name[..end], name[(end + With.Length)..]);
        return [.. FoodsOf(new(front, front)), new(meat, meat)];
    }

    /// <summary>
    /// "Senf in Sojasauce + gehacktes Lammfleisch": the state is said of the meat alone, and the foods in front of the
    /// joiners count too, each on its own. None when the lists rate none of them, so a word that is no food leaves the
    /// name whole.
    /// </summary>
    private IReadOnlyList<FoodPart> InFrontOfKeptMeat(string name)
    {
        var joiners = JoinerInFront().Matches(name);
        for (var i = joiners.Count - 1; i >= 0; i--)
        {
            var (front, meat) = (name[..joiners[i].Index], name[(joiners[i].Index + joiners[i].Length)..]);
            if (KeptMeat(meat) is not null)
            {
                var foods = JoinerInFront().Split(front).Where(f => Lookup(f, f).Histamine is not null).ToList();
                return foods.Count == 0 ? [] : [.. foods.SelectMany(f => FoodsOf(new(f, f))), new(meat, meat)];
            }
        }

        return [];
    }

    /// <summary>Neither "und" (<see cref="JoinedFoods"/>) nor "oder", which are read before.</summary>
    [GeneratedRegex(@"\s+(?:[^\p{L}\d\s()]+|plus|sowie|samt|mitsamt|nebst)\s+", RegexOptions.CultureInvariant)]
    private static partial Regex JoinerInFront();

    /// <summary>A food of a split line, which may be split again; a rewritten name keeps the words it came from.</summary>
    private IReadOnlyList<FoodPart> FoodsOf(FoodPart food) => FoodAndMedium(food.Name) switch
    {
        [] => [food],
        [var single] => [single with { Written = food.Written }],
        var several => several,
    };

    /// <summary>
    /// The jar of a vegetable that is usually sold pickled keeps a gap, because the fresh entry would
    /// be too mild. Chilli or garlic is flagged fresh already, and that flag must not get lost.
    /// </summary>
    private IReadOnlyList<FoodPart> FlaggedFromPickleJar(string name) =>
        FoodInMedium.VegetableFromPickleJar(name) is { } fresh
            && Lookup(fresh, fresh).Histamine is { Class: not ToleranceClass.WellTolerated }
                ? FoodsOf(new(fresh, name))
                : [];

    private HistamineProfile? KeptFish(string name) =>
        sighi.HistamineOfPreservedFish(name) is { } kept && IsFish(name) ? kept : null;

    private bool IsFish(string name) => traits.Match(name).Contains.HasFlag(FoodTraits.Fish);

    /// <summary>Few names say how a meat is kept, so the costly trait match comes last.</summary>
    private HistamineProfile? KeptMeat(string name) =>
        sighi.HistamineOfKeptMeat(FoodInMedium.WithoutJoinedStates(name)) is { } kept
            && traits.Match(name).Contains.HasFlag(FoodTraits.Meat) ? kept : null;

    /// <param name="Name">The food as the canonical name spells it.</param>
    /// <param name="Text">The name and what the line says of it ("nudeln (glutenfrei)").</param>
    private sealed record LineFood(string Name, string Text)
    {
        /// <summary>
        /// What the histamine of the food is rated by when that is not its name alone: "tomaten" for "tomaten gehackt".
        /// </summary>
        public IReadOnlyList<string> Readings { get; init; } = [];
    }

    /// <summary>
    /// "Speck getrocknet (vegan) in Milch" counts as answered by the bacon's name
    /// (<see cref="SingleGap"/>), so a note must not leave the food without a histamine rating.
    /// </summary>
    private (TraitMatch Match, HistamineProfile? Histamine, LactoseLoad? Lactose) LookupLineFood(LineFood food)
    {
        var load = LookupOne(food.Name, food.Text);
        return load.Histamine is null ? load with { Histamine = LookupOne(food.Name, food.Name).Histamine } : load;
    }

    /// <summary>
    /// Every food of a line in which one says what it lies in or how a meat is kept; none for any
    /// other line.
    /// </summary>
    private List<LineFood> FoodsInMedium(string canonicalName, string? rawText)
    {
        if (IsKnownWhole(canonicalName))
        {
            return [];
        }

        var name = FoodInMedium.WithoutJoinedStates(canonicalName);
        var joined = JoinedFoods.Parts(name);
        var parts = joined.Count == 0 ? [name] : joined;
        var split = parts.Select(FoodAndMedium).ToList();
        var isKeptMeat = parts.Any(p => KeptMeat(p) is not null);
        if (split.All(f => f.Count == 0) && !isKeptMeat && !Enumerable.Range(1, parts.Count - 1).Any(i => HasOwnPackInList(parts, i)))
        {
            return [];
        }

        // A part that is one food ("Wurst im Glas") is listed too, or its note would be read for the
        // next food. Behind "ohne" or "für" the "und" joins what is left out or the purpose, except for a food with its
        // own pack ("Nudeln ohne Ei und Wurst in der Dose"): one shown too much is the safer mistake.
        var foods = new List<FoodPart>();
        for (var i = 0; i < parts.Count; i++)
        {
            foods.AddRange(split[i]);
            if (split[i].Count == 0 && (HasOwnPack(parts[i]) || !IsInList(parts, i)))
            {
                foods.Add(new(parts[i], parts[i]));
            }
        }

        // FoodNotes gives up when the line writes a word of the name differently ("Rindfleisch, mariniert"), and this
        // note must not get lost with the rest.
        var said = FoodInMedium.SaidOfTheFood(canonicalName) + TraitMatcher.OwnMarinadeIn(rawText);
        var read = foods.Zip(FoodNotes.Of(canonicalName, rawText, [.. foods.Select(f => f.Written)]), (f, note) => new LineFood(f.Name, f.Name + said + note));

        // "Linsen (vegan) bzw. Rindfleisch im Glas" is one name to the meat rule, whatever joins the two.
        // The note still ends the first food, so what follows it is read without it.
        return isKeptMeat && !IsOneMeatWithNote(FoodNotes.Sections(canonicalName, rawText))
            ? [.. read, .. FoodNotes.Sections(canonicalName, rawText).Select(s => new LineFood(s.Name, s.Name + said + s.Note))]
            : [.. read];
    }

    [GeneratedRegex(@"\s(?:ohne|für|zum|zur)\s", RegexOptions.CultureInvariant)]
    private static partial Regex OpensAList();

    private static bool IsInList(IReadOnlyList<string> parts, int index) => parts.Take(index).Any(p => OpensAList().IsMatch(p));

    private static bool HasOwnPack(string part) => FoodInMedium.NamesMedium(part) || FoodInMedium.NamesPackBehind(part);

    /// <summary>"Nudeln ohne Ei und Sellerie im Glas" may mean celery next to the noodles; one shown too much is the safer mistake.</summary>
    private static bool HasOwnPackInList(IReadOnlyList<string> parts, int index) => IsInList(parts, index) && HasOwnPack(parts[index]);

    /// <summary>
    /// "gehacktes (mageres) Rindfleisch", "Wurst (mit Käse) geräuchert": the note cuts the name of one meat, not two
    /// foods. Only a single word next to how it is kept is surely one: "eingelegte (vegan) Milch + mariniertes Poulet" is not.
    /// </summary>
    private static bool IsOneMeatWithNote(IReadOnlyList<(string Name, string Note)> sections) =>
        sections.Where(s => !SighiProfileRepository.SaysOnlyHowMeatIsKept(s.Name)).ToList() is [var meat]
            && !meat.Name.Contains(' ', StringComparison.Ordinal);

    /// <summary>
    /// The traits of the whole line and of every food in it that lies in something. Entries that
    /// hold for a bare name only ("Köhler", "Gemüse") do not see such a food from the whole line,
    /// but the food counts as checked by them (<see cref="SingleGap"/>). Each food is read by its own
    /// name, so "vegan" in front of the sauce does not clear the schnitzel, together with what the
    /// line says of it (<see cref="FoodNotes"/>).
    /// </summary>
    private TraitMatch WithFoodsInMedium(TraitMatch whole, List<LineFood> foods)
    {
        foreach (var food in foods.Select(f => traits.Match(f.Name, f.Text)))
        {
            var contains = whole.Contains | food.Contains;
            var (all, may) = PollenKinds.Normalize(TreeNutKinds.Normalize(
                contains, (whole.MayContain | food.MayContain) & ~contains));
            whole = whole with
            {
                Contains = all,
                MayContain = may,
                Entries = [.. whole.Entries.Union(food.Entries)],
                EntriesInLine = [.. whole.EntriesInLine.Union(food.EntriesInLine)],
            };
        }

        return whole;
    }

    /// <summary>
    /// "Oliven mit Sardellen", "Oliven, gefüllt mit Sardellen", "Oliven und Räucherlachs": no food lies in the other, but a swap for
    /// one still leaves the other in the dish. None when the lists know the whole name.
    /// </summary>
    private List<LineFood> FoodsSideBySide(string name)
    {
        if (IsKnownWhole(name))
        {
            return [];
        }

        var foods = new List<LineFood>();
        foreach (var part in JoinedFoods.Parts(name) is { Count: > 0 } parts ? parts : [name])
        {
            var places = SplitAtItsWords(part).ToList();
            var stateAtTheEnd = places.Count > 1 ? PreparationWords.Split(places[^1].Name).Words : [];
            foreach (var place in places)
            {
                // "rindfleisch und getrocknet mit reis": the part says what was done to the food in front of it.
                if (foods is [.., var before] && PreparationWords.Split(place.Name) is { Food.Length: 0, Words: { Count: > 0 } said })
                {
                    foods[^1] = before with { Readings = [.. before.Readings.Union(Prepared(before.Name, said))] };
                    continue;
                }

                IReadOnlyList<string> state = place == places[^1] ? [] : stateAtTheEnd;
                foods.Add(new(place.Name, place.Name)
                {
                    Readings = [.. ChoicesOf(place.Name)
                        .Select(choice => SaltedFish.AsReadIn(choice, name, IsFish))
                        .SelectMany(choice => WithItsPreparation(choice).Union(WithStateBehind(choice, state)))],
                });
            }
        }

        return foods;
    }

    /// <summary>
    /// "Tomaten mit Buchweizen in Öl": what lies in the oil is two foods side by side, and a swap for one leaves the
    /// other in the dish. The cut of a food ("in Streifen vom Rind") brings nothing of its own.
    /// </summary>
    private List<LineFood> SplitFurther(List<LineFood> foods) =>
        [.. foods.Where(f => !FoodInMedium.IsCutOfTheFood(f.Name))
            .SelectMany(f => FoodsSideBySide(f.Name) is { Count: > 1 } several ? several : [f])];

    private IEnumerable<string> ReadingsOf(LineFood food) =>
        (food.Readings.Count > 0 ? food.Readings : WithItsPreparation(food.Name)).Prepend(food.Name).Distinct();

    /// <summary>
    /// Whether a food brings histamine of its own, read like in the rating (<see cref="FoodsAtMit"/>): "tomaten gehackt"
    /// is no name the lists know, so by that name alone it would count as well tolerated. A food nobody rated does not
    /// count here, its line has a gap whatever is swapped.
    /// </summary>
    private bool BringsHistamine(LineFood food) =>
        ReadingsOf(food).Any(name => SingleProfile(name, name == food.Name ? food.Text : name)
            is { Histamine.Class: not ToleranceClass.WellTolerated });

    // The filling verb goes with the "mit": "oliven gefüllt" is no name the lists know, so its olives would count as harmless.
    [GeneratedRegex(@"(?:^|[\s,(]+)(?:mit|(?:gefüllt|belegt|umwickelt|gespickt)(?:e[mnrs]?)?)(?=[\s,)]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SideBySide();

    /// <summary>
    /// A swap of one food does not settle what another food of the line brings: without the salami
    /// the wine of "Salami in Rotwein" is still there. Null when nothing is left that it settles.
    /// <paramref name="keepLactose"/>: of dairy foods side by side ("Butter und Sahne") each has its lactose-free
    /// product, so the one named stands for both.
    /// </summary>
    private Substitution? SettlingOnlyItsFood(Substitution swap, List<LineFood> foods, Func<string, bool> isItsFood, bool keepLactose = false)
    {
        if (swap.Fixes is not { } fixes)
        {
            return swap;
        }

        var beside = foods.FindAll(f => !ReadingsOf(f).Any(isItsFood) && !FoodInMedium.IsCutOfTheFood(f.Name));
        var others = beside.Select(f => SingleProfile(f.Name, f.Text)?.ToLoad()).OfType<IngredientLoad>().ToList();
        var left = fixes with
        {
            Histamine = fixes.Histamine && !beside.Exists(BringsHistamine),
            Lactose = fixes.Lactose && (keepLactose || others.All(o => o.Lactose == LactoseLoad.None)),
            Traits = others.Aggregate(fixes.Traits, (t, o) => t & ~(o.Contains | o.MayContain)),
        };
        return left == fixes || left.Histamine || left.Lactose || left.Traits != FoodTraits.None ? swap with { Fixes = left } : null;
    }

    /// <summary>
    /// The same for histamine alone: "Tomaten mit Buchweizen" keeps its tomatoes when the buckwheat is swapped. The
    /// traits of foods side by side are settled where the swap is built.
    /// </summary>
    private Substitution? LeavingOtherHistamine(Substitution swap, List<LineFood> foods, Func<string, bool> isItsFood)
    {
        var settlesTheLine = swap.Fixes is not { Histamine: true }
            || foods.TrueForAll(f => ReadingsOf(f).Any(isItsFood) || !BringsHistamine(f));
        return settlesTheLine ? swap : swap.Fixes switch
        {
            { Lactose: false, Traits: FoodTraits.None } => null,
            var fixes => swap with { Fixes = fixes! with { Histamine = false } },
        };
    }

    private bool IsKnownWhole(string canonicalName) =>
        neutral.Contains(canonicalName)
            || sighi.HistamineOf(canonicalName) is not null
            || sighi.HistamineOfAlias(canonicalName) is not null;

    /// <summary>
    /// The food whose curated swaps fit the line: "Ananas in Wasser" takes the pineapple's. A
    /// medium with a load of its own ("in Rotwein", "in Butter") stays in the pan after the swap,
    /// so such a line keeps its whole name and gets no swap that claims to settle it.
    /// </summary>
    private string FoodToSwap(string canonicalName) =>
        JoinedFoods.Parts(canonicalName).Count == 0
            && Joined(canonicalName) is { Count: > 0 } parts
            && parts.Skip(1).All(IsHarmless)
                ? parts[0]
                : canonicalName;

    private bool IsHarmless(string medium) =>
        SingleGap(medium, medium, medium) == KnowledgeGap.None
            && SingleProfile(medium, medium)?.ToLoad() is null
                or { Histamine: ToleranceClass.WellTolerated, Lactose: LactoseLoad.None };
}
