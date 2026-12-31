using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// The fish of a line that comes in a can, tin or jar when the line says it apart from the name ("1 Dose Forelle",
/// "Lachs (Büchse)", "Lachs in Öl, 1 Glas"). The parser reads the pack as the unit or leaves it out of the canonical
/// name, but the histamine list rates canned fish apart from fresh fish. Ingest only.
/// </summary>
internal static partial class CannedFish
{
    /// <summary>What a word of the line names.</summary>
    internal enum Named
    {
        /// <summary>No food: "abgetropft", "rosa".</summary>
        Nothing = 0,

        /// <summary>Fish or a food made of it.</summary>
        Fish = 1,

        /// <summary>A food without fish.</summary>
        OtherFood = 2,

        /// <summary>A piece of the food named next to it: "Filets".</summary>
        Cut = 3,
    }

    /// <summary>
    /// The fish of <paramref name="line"/> that lies in a can or jar, or null. A pack holds the food named behind it
    /// ("1 Dose Mais, Lachs" says nothing about the salmon), else the one in front.
    /// </summary>
    /// <param name="line">The recipe line.</param>
    /// <param name="named">What one word or a few ("Loup de Mer") name.</param>
    public static string? In(string? line, Func<string, Named> named)
    {
        if (string.IsNullOrEmpty(line) || !PackStem().IsMatch(line))
        {
            return null;
        }

        var tokens = WithFoodsOfSeveralWords([.. Token().Matches(WithoutSizes(line)).Select(m => m.Value)], named);
        return Enumerable.Range(0, tokens.Count).Where(i => !HasNegationInFront(tokens, i)).Select(i => tokens[i])
                .FirstOrDefault(t => PackInFront().Match(t) is { Length: > 0 } front && named(t[front.Length..]) == Named.Fish)
            ?? Enumerable.Range(0, tokens.Count)
                .Where(i => Pack().IsMatch(tokens[i]) && !IsNegated(tokens, i))
                .Select(i => FishOf(tokens, i, named))
                .FirstOrDefault(fish => fish is not null);
    }

