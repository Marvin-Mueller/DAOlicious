using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>
/// Names of diets and food traits (allergens, wheat, rye, single nuts, pine nuts, pollen kinds, pork, alcohol, fructose, sorbitol, FODMAP groups, salicylates, nickel, legumes and single pulses, nightshades) from the person's view, and the
/// order in which they are offered (ADR 0007). The one place for these labels: settings,
/// guest sheet and the reasons under "Why?" all use it, in sentence form (<see cref="TraitWord"/>)
/// or as a standalone name (<see cref="TraitName"/>).
/// </summary>
public static class TraitText
{
    /// <summary>Diets in the order of the segmented control.</summary>
    public static readonly Diet[] Diets = [Diet.Omnivore, Diet.Pescetarian, Diet.Vegetarian, Diet.Vegan];

    /// <summary>The most frequent allergies and intolerances, offered first.</summary>
    public static readonly FoodTraits[] Common =
        [
            FoodTraits.Gluten, FoodTraits.Milk, FoodTraits.Egg, FoodTraits.TreeNuts, FoodTraits.Peanut, FoodTraits.Soy,
        ];

    /// <summary>Traits with a published threshold per serving: "small amounts are fine" (ADR 0028).</summary>
    public static readonly FoodTraits[] Dosable = [FoodTraits.Fructose, FoodTraits.Sorbitol, FoodTraits.Fructans];

    /// <summary>
    /// The eight single tree nuts: members of the family <see cref="FoodTraits.TreeNuts"/>,
    /// for people who react to some nuts only. "Nuts" still covers them all.
    /// </summary>
    public static readonly FoodTraits[] SingleNuts =
    [
        FoodTraits.Almond, FoodTraits.Hazelnut, FoodTraits.Walnut, FoodTraits.Cashew,
        FoodTraits.Pistachio, FoodTraits.Pecan, FoodTraits.BrazilNut, FoodTraits.Macadamia,
    ];

    /// <summary>
    /// The single legumes: members of the family <see cref="FoodTraits.Legumes"/>, for people who
    /// react to some pulses only. "Legumes" still covers them all, soy, peanut and lupin too.
    /// </summary>
    public static readonly FoodTraits[] SingleLegumes =
        [FoodTraits.Pea, FoodTraits.Lentil, FoodTraits.Chickpea, FoodTraits.Bean, FoodTraits.Fenugreek];

    /// <summary>
    /// The pollen kinds (ADR 0071): members of the family <see cref="FoodTraits.PollenFoods"/>,
    /// for people who know which pollen they react to. "Pollen allergy" still covers them all.
    /// </summary>
    public static readonly FoodTraits[] PollenKindsInOrder =
        [FoodTraits.BirchPollenFoods, FoodTraits.GrassPollenFoods, FoodTraits.MugwortPollenFoods, FoodTraits.RagweedPollenFoods];

    /// <summary>Traits with a "cooked is fine" switch (ADR 0071): the pollen parent and its kinds.</summary>
    public static readonly FoodTraits[] HeatLabile = [FoodTraits.PollenFoods, .. PollenKindsInOrder];

    /// <summary>
    /// The catalogue of the picker (ADR 0029): every selectable trait in exactly one group, in
    /// display order. Members of a family (<see cref="Members"/>) follow their parent and are not
    /// listed here. New traits get one entry here; no page keeps its own list.
    /// </summary>
    public static readonly TraitGroup[] Groups =
    [
        new(new TextRef("People.Allergies.Group.Allergens"),
        [
            FoodTraits.Gluten, FoodTraits.Milk, FoodTraits.Egg, FoodTraits.TreeNuts, FoodTraits.Peanut, FoodTraits.Soy,
            FoodTraits.Fish, FoodTraits.Crustaceans, FoodTraits.Molluscs, FoodTraits.Sesame, FoodTraits.Celery,
            FoodTraits.Mustard, FoodTraits.Lupin, FoodTraits.Sulphites,
        ]),
        new(new TextRef("People.Allergies.Group.Sugars"),
        [FoodTraits.Fructose, FoodTraits.Sorbitol, FoodTraits.Fructans, FoodTraits.Gos, FoodTraits.Mannitol]),
        new(new TextRef("People.Allergies.Group.Plants"), [FoodTraits.Legumes, FoodTraits.Nightshades]),
        new(new TextRef("People.Allergies.Group.Other"), [FoodTraits.PollenFoods, FoodTraits.LtpFoods, FoodTraits.LatexFruits, FoodTraits.Wheat, FoodTraits.Rye, FoodTraits.PineNuts, FoodTraits.Buckwheat, FoodTraits.MammalMeat, FoodTraits.Pork, FoodTraits.Alcohol, FoodTraits.Salicylates, FoodTraits.Nickel]),
    ];

