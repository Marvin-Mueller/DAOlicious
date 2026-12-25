using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Words behind a cut of meat that contradict its rating as the fresh cut of its animal: another animal
/// ("Hüftsteak (Schwein)") or what was made of the cut ("Schweinerücken (Kasseler)"). A food that only stands next to the
/// cut ("Rumpsteak oder Lamm", "Schweinefilet, Speck") is rated by itself and contradicts nothing.
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>"Hüftsteak (Schwein)", "Flank Steak, Lamm": the cut alone is rated as beef.</summary>
    private bool IsOfAnotherAnimal(string meat, HistamineProfile histamine, string line)
    {
        if (!SighiProfileRepository.IsBeefCut(OrganicApart(meat)))
        {
            return false;
        }

        var animals = WordsAround(line, meat).Where(w => !IsNextToTheMeat(w) && NamesAnotherAnimal(w)).ToList();

        // "Roastbeef, Lamm, Huhn" is a list of meats, unless one of them is rated worse and got lost in the name.
        return animals.Count > 0
            && !(animals.TrueForAll(w => !w.InBracket) && animals.DistinctBy(w => w.PartAt).Count() > 1
                && animals.TrueForAll(w => Lookup(w.Text, w.Text).Histamine is { } own && own.Class >= histamine.Class));
    }

    private bool NamesAnotherAnimal(WordAround word)
    {
        return !OnlyWild().IsMatch(word.Text)
            && !(word.Text.Equals("Strauß", StringComparison.OrdinalIgnoreCase) && Bunch().IsMatch(word.InFront))
            && (RareOrForeignAnimal().IsMatch(word.Text)
                || IsNotBeef(AnimalWord().Match(WithoutFleisch().Replace(word.Text, string.Empty)))
                || (word.InBracket && IsNotBeef(AnimalInFront().Match(word.Text)) && !MadeOfMeat().IsMatch(word.Text)
                    && traits.Match(word.Text).Contains.HasFlag(FoodTraits.Meat)));

        static bool IsNotBeef(Match animal)
        {
            return animal.Success && StemOf(animal.Groups["animal"].Value) != "rind";
        }
    }

    /// <summary>
    /// "Schweinerücken (Kasseler)", "Rinderschulter, z.B. Sauerbraten": such a product is rated worse than the fresh meat, or
    /// the lists do not know its histamine. The bacon of "Rindersteak (Räucherspeck)" is no product of the beef, but
    /// "Hüftsteak (Lachsschinken)" does not say beef and is pork.
    /// </summary>
    private bool IsBoughtKept(string meat, HistamineProfile histamine, string line)
    {
        var isPork = traits.Match(meat).Contains.HasFlag(FoodTraits.Pork);
        var isBeefCut = SighiProfileRepository.IsBeefCut(OrganicApart(meat));
        return WordsAround(line, meat).Any(w =>
            (w.InBracket || ForExample().IsMatch(w.InFront))
            && KeptProduct().IsMatch(w.Text)
            && !IsNextToTheMeat(w)
            && traits.Match(w.Text).Contains is var made && made.HasFlag(FoodTraits.Meat) && (isPork || !made.HasFlag(FoodTraits.Pork) || (isBeefCut && !Bacon().IsMatch(w.Text)))
            && (Lookup(w.Text, w.Text).Histamine is not { } own || own.Class < histamine.Class));
    }

    /// <summary>
    /// Whether the word is a food of its own ("oder Lamm", "mit Speck", "Zwiebeln, Huhn") or ruled out ("kein Schwein").
    /// In "Hüftsteak (Rind oder Schwein)" and "Schweinerücken (frisch oder Kasseler)" both are said of the cut.
    /// </summary>
    private static bool IsNextToTheMeat(WordAround word) =>
        word.BehindAnotherFood
        || NotInTheLine().IsMatch(word.InFront)
        || ComesWith().IsMatch(word.InFront)
        || (InsteadOrAsWell().Match(word.InFront) is { Success: true } joiner
            && (word.InBracket
                ? string.IsNullOrWhiteSpace(word.InFront[..joiner.Index])
                : !LineWord().Matches(word.InFront[..joiner.Index]).Any(w => AnimalWord().IsMatch(WithoutFleisch().Replace(w.Value, string.Empty)))));

    /// <summary>A word of the line and what its part (between commas and brackets) says between the meat and the word.</summary>
    private sealed record WordAround(string Text, int PartAt, string InFront, bool InBracket, bool BehindAnotherFood);

    private IEnumerable<WordAround> WordsAround(string line, string meat)
    {
        var name = meat.Split(' ')[^1];
        var start = line.LastIndexOf(name, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            yield break;
        }

        // What stands in front of the cut belongs to it, unless something joins the two ("Lamm oder Rumpsteak", "Lamm, Rumpsteak").
        foreach (Match word in LineWord().Matches(line[..start]))
        {
            yield return new(word.Value, 0, JoinedTo().IsMatch(line[(word.Index + word.Length)..start]) ? "oder " : string.Empty, false, false);
        }

        var behindAnotherFood = false;
        foreach (Match part in LinePart().Matches(line, start + name.Length))
        {
            var words = LineWord().Matches(part.Value);
            var inBracket = part.Index > 0 && line[part.Index - 1] is '(' or '[';
            foreach (Match word in words)
            {
                yield return new(word.Value, part.Index, part.Value[..word.Index], inBracket, behindAnotherFood);
            }

            behindAnotherFood |= !inBracket && !TellsHow().IsMatch(part.Value) && words.Any(w => KeptProduct().IsMatch(w.Value) || Named(w.Value) == MeatStates.Named.OtherFood);
        }
    }

    [GeneratedRegex(@"[^,;()\[\]]+", RegexOptions.CultureInvariant)]
    private static partial Regex LinePart();

    /// <summary>"in Butter gebraten", "mit Pfeffer": no food of its own.</summary>
    [GeneratedRegex(@"^\s*(?:mit|in|im|ohne|nach|für|zum|zur|auf|als|z\.\s?B|am\s+besten)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TellsHow();

    [GeneratedRegex(@"(?<!\p{L})(?:z\.\s?B\.|zum\s+Beispiel|beispielsweise|bspw\.?|am\s+(?:besten|liebsten)|vorzugsweise|idealerweise|bevorzugt|gerne?|etwa|also|hier|sprich|d\.\s?h\.)\s*(?:\p{L}+\s+)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ForExample();

    [GeneratedRegex(@"(?<!\p{L})(?:mit|samt|nebst|inkl\.?|inklusive|zu|in|im)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ComesWith();

    private const string FoodJoinerWords = @"(?<!\p{L})(?:oder|od\.|und|u\.|sowie|plus|bzw\.?|beziehungsweise|statt|alternativ|ersatzweise|wahlweise)(?!\p{L})|[+/&]";

    [GeneratedRegex(FoodJoinerWords, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InsteadOrAsWell();

    [GeneratedRegex($"[,;]|{FoodJoinerWords}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinedTo();

    [GeneratedRegex("speck|bacon", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Bacon();

    /// <summary>"1 Strauß Petersilie", "kleiner Strauß Thymian": a bunch of herbs, no ostrich.</summary>
    [GeneratedRegex(@"(?:\d|½|(?<!\p{L})(?:ein|kleiner|gro(?:ß|ss)er|halber))\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Bunch();

    [GeneratedRegex("""
        kass(?:e)?ler|rippli|sauerbraten|pastrami|bresaola|coppa|pancetta|guanciale|prosciutto|bacon|speck|schinken(?!braten|schnitzel|steak)
        |wurst|w(?:ü|ue)rst|salami|jerky|biltong|b(?:ü|ue)ndnerfleisch|trockenfleisch|d(?:ö|oe)rrfleisch|selch|r(?:ä|ae)ucher|rauch
        |p(?:ö|oe)kel|sur(?:braten|fleisch)|(?:corned|cured|smoked)-?beef
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex KeptProduct();

    /// <summary>"wilder Thymian" is no game.</summary>
    [GeneratedRegex("^wilde[mnrs]?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnlyWild();

    [GeneratedRegex("fleisch(?:es)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WithoutFleisch();

    /// <summary>"Schweinehüfte", "Lammkeule".</summary>
    [GeneratedRegex("^" + Animals, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnimalInFront();

    /// <summary>
    /// Animals the word lists have no entry for, breeds that mean pork, and English names. Apart from <see cref="Animals"/>,
    /// which also decides whether two words are the same food.
    /// </summary>
    [GeneratedRegex("""
        ^(?:strau(?:ß|ss)(?:en.*)?|(?:elch|rentier|k(?:ä|ae)nguru|springbock|kudu|antilope|oryx|g(?:ä|ae|e)mse|gams|steinbock|mufflon|gitzi|zebra|krokodil|kamel|esel|lama|alpaka
        |mangali(?:tz|c)a|duroc|ib(?:é|e)rico).*|kitz(?:fleisch|keule|r(?:ü|ue)cken)?|emu
        |pork|veal|lamb|mutton|venison|turkey|chicken|duck|goose|goat|rabbit|ostrich|kangaroo|boar|deer|elk|moose|reindeer|horse)$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex RareOrForeignAnimal();
}