    private static string? FishOf(List<string> tokens, int pack, Func<string, Named> named)
    {
        var isAllOfThem = tokens.Take(pack).Reverse().TakeWhile(t => !Stop().IsMatch(t)).Any(t => Each().IsMatch(t));
        if (isAllOfThem)
        {
            // "Mais und Forelle, je 1 Dose": the list stands in front, so one word behind the pack is no list of its own.
            return FoodBehind(tokens, pack + 1, named) is { } first && IsList(tokens[first..], named)
                ? FishOfTheList(tokens, first, named)
                : tokens.Find(t => IsWord(t) && named(t) == Named.Fish);
        }

        // "aus der Dose" is said of the food in front, "1 Dose" of the one behind.
        var isBehindItsFood = pack > 0 && tokens.Take(pack).Reverse().SkipWhile(t => Article().IsMatch(t)).FirstOrDefault() is { } before
            && Origin().IsMatch(before);
        if (!isBehindItsFood && FoodBehind(tokens, pack + 1, named) is { } food)
        {
            return named(tokens[food]) == Named.Fish ? tokens[food] : ChosenFish(tokens, food + 1, named);
        }

        var inFront = tokens.Take(pack).Index().Where(t => NamesFood(t.Item, named)).ToList();
        if (inFront.Count == 0)
        {
            // "1 Dose: Lachs", "1 Dose, ca. 150 g, Lachs"
            return tokens.Skip(pack + 1).FirstOrDefault(t => NamesFood(t, named)) is { } next && named(next) == Named.Fish
                ? next
                : null;
        }

        for (var i = inFront.Count - 1; i >= 0; i--)
        {
            var (at, word) = inFront[i];
            if (named(word) == Named.Fish)
            {
                return word;
            }

            // The oil of "Lachs in Öl (Dose)" lies in the can with the fish, and so does the corn of "Lachs mit Mais
            // (Dose)". Capers next to fish have a jar of their own.
            var since = i > 0 ? inFront[i - 1].Index + 1 : 0;
            var joint = tokens[since..at];
            if (!joint.Exists(t => Medium().IsMatch(t) || (Company().IsMatch(t) && !Jar().IsMatch(tokens[pack]))))
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>
    /// Where the food in the pack is named behind it, or null. A bracket without a food tells of the pack ("1 Dose (150 g,
    /// abgetropft) Lachs"), one with a fish of what is in it ("1 Dose Filets (Lachs)"). What the food lies in is not the
    /// food ("1 Dose in Öl eingelegte Forelle"), and neither is what the pack comes without ("1 Dose ohne Öl").
    /// </summary>
    private static int? FoodBehind(List<string> tokens, int from, Func<string, Named> named)
    {
        for (var i = from; i < tokens.Count; i++)
        {
            if (EndOfBracket(tokens, i) is { } end)
            {
                var inside = tokens.FindIndex(i, end - i, t => NamesFood(t, named));
                if (inside >= 0 && !TellsOnlyTheMedium(i + 1, end))
                {
                    return named(tokens[inside]) == Named.Fish ? inside : null;
                }

                i = end;
            }
            else if ((EndOfMedium(tokens, i, named) ?? EndOfWithout(tokens, from, i, named)) is { } described)
            {
                i = described;
            }
            else if (Stop().IsMatch(tokens[i]))
            {
                return null;
            }
            else if (NamesFood(tokens[i], named))
            {
                return i;
            }
        }

        return null;

        // "1 Dose (in Öl eingelegt) Forelle"
        bool TellsOnlyTheMedium(int start, int end)
        {
            return EndOfMedium(tokens, start, named) is not null && !tokens[start..end].Exists(t => named(t) == Named.Fish);
        }
    }

    /// <summary>
    /// The last word of "in Öl eingelegte", "mit Kräutern marinierter" or "in Olivenöl" at <paramref name="at"/>, or null.
    /// Without a word like "eingelegte" only a food directly behind the "in" is what the fish lies in: in "in Stücken
    /// Tomaten" it is the content. Fish is never what something lies in, and a word like "gehackte" right behind a comma
    /// or "und" belongs to the next food ("in Öl, gehackte Petersilie").
    /// </summary>
    private static int? EndOfMedium(List<string> tokens, int at, Func<string, Named> named)
    {
        var isIn = Medium().IsMatch(tokens[at]);
        if (!isIn && !Company().IsMatch(tokens[at]))
        {
            return null;
        }

        var noun = tokens.FindIndex(at + 1, t => IsWord(t) && (char.IsUpper(t[0]) || NamesFood(t, named)));
        if (noun < 0 || named(tokens[noun]) == Named.Fish || tokens[at..noun].Exists(t => t != tokens[at] && Stop().IsMatch(t)))
        {
            return null;
        }

        var expectsNoun = false;
        for (var i = noun + 1; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (Joiner().IsMatch(token))
            {
                expectsNoun = true;
            }
            else if (!IsWord(token) || Stop().IsMatch(token))
            {
                break;
            }
            else if (Kept().IsMatch(token))
            {
                if (!expectsNoun)
                {
                    return i;
                }
            }
            else if (char.IsUpper(token[0]) || NamesFood(token, named))
            {
                if (!expectsNoun || named(token) == Named.Fish)
                {
                    break;
                }

                expectsNoun = false;
            }
        }

        return isIn && NamesFood(tokens[noun], named) ? noun : null;
    }

    /// <summary>
    /// The last food of "ohne Zucker und Salz" or "aus Öl" at <paramref name="at"/>, or null. A noun between the pack and
    /// that word is the content, known or not: "1 Dose Püree aus Tomaten".
    /// </summary>
    private static int? EndOfWithout(List<string> tokens, int pack, int at, Func<string, Named> named)
    {
        if (!Without().IsMatch(tokens[at]) || tokens[pack..at].Exists(t => char.IsUpper(t[0])))
        {
            return null;
        }

        int? end = null;
        for (var i = at + 1; i < tokens.Count && NamesFood(tokens[i], named) && named(tokens[i]) != Named.Fish; i += 2)
        {
            end = i;
            if (i + 1 >= tokens.Count || tokens[i + 1] == "," || !Joiner().IsMatch(tokens[i + 1]))
            {
                break;
            }
        }

        return end;
    }

    /// <summary>"Mais und Karotten", also "rote und weiße Bohnen".</summary>
    private static bool IsList(List<string> tokens, Func<string, Named> named) =>
        tokens.Exists(t => Joiner().IsMatch(t)) || tokens.Count(t => NamesFood(t, named)) > 1;

    /// <summary>
    /// The first fish among the foods of a "je 1 Dose" that has no amount of its own and is not said to be fresh. The amount
    /// of another food says nothing about the fish behind it: "Mais, 2 EL Öl und Forelle".
    /// </summary>
    private static string? FishOfTheList(List<string> tokens, int from, Func<string, Named> named)
    {
        var depth = 0;
        var isOnItsOwn = false;
        for (var i = from; i < tokens.Count; i++)
        {
            depth += tokens[i] switch
            {
                "(" or "[" => 1,
                ")" or "]" => -1,
                _ => 0,
            };
            if (NamesFood(tokens[i], named))
            {
                if (named(tokens[i]) == Named.Fish && !isOnItsOwn)
                {
                    return tokens[i];
                }

                isOnItsOwn = false;
            }
            else if (depth == 0 && i > from && (OnItsOwn().IsMatch(tokens[i]) || IsNewNumber(i)))
            {
                isOnItsOwn = IsAmountOfAFood(tokens, i, named);
            }
        }

        return null;

        // The "5" of "1,5 kg" is no new amount.
        bool IsNewNumber(int i)
        {
            return char.IsDigit(tokens[i][0]) && Stop().IsMatch(tokens[i - 1]) && !char.IsDigit(tokens[i - 2][0]);
        }
    }

    /// <summary>"200 g Forelle", but not the size of the pack in front: "Mais, <b>285 g</b>, und Forelle".</summary>
    private static bool IsAmountOfAFood(List<string> tokens, int number, Func<string, Named> named)
    {
        for (var i = number + 1; i < tokens.Count; i++)
        {
            if (NamesFood(tokens[i], named))
            {
                return true;
            }

            if (EndOfBracket(tokens, i) is { } end && !tokens[i..end].Exists(t => NamesFood(t, named)))
            {
                i = end;
            }
            else if (tokens[i] == "." || Stop().IsMatch(tokens[i]))
            {
                // "1,5 kg", "1/2"
                if (!char.IsDigit(tokens[i - 1][0]) || i + 1 >= tokens.Count || !char.IsDigit(tokens[i + 1][0]))
                {
                    return false;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// The fish that may lie in the pack instead of the food in front ("1 Dose Mais oder Forelle"), or null when it has an
    /// amount of its own or is said to be fresh ("oder 200 g Forelle", "oder frische Forelle").
    /// </summary>
    private static string? ChosenFish(List<string> tokens, int from, Func<string, Named> named)
    {
        var isChoice = false;
        for (var i = from; i < tokens.Count; i++)
        {
            if (Or().IsMatch(tokens[i]))
            {
                isChoice = true;
            }
            else if (isChoice && (char.IsDigit(tokens[i][0]) || OnItsOwn().IsMatch(tokens[i])))
            {
                return null;
            }
            else if (NamesFood(tokens[i], named))
            {
                if (isChoice && named(tokens[i]) == Named.Fish)
                {
                    return tokens[i];
                }

                isChoice = false;
            }
            else if (EndOfBracket(tokens, i) is { } end && !tokens[i..end].Exists(t => NamesFood(t, named)))
            {
                i = end;
            }
            else if (Stop().IsMatch(tokens[i]) && !(tokens[i] == "(" && i + 1 < tokens.Count && Or().IsMatch(tokens[i + 1])))
            {
                return null;
            }
        }

        return null;
    }

    private static int? EndOfBracket(List<string> tokens, int at) =>
        tokens[at] is "(" or "[" && tokens.FindIndex(at, t => t is ")" or "]") is >= 0 and var end ? end : null;

    private static bool NamesFood(string token, Func<string, Named> named) =>
        IsWord(token) && named(token) is Named.Fish or Named.OtherFood;

    /// <summary>
    /// The tokens with "Loup de Mer" and "Rote Bete" as one: their single words name nothing, so the pack would look for
    /// its food elsewhere.
    /// </summary>
    private static List<string> WithFoodsOfSeveralWords(List<string> tokens, Func<string, Named> named)
    {
        var joined = new List<string>();
        for (var i = 0; i < tokens.Count; i++)
        {
            var words = Enumerable.Range(2, MostWordsOfAFood - 1).FirstOrDefault(n => IsFoodOf(i, n), 1);
            joined.Add(string.Join(' ', tokens.Skip(i).Take(words)));
            i += words - 1;
        }

        return joined;

        bool IsFoodOf(int start, int count)
        {
            return start + count <= tokens.Count && MayBePartOfAName(tokens[start]) && MayBePartOfAName(tokens[start + count - 1])
                && tokens.Skip(start).Take(count).All(t => IsWord(t) && !Stop().IsMatch(t) && !Pack().IsMatch(t) && named(t) == Named.Nothing)
                && NamesFood(string.Join(' ', tokens.Skip(start).Take(count)), named);
        }
    }

    private static bool MayBePartOfAName(string token) =>
        !Article().IsMatch(token) && !Origin().IsMatch(token) && !Each().IsMatch(token) && !Negation().IsMatch(token);

    /// <summary>
    /// "nicht aus der Dose", "keine Dose", "statt aus der Dose", "für die Dose", and the glass a dish is served in ("auf 4 Gläser
    /// verteilen", "in Gläser schichten").
    /// </summary>
    private static bool IsNegated(List<string> tokens, int pack) =>
        IsServedIn(tokens, pack) || HasNegationInFront(tokens, pack);

    private static bool HasNegationInFront(List<string> tokens, int pack) =>
        tokens.Take(pack).Reverse().TakeWhile(t => Article().IsMatch(t) || Origin().IsMatch(t) || Negation().IsMatch(t)).Any(t => Negation().IsMatch(t));

    private static bool IsServedIn(List<string> tokens, int pack)
    {
        var before = tokens.Take(pack).Reverse().ToList();
        var count = before.TakeWhile(t => Article().IsMatch(t) || char.IsDigit(t[0])).Count();
        return before.ElementAtOrDefault(count) is { } to && Into().IsMatch(to)
            && (!to.Equals("in", StringComparison.OrdinalIgnoreCase) || Glasses().IsMatch(tokens[pack])
                || before.Take(count).Any(t => t.Equals("die", StringComparison.OrdinalIgnoreCase) || t.Equals("das", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>"1 Dose/150 g Lachs", "1 Dose à 150 g Lachs": the size of the pack stands between it and the food.</summary>
    private static string WithoutSizes(string line) => Size().Replace(line, "$1 ");

    private const int MostWordsOfAFood = 3;

    /// <summary>"Döschen", "Büchsli", "Gläschen"</summary>
    private const string SmallPack = "(?:d(?:ö|oe)s|b(?:ü|ue)chs|gl(?:ä|ae)s)(?:chen|li)";

    private static bool IsWord(string token) => char.IsLetter(token[0]) || token[0] == '-';

    [GeneratedRegex($@"dose|b(?:ü|ue)chse|konserve|gl(?:as|äser|aeser)|\bgl\b|{SmallPack}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackStem();

    /// <summary>"Dose", "400-g-Dose", "Konservendosen", "Dosenware", but neither "Tomatendose" nor "Dosentomaten".</summary>
    [GeneratedRegex($"""
        ^(?:\d+-?)?(?:k?g-)?(?:konserven|fisch|blech|weißblech|weissblech|schraub|einmach|weck|mini)?-?
        (?:dosen?|b(?:ü|ue)chsen?|konserven?|gl(?:as|äsern?|aesern?)?|{SmallPack})(?:-?ware|-?fisch|-?inhalt)?$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Pack();

    /// <summary>"Dosen-Forelle", "Büchsenlachs".</summary>
    [GeneratedRegex("^(?:dosen|b(?:ü|ue)chsen|konserven)-?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackInFront();

    [GeneratedRegex("^(?:auf|in|ins)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Into();

    [GeneratedRegex("^gl(?:ä|ae)s(?:er|chen)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Glasses();

    [GeneratedRegex("gl(?:as|äsern?|aesern?|(?:ä|ae)s(?:chen|li))|^gl$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Jar();

    [GeneratedRegex($@"((?<!\p{{L}})(?:dosen?|b(?:ü|ue)chsen?|konserven?|gl(?:as|äsern?|aesern?)|{SmallPack}))\s*(?:[/,:]\s*)?(?:(?:à|a|je|zu|von|ca\.?|etwa|mit)\s+)*[\d.,½¼¾–-]+\s*(?:g|gr|gramm|kg|ml)(?!\p{{L}})\.?(?:\s*(?:abtropfgewicht|füllgewicht|füllmenge|netto|abgetropft))?\s*,?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Size();

    [GeneratedRegex(@"[\p{L}\d]+(?:-[\p{L}\d]+)*|[^\s\p{L}\d]", RegexOptions.CultureInvariant)]
    private static partial Regex Token();

    /// <summary>Where the food of a pack in front ends.</summary>
    [GeneratedRegex(@"^(?:[,;:()\[\]/+&–—-]|und|oder|sowie|plus|bzw|mit|samt|nebst|zu[mr]?|für)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Stop();

    /// <summary>What joins the things a food lies in: "in Öl <b>und</b> Kräutern eingelegte".</summary>
    [GeneratedRegex("^(?:[,/&+]|und|oder|sowie)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Joiner();

    [GeneratedRegex("^(?:oder|bzw|beziehungsweise|/)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Or();

    /// <summary>What says that the next food has nothing to do with the pack: "oder <b>frische</b> Forelle", "oder <b>eine</b> Forelle".</summary>
    [GeneratedRegex("^(?:eine?[nmrs]?|(?:fang)?frische?[nmrs]?|tk|tiefgek(?:ü|ue)hlte?[nmrs]?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnItsOwn();

    [GeneratedRegex("^(?:je|jeweils|beides?|alles)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Each();

    [GeneratedRegex("^(?:aus|in|im|von|vom)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Origin();

    [GeneratedRegex("^(?:der|dem|den|die|das|einer?|einem|kleinen?|gro(?:ß|ss)en?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Article();

    [GeneratedRegex("^(?:nicht|kein(?:e[nmrs]?)?|ohne|statt|anstatt|weder|noch|nie|für)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Negation();

    [GeneratedRegex("^(?:in|im)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Medium();

    /// <summary>"eingelegte", "eingekochter", "marinierten", "haltbar gemachte" in front of a food.</summary>
    [GeneratedRegex(@"^\p{L}*(?:ge\p{L}+(?:t|en)|iert)e[nmrs]?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Kept();

    /// <summary>What says that the food behind it is not in the pack: "ohne Öl", "aus Öl abgetropft".</summary>
    [GeneratedRegex("^(?:ohne|aus)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Without();

    [GeneratedRegex("^mit$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Company();
}