    /// <summary>
    /// Traits a product label can name under "may contain" (ADR 0032 item 6): the EU allergens,
    /// the single nuts, legumes (which cover soy, peanut and lupin) and the single pulses, and wheat, rye, buckwheat and pine
    /// nuts, which labels name by their own word. Each offers "traces too".
    /// </summary>
    public static readonly FoodTraits[] Traceable =
        [.. Groups[0].Traits.SelectMany(t => t == FoodTraits.TreeNuts ? [t, .. SingleNuts] : new[] { t }), FoodTraits.Legumes, .. SingleLegumes, FoodTraits.Wheat, FoodTraits.Rye, FoodTraits.Buckwheat, FoodTraits.PineNuts];

    /// <summary>
    /// A caution shown right under a trait's chip block wherever the trait appears in the picker
    /// (chosen, common or its group), so it is seen when the trait is offered and once it is chosen.
    /// Traits may share one caution; a chip block then shows it once (<see cref="HintsFor"/>).
    /// </summary>
    public static TextRef? Hint(FoodTraits trait) => Hints.GetValueOrDefault(trait);

    /// <summary>
    /// The cautions of a chip block in order, each once, with the traits of the block that carry
    /// it (the note hides only when none of their chips is left after a search).
    /// </summary>
    public static IReadOnlyList<(TextRef Hint, FoodTraits[] Traits)> HintsFor(IEnumerable<FoodTraits> traits) =>
        [.. traits.Where(Hints.ContainsKey).GroupBy(t => Hints[t].Key).Select(g => (Hints[g.First()], g.ToArray()))];

    private static readonly Dictionary<FoodTraits, TextRef> Hints = new()
    {
        [FoodTraits.Nickel] = new TextRef("People.Allergies.Nickel.Hint"),
        [FoodTraits.PineNuts] = new TextRef("People.Allergies.PineNuts.Hint"),

        // Wheat allergy is not coeliac disease: say which one the chip is for, and that gluten-free
        // products can still hold gluten-free wheat starch.
        [FoodTraits.Wheat] = new TextRef("People.Allergies.Wheat.Hint"),

        // Rye alone leaves wheat, spelt and barley open, and bread needs a look at the label.
        [FoodTraits.Rye] = new TextRef("People.Allergies.Rye.Hint"),
        [FoodTraits.Buckwheat] = new TextRef("People.Allergies.Buckwheat.Hint"),
        [FoodTraits.MammalMeat] = new TextRef("People.Allergies.MammalMeat.Hint"),

        // What the pollen traits are for, and that cooked food counts for now. On the parent only:
        // its kinds sit right below it, so a second copy under them would repeat it.
        [FoodTraits.PollenFoods] = new TextRef("People.Allergies.Pollen.Hint"),

        // Which foods the chip stands for, that nuts are among them, and that cooking does not help.
        [FoodTraits.LtpFoods] = new TextRef("People.Allergies.LtpFoods.Hint"),

        // Which four foods the chip stands for, and that others of the syndrome are not marked.
        [FoodTraits.LatexFruits] = new TextRef("People.Allergies.LatexFruits.Hint"),

        // Salicylate tables disagree far more than the SIGHI list; say so once, where the trait is chosen.
        [FoodTraits.Salicylates] = new TextRef("People.Allergies.Salicylates.Hint"),

        // Published FODMAP tables disagree on fructans, GOS and polyols and vary with variety and
        // ripeness: one shared note for the four, said once per chip block (idea from #393).
        [FoodTraits.Fructans] = new TextRef("People.Allergies.Fodmap.Hint"),
        [FoodTraits.Gos] = new TextRef("People.Allergies.Fodmap.Hint"),
        [FoodTraits.Sorbitol] = new TextRef("People.Allergies.Fodmap.Hint"),
        [FoodTraits.Mannitol] = new TextRef("People.Allergies.Fodmap.Hint"),

        // Most people with a pine-nut allergy tick the common "nuts" chip and never open "All".
        [FoodTraits.TreeNuts] = new TextRef("People.Allergies.TreeNuts.Hint"),
    };

