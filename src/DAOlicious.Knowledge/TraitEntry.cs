using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>How a key must sit in a word of the ingredient text.</summary>
public enum TraitMatchMode
{
    /// <summary>The whole word (or several words for keys with spaces).</summary>
    Word = 0,

    /// <summary>Start of a word ("eier" in "Eiernudeln").</summary>
    Prefix = 1,

    /// <summary>End of a longer compound word ("hack" in "Rinderhack", not "Hack" alone).</summary>
    Suffix = 2,

    /// <summary>Anywhere inside a word ("weizen" in "Weizenmehl").</summary>
    Part = 3,

    /// <summary>
    /// The canonical name, alone or after describing words only ("wild" and "frisches wild" for
    /// game): for words that mean something else inside a longer line ("Brombeeren, wild").
    /// Each key that may follow an adjective needs its endings in TraitMatcher.Names.cs.
    /// </summary>
    Name = 4,

    /// <summary>
    /// The whole word, also in the plural or followed only by names of cuts ("stör" in "Störe" and
    /// "Störrückenfilet", not in "Störung"): for short animal names that hide in other words.
    /// </summary>
    Cuts = 5,

    /// <summary>
    /// Only right before the name of a cut, joined or as a word of its own ("köhler" in "Köhlerfilet" and
    /// "Köhler Rückenfilet"): for animal names that alone mean something else. Wins over an entry for the
    /// same word alone ("Brosmen" are breadcrumbs, "Brosmen Filet" is a fish).
    /// </summary>
    BeforeCut = 6,
}

/// <summary>
/// What a word with gluten stands for next to a bake or a coating. Default is a food of its own, so an
/// entry nobody marked keeps its gluten when only the dough or the breading is swapped.
/// </summary>
[Flags]
public enum GrainRole
{
    /// <summary>A food with its own gluten: seitan, pasta, couscous, another bake.</summary>
    None = 0,

    /// <summary>The dough a bake is made of ("Mürbeteig", "Biskuit").</summary>
    Dough = 1,

    /// <summary>A breading, or a food whose gluten is its breading ("Cordon bleu").</summary>
    Breading = 2,

    /// <summary>Flour and crumbs, in a dough as well as in a breading.</summary>
    Flour = Dough | Breading,

    /// <summary>A grain mostly cooked whole ("Grünkern", "Gerste"): a food of its own unless the word goes on with flour.</summary>
    Whole = 4,

    /// <summary>A grain mostly baked as flour: the dough in "Dinkelkuchen", but a food of its own in "Strudel mit Dinkel" (TraitMatcher.Grains.cs).</summary>
    Cereal = Dough | Whole,

    /// <summary>Not in the line at all, only what its food is for ("Mehl für <b>Spätzle</b>"). Set by the matcher, never in traits.json.</summary>
    Purpose = 8,
}

/// <summary>A substitution attached to a trait entry: it resolves exactly <see cref="Fixes"/>.</summary>
public sealed record TraitAlternative(
    string ToDisplay,
    string? ToCanonical,
    CookingContext Context,
    SubstitutionQuality Quality,
    string Note,
    FoodTraits FixesTraits,
    bool FixesHistamine,
    bool FixesLactose,
    /// <summary>Amount of the substitute per amount of the original; null = 1:1.</summary>
    double? Ratio = null,
    /// <summary>true = only for a line that is not the defining part of the dish.</summary>
    bool NotWhenDefining = false,
    /// <summary>The substitute in its own unit for originals in given units; null = none.</summary>
    IReadOnlyList<UnitSwap>? Units = null)
{
    /// <summary>Pollen kinds of the other foods in the line, which the swap leaves there (<see cref="SubstitutionFixes.KeptPollen"/>).</summary>
    public FoodTraits KeptPollen { get; init; }
}

