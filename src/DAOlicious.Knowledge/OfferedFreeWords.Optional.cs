using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// The reading of "Reis (evtl. ohne Butter)" as "Reis, mit oder ohne Butter". What may be left out moves behind
/// everything the line says for certain, because a "mit oder ohne" leaves open which food the words next to it
/// speak of: "Nudeln, evtl. ohne Ei, glutenfrei" are gluten-free noodles, with or without egg.
/// </summary>
internal static partial class OfferedFreeWords
{
    private static string AsOptional(string text, string cutOff)
    {
        var optional = OptionalFoodsRegex().Matches(text).SelectMany(offer => OptionalIn(offer, text)).ToList();
        return optional.Count == 0 ? text : string.Join(", ", optional.Prepend(DropFrom(text, cutOff)));
    }

    /// <summary>
    /// A word right behind the offer speaks of the offered food as well: the cheese of "Nudeln (evtl. ohne Käse, vegan)"
    /// is a vegan one. One in front of it does not: in "Joghurt (laktosefrei, evtl. ohne Sahne)" the cream has its lactose.
    /// </summary>
    private static IEnumerable<string> OptionalIn(Match offer, string text)
    {
        // With a food in front, because a text of nothing but an offer stays as it is.
        var behind = NoteBehindRegex().Match(DropFrom("x" + text[(offer.Index + offer.Length)..])).Groups["free"].Value;
        return OhneRegex().Split(NotAddedRegex().Replace(offer.Groups["foods"].Value, string.Empty))
            .Select(food => LooseStartRegex().Replace(LooseEndRegex().Replace(food, string.Empty), string.Empty))
            .Where(food => food.Any(char.IsLetter))
            .Select(food => $"{AddingWords.OptionalMark} {food}{(behind.Length > 0 ? $", {behind}" : string.Empty)}");
    }

    /// <summary>One offer covers every "ohne" joined to it: "evtl. ohne Salz und ohne Butter".</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:" + Wished + "|(?:" + InFront + "|" + NotMeant + OfferGap + ")(?<foods>" + Without
        + @"(?:\s{0,3},\s{0,3}(?:" + CloseJoiner + @"\s{0,3})?" + Without + "){0,5})", Options)]
    private static partial Regex OptionalFoodsRegex();

    [GeneratedRegex(@"\Ax[\s,(]{0,5}(?:(?:und|aber|sowie)\s{1,3})?" + FreeWords + @"(?=\s{0,3}(?:[,;()]|\z))", Options)]
    private static partial Regex NoteBehindRegex();

    [GeneratedRegex(@"(?:(?<!\p{L})ohne|\s{0,3}(?:,|" + CloseJoiner + @")(?:\s{0,3}ohne)?)\s{0,3}(?<!\p{L})" + NotAdded + @"(?![\p{L}-])", Options)]
    private static partial Regex NotAddedRegex();

    [GeneratedRegex(@"(?<!\p{L})ohne(?!\p{L})", Options)]
    private static partial Regex OhneRegex();

    [GeneratedRegex(@"\A(?:[\s,]|" + CloseJoiner + "){1,5}", Options)]
    private static partial Regex LooseStartRegex();
}