    /// <summary>The families: parent, members and the line above them ("pick only some").</summary>
    private static readonly Dictionary<FoodTraits, (FoodTraits[] Members, TextRef Hint)> Families = new()
    {
        [FoodTraits.TreeNuts] = (SingleNuts, new TextRef("People.Allergies.SingleNuts")),
        [FoodTraits.Legumes] = (SingleLegumes, new TextRef("People.Allergies.SingleLegumes")),
        [FoodTraits.PollenFoods] = (PollenKindsInOrder, new TextRef("People.Allergies.PollenKinds")),
    };

    /// <summary>Members of a family parent, shown indented under it (empty for any other trait).</summary>
    public static IReadOnlyList<FoodTraits> Members(FoodTraits parent) =>
        Families.TryGetValue(parent, out var family) ? family.Members : [];

    /// <summary>The line above the members of a family parent; null for any other trait.</summary>
    public static TextRef? MembersHint(FoodTraits parent) =>
        Families.TryGetValue(parent, out var family) ? family.Hint : null;

    /// <summary>Every trait a person can tick, in catalogue order (parents before their members).</summary>
    public static readonly FoodTraits[] Choices =
        [.. Groups.SelectMany(g => g.Traits).SelectMany(t => (FoodTraits[])[t, .. Members(t)])];

    /// <summary>Every trait in display order (incl. those only reachable via a diet).</summary>
    private static readonly FoodTraits[] DisplayOrder =
        [.. Choices, FoodTraits.Meat, FoodTraits.Insects, FoodTraits.Honey, FoodTraits.AnimalRennet];

    /// <summary>Selectable traits a person can tick individually.</summary>
    public static FoodTraits Selectable => Choices.Aggregate(FoodTraits.None, (all, t) => all | t);

    /// <summary>Label of a diet.</summary>
    public static string DietName(this Texts t, Diet diet)
    {
        ArgumentNullException.ThrowIfNull(t);
        return diet switch
        {
            Diet.Pescetarian => t["Diet.Pescetarian"],
            Diet.Vegetarian => t["Diet.Vegetarian"],
            Diet.Vegan => t["Diet.Vegan"],
            Diet.Omnivore => t["Diet.Omnivore"],
            _ => t["Diet.Omnivore"],
        };
    }

    /// <summary>
    /// Name of a single trait in sentence form, as it reads inside a reason ("contains egg").
    /// Use <see cref="TraitName"/> for a standalone label (chips, lists).
    /// </summary>
    public static string TraitWord(this Texts t, FoodTraits trait)
    {
        ArgumentNullException.ThrowIfNull(t);
        return trait switch
        {
            FoodTraits.Gluten => t["Trait.Gluten"],
            FoodTraits.Crustaceans => t["Trait.Crustaceans"],
            FoodTraits.Egg => t["Trait.Egg"],
            FoodTraits.Fish => t["Trait.Fish"],
            FoodTraits.Peanut => t["Trait.Peanut"],
            FoodTraits.Soy => t["Trait.Soy"],
            FoodTraits.Milk => t["Trait.Milk"],
            FoodTraits.TreeNuts => t["Trait.TreeNuts"],
            FoodTraits.Almond => t["Trait.Almond"],
            FoodTraits.Hazelnut => t["Trait.Hazelnut"],
            FoodTraits.Walnut => t["Trait.Walnut"],
            FoodTraits.Cashew => t["Trait.Cashew"],
            FoodTraits.Pecan => t["Trait.Pecan"],
            FoodTraits.BrazilNut => t["Trait.BrazilNut"],
            FoodTraits.Pistachio => t["Trait.Pistachio"],
            FoodTraits.Macadamia => t["Trait.Macadamia"],
            FoodTraits.Celery => t["Trait.Celery"],
            FoodTraits.Mustard => t["Trait.Mustard"],
            FoodTraits.Sesame => t["Trait.Sesame"],
            FoodTraits.Sulphites => t["Trait.Sulphites"],
            FoodTraits.Lupin => t["Trait.Lupin"],
            FoodTraits.Molluscs => t["Trait.Molluscs"],
            FoodTraits.Meat => t["Trait.Meat"],
            FoodTraits.Pork => t["Trait.Pork"],
            FoodTraits.MammalMeat => t["Trait.MammalMeat"],
            FoodTraits.Honey => t["Trait.Honey"],
            FoodTraits.AnimalRennet => t["Trait.AnimalRennet"],
            FoodTraits.Insects => t["Trait.Insects"],
            FoodTraits.Alcohol => t["Trait.Alcohol"],
            FoodTraits.Fructose => t["Trait.Fructose"],
            FoodTraits.Sorbitol => t["Trait.Sorbitol"],
            FoodTraits.Fructans => t["Trait.Fructans"],
            FoodTraits.Gos => t["Trait.Gos"],
            FoodTraits.Mannitol => t["Trait.Mannitol"],
            FoodTraits.Nickel => t["Trait.Nickel"],
            FoodTraits.Salicylates => t["Trait.Salicylates"],
            FoodTraits.Legumes => t["Trait.Legumes"],
            FoodTraits.Pea => t["Trait.Pea"],
            FoodTraits.Lentil => t["Trait.Lentil"],
            FoodTraits.Chickpea => t["Trait.Chickpea"],
            FoodTraits.Bean => t["Trait.Bean"],
            FoodTraits.Fenugreek => t["Trait.Fenugreek"],
            FoodTraits.Nightshades => t["Trait.Nightshades"],
            FoodTraits.PineNuts => t["Trait.PineNuts"],
            FoodTraits.Wheat => t["Trait.Wheat"],
            FoodTraits.Rye => t["Trait.Rye"],
            FoodTraits.Buckwheat => t["Trait.Buckwheat"],
            FoodTraits.PollenFoods => t["Trait.PollenFoods"],
            FoodTraits.BirchPollenFoods => t["Trait.BirchPollenFoods"],
            FoodTraits.GrassPollenFoods => t["Trait.GrassPollenFoods"],
            FoodTraits.MugwortPollenFoods => t["Trait.MugwortPollenFoods"],
            FoodTraits.RagweedPollenFoods => t["Trait.RagweedPollenFoods"],
            FoodTraits.LatexFruits => t["Trait.LatexFruits"],
            FoodTraits.LtpFoods => t["Trait.LtpFoods"],
            FoodTraits.None => "",
            _ => trait.ToString(),
        };
    }