/// <summary>One curated entry of traits.json.</summary>
public sealed record TraitEntry(
    string Key,
    TraitMatchMode Mode,
    FoodTraits Contains,
    FoodTraits MayContain,
    LactoseLoad? Lactose,
    IReadOnlyList<TraitAlternative> Alternatives,
    /// <summary>true = names a non-pork animal species ("Rind", "Huhn"): cancels "may be pork or mammal meat".</summary>
    bool Species = false,
    /// <summary>true = a bare meat cut or dish ("Brust", "Steak"): a fish or plant protein right before it is no meat.</summary>
    bool Cut = false,
    /// <summary>true = a plant protein ("Tofu", "Seitan") that makes a following cut meat-free, like fish does.</summary>
    bool Protein = false,
    /// <summary>Pollen kinds whose cross-reaction cooking removes for this food (ADR 0071); the rest stays heat stable.</summary>
    FoodTraits HeatLabile = FoodTraits.None,
    /// <summary>Key of the main entry this word variant inherits its swaps from ("vollei" → "ei"), see <see cref="KnowledgeBase"/>.</summary>
    string? AlternativesOf = null,
    /// <summary>true = generic meat ("Hackfleisch") whose species the recipe title may settle, like a <see cref="Cut"/>.</summary>
    bool ByTitle = false,
    /// <summary>true = a sausage or a dish with ham in it: casing, fat or ham need not follow the species it names, so a species keeps its "may be pork", and its own pork names no species.</summary>
    bool Sausage = false,
    /// <summary>true = grain + head compound ("roggenbrot") that also holds with parts in between, see TraitMatcher.Bridges.cs.</summary>
    bool Bridges = false,
    /// <summary>true = a fruit that passes its swaps on to longer names of the fruit itself, see KnowledgeBase.Fruit.cs.</summary>
    bool Fruit = false,
    /// <summary>true = a finished bake, dish or its sauce or spice mix that may be the purpose of a line ("für den Kuchen"), see TraitMatcher.Bakes.cs.</summary>
    bool Bake = false,
    /// <summary>true = how the food is coated ("paniert", "nugget"), not what it is: an unknown food in the line stays a gap.</summary>
    bool Coating = false,
    /// <summary>Starts of words that rule the entry out right after its key ("Butternuss-<b>Keks</b>e"), folded; null = none.</summary>
    IReadOnlyList<string>? NotBefore = null,
    /// <summary>Starts of the only words the entry holds before when a hyphen joins them ("Butternuss-<b>Würfel</b>"), folded; null = any.</summary>
    IReadOnlyList<string>? HyphenBefore = null,
    /// <summary>true = a mixture nobody named ("Gemüse"): answers only for a recipe line that says nothing else, see KnowledgeBase.Gaps.cs.</summary>
    bool Mixture = false,
    /// <summary>true = the words of the key count only as one name ("Pulled-Pork-Sauce", not "Pulled Pork + Sauce"), see TraitMatcher.Together.cs.</summary>
    bool Together = false,
    /// <summary>true = only a part of the food its trait names: "ohne Kasein" does not exclude milk, whey may remain.</summary>
    bool Component = false,
    /// <summary>Which part of a bake or a breaded food the word names, see KnowledgeBase.GrainSwaps.cs.</summary>
    GrainRole Grain = GrainRole.None,
    /// <summary>Keys of the only foods the entry holds right behind ("<b>Käse</b>stange", not "Zimtstange"), folded; null = any. The word may go on after the key ("Käsestange<b>rl</b>").</summary>
    IReadOnlyList<string>? After = null,
    /// <summary>
    /// Letters right after the key that show it only spans two parts of a compound ("Brach<b>senf</b>ilet"),
    /// folded; null = none.
    /// </summary>
    IReadOnlyList<string>? SpansBefore = null,
    /// <summary>
    /// true = says nothing about allergens: only allergen-free.json or another entry answers for them, so
    /// "Hirse" is checked and "Hirsebällchen", which may hold egg, is not.
    /// </summary>
    bool AllergensOpen = false,
    /// <summary>true = what meat is made into ("Hack", "Würstchen", "Frikadelle"): right after a plant protein it is no meat, see TraitMatcher.PlantMeats.cs.</summary>
    bool MeatForm = false,
    /// <summary>true = a brand that only sells meat substitutes ("Quorn"): no meat word right after it is meat, a species neither.</summary>
    bool MeatFree = false,
    /// <summary>true = a meat substitute of no named plant ("Fleischersatz"): a plant in the line leaves only the binders open, see TraitMatcher.PlantSubstitutes.cs.</summary>
    bool Substitute = false,
    /// <summary>true = a product named after a dish: "Köttbullar-Sauce" holds no meatballs, "Köttbullar-Sauce-Auflauf" does, see TraitMatcher.DishProducts.cs.</summary>
    bool EndsName = false,
    /// <summary>
    /// true = a name from another language ("Salmon"): the lists do not know the dishes and coatings of that language
    /// ("Salmon pie"), so it answers for allergens only in a line that says nothing else, see KnowledgeBase.Gaps.cs.
    /// </summary>
    bool Foreign = false,
    /// <summary>true = holds only when nothing but a note on the food follows its key in the line, see TraitMatcher.EndsLine.cs.</summary>
    bool EndsLine = false,
    /// <summary>true = made of the fruit it names ("Konfitüre"): a listed other food in front of it settles what the fruit may be, see TraitMatcher.UnnamedFruit.cs.</summary>
    bool OneFruit = false,
    /// <summary>What the food may hold when it is labelled gluten-free (wheat starch, chicory fibre), see TraitMatcher.OwnFood.cs.</summary>
    FoodTraits MayGlutenFree = FoodTraits.None)
{
    /// <summary>true = a meat word that names a plant or fish product in this line ("Tofu-<b>Hack</b>", "Lachs<b>steak</b>"). Set by the matcher, never in traits.json.</summary>
    public bool IsNoMeat { get; init; }

    /// <summary>What the bought marinade of this food may hold; none for a food without one. Set by the matcher (TraitMatcher.Marinades.cs), never in traits.json.</summary>
    public FoodTraits Marinade { get; init; }

    /// <summary>true = only says that there is fruit of no named kind in the food ("<b>Frucht</b>joghurt").</summary>
    public bool IsUnnamedFruit => AllergensOpen && Contains == FoodTraits.None && MayContain == FoodTraits.LtpFoods;

    /// <summary>true = says something about the food itself; a guard entry and a coating do not.</summary>
    public bool States =>
        !Coating && !AllergensOpen && (Contains != FoodTraits.None || MayContain != FoodTraits.None || Lactose is not null);
}