    /// <summary>
    /// Label of a single trait as a standalone name (chips, lists): the sentence form from
    /// <see cref="TraitWord"/> with the first letter in upper case for the reader's
    /// culture ("egg" becomes "Egg"; German nouns stay as they are).
    /// </summary>
    public static string TraitName(this Texts t, FoodTraits trait)
    {
        ArgumentNullException.ThrowIfNull(t);
        // A pollen trait reads "contains birch pollen cross-allergens" in a reason, but its chip
        // names the pollen the person knows from the allergy test; the latex trait does the same.
        var name = ChipNames.TryGetValue(trait, out var chip) ? t.Text(chip) : t.TraitWord(trait);
        return name.Length == 0
            ? name
            : string.Concat(name[..1].ToUpper(t.Language.Culture), name.AsSpan(1));
    }

    /// <summary>Chip names of the cross-reaction traits (see <see cref="TraitName"/>).</summary>
    private static readonly Dictionary<FoodTraits, TextRef> ChipNames = new()
    {
        [FoodTraits.PollenFoods] = new TextRef("Trait.PollenFoods.Name"),
        [FoodTraits.BirchPollenFoods] = new TextRef("Trait.BirchPollenFoods.Name"),
        [FoodTraits.GrassPollenFoods] = new TextRef("Trait.GrassPollenFoods.Name"),
        [FoodTraits.MugwortPollenFoods] = new TextRef("Trait.MugwortPollenFoods.Name"),
        [FoodTraits.RagweedPollenFoods] = new TextRef("Trait.RagweedPollenFoods.Name"),
        [FoodTraits.LatexFruits] = new TextRef("Trait.LatexFruits.Name"),
        [FoodTraits.LtpFoods] = new TextRef("Trait.LtpFoods.Name"),
    };

    /// <summary>Several traits as one list in display order ("Gluten, Ei").</summary>
    public static string TraitNames(this Texts t, FoodTraits traits) =>
        string.Join(", ", DisplayOrder.Where(d => traits.HasFlag(d)).Select(t.TraitName));
}

/// <summary>One heading of the allergy picker with its traits (<see cref="TraitText.Groups"/>).</summary>
/// <param name="Title">Heading of the group.</param>
/// <param name="Traits">Traits in display order; family members are not listed.</param>
public sealed record TraitGroup(TextRef Title, IReadOnlyList<FoodTraits> Traits);
