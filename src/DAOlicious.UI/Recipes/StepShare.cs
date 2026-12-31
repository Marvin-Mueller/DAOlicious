using System.Text.RegularExpressions;
using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Whether a step may take only a share of a food, for <see cref="StepAmounts"/>. Both questions are asked the safe way
/// round: the sentence has to lead up to the food in a known, plain way, and a rest on a later screen is a rest of this
/// food unless it surely is one of something else.
/// </summary>
internal static partial class StepShare
{
    /// <summary>
    /// Whether nothing unknown stands between the start of the clause and the food, so no word that could mean a share
    /// ("Überwiegend Mehl", "vielleicht noch Milch"). Of a list of foods ("Mehl, Zucker und Butter") the first one is asked.
    /// </summary>
    public static bool LeadsPlainlyTo(string before, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        var rest = before.TrimEnd();
        while (rest.Length > 0)
        {
            rest = BracketAtEnd().Replace(rest, "");
            if (ListJoin().Match(rest) is { Success: true } join)
            {
                rest = rest[..join.Index].TrimEnd();
                rest = BracketAtEnd().Replace(rest, "");
                if (LastWord().Match(rest) is not { Success: true } listed || !ingredients.Any(line => StepIngredients.Names(line, listed.Value)))
                {
                    return true;
                }

                rest = rest[..listed.Index].TrimEnd();
                continue;
            }

            if (LastWord().Match(rest) is not { Success: true } last)
            {
                return ClauseStart().IsMatch(rest);
            }

            var word = StepWork.Fold(last.Value);
            if (Lead().IsMatch(word))
            {
                return true;
            }

            // German nouns are capitalised: one in the middle of a clause describes no food.
            var startsClause = ClauseStart().IsMatch(rest[..last.Index]);
            if (!Describing().IsMatch(word) || (char.IsUpper(last.Value[0]) && !startsClause))
            {
                return false;
            }

            rest = rest[..last.Index].TrimEnd();
        }

        return true;
    }

    /// <summary>Whether a later <paramref name="screen"/> uses a rest that may be one of the line's food.</summary>
    public static bool UsesRestOf(string screen, int line, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        var words = AnyWord().Matches(screen);
        return Enumerable.Range(0, words.Count).Any(n =>
            (IsRest(words, n) && !IsOfSomethingElse(screen, words, n, line, ingredients))
            // "Käse darüber streuen" after "Gouda untermischen": the same one again, when no line is called that.
            || (ingredients[line].Department is null or "dairy" && Cheese().IsMatch(StepWork.Fold(words[n].Value))
                && !ingredients.Any(other => StepIngredients.Names(other, words[n].Value))));
    }

    private static string At(MatchCollection words, int n) => n >= 0 && n < words.Count ? StepWork.Fold(words[n].Value) : "";

    private static bool IsRest(MatchCollection words, int n)
    {
        var word = At(words, n);
        // "Let the dough rest", "Rest for an hour": the verb, not what is left.
        return word == "REST"
            ? At(words, n - 1) is "THE" || (char.IsUpper(words[n].Value[0]) && !RestsAWhile().IsMatch(At(words, n + 1)))
            : RestWord().IsMatch(word)
                || (word == "LEFT" && (At(words, n - 1) is "IS" or "S" || At(words, n + 1) == "OVER"))
                || (OtherOrSecond().IsMatch(word) && HalfOrPart().IsMatch(At(words, n + 1)));
    }

    /// <summary>What the rest is one of: a mixture, the other ingredients, time, or a food that names another line.</summary>
    private static bool IsOfSomethingElse(string screen, MatchCollection words, int rest, int line, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        var own = AnyWord().Matches($"{ingredients[line].RawText} {ingredients[line].Item} {ingredients[line].CanonicalName}")
            .Select(m => StepWork.Fold(m.Value)).ToList();
        for (var n = rest + 1; n < words.Count && n <= rest + 5; n++)
        {
            var between = screen[(words[n - 1].Index + words[n - 1].Length)..words[n].Index];
            var word = StepWork.Fold(words[n].Value);
            if (between.Any(c => !char.IsWhiteSpace(c) && !char.IsDigit(c)) || EndsTheName().IsMatch(word))
            {
                return false;
            }

            if (Between().IsMatch(word))
            {
                continue;
            }

            // "Öl" for the "Olivenöl", "Sauce" for the "Sojasauce".
            if (StepIngredients.Names(ingredients[line], words[n].Value) || own.Exists(name => OneIsPartOf(name, word)))
            {
                return false;
            }

            if (Mixture().IsMatch(word)
                || (Vegetables().IsMatch(word) && ingredients[line].Department is { } department && department != "produce")
                || ingredients.Index().Any(other => other.Index != line && Means(other.Item, words[n].Value, word)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a word surely means that line: its own name, or a part of it ("Öl" for the "Rapsöl"), but not a kind of
    /// food that others are too ("Käse" may be the Gouda although there is a "Frischkäse").
    /// </summary>
    private static bool Means(RecipeIngredientDto line, string word, string folded) =>
        (StepIngredients.Names(line, word) && !StepIngredients.IsWiderName(line, word))
        || (folded == "EI" && StepIngredients.Names(line, "Eier"))
        || (folded.Length > 2 && !KindOfFood().IsMatch(folded)
            && AnyWord().Matches($"{line.RawText} {line.Item}").Select(m => StepWork.Fold(m.Value))
                .Any(name => name == folded || (char.IsUpper(word[0]) && OneIsPartOf(name, folded))));

    /// <summary>"Öl" of the "Olivenöl", "Knoblauch" of the "Knoblauchzehen".</summary>
    private static bool OneIsPartOf(string name, string word) =>
        name.EndsWith(word, StringComparison.Ordinal) || (word.Length > 3 && name.StartsWith(word, StringComparison.Ordinal));

    private const RegexOptions Options = RegexOptions.CultureInvariant;

    [GeneratedRegex(@"\p{L}[\p{L}\p{M}]*", Options, RegexLimits.MatchMs)]
    private static partial Regex AnyWord();

    [GeneratedRegex(@"\p{L}[\p{L}\p{M}]*(?:-\p{L}+)*$", Options, RegexLimits.MatchMs)]
    private static partial Regex LastWord();

    [GeneratedRegex(@"\s*\([^()]*\)$", Options, RegexLimits.MatchMs)]
    private static partial Regex BracketAtEnd();

    [GeneratedRegex(@"(?:,|(?<!\p{L})(?:und|sowie|and|y|e))$", RegexOptions.IgnoreCase | Options, RegexLimits.MatchMs)]
    private static partial Regex ListJoin();

    [GeneratedRegex(@"(?:^|[.,;:!?])\s*$", Options, RegexLimits.MatchMs)]
    private static partial Regex ClauseStart();

    /// <summary>What a food may follow without anything being said about how much: prepositions, "dann", a vessel, a cook's order.</summary>
    [GeneratedRegex(
        @"^(?:MIT|SAMT|IN|IM|ZU|ZUR|ZUM|UNTER|UEBER|AUF|AN|PLUS|SIE|DANN|DANACH|ANSCHLIESSEND|NUN|JETZT|ZUERST|ZUNAECHST|INZWISCHEN|WAEHRENDDESSEN|UNTERDESSEN|SCHLIESSLICH|ZULETZT|DARIN|DAZU|DARAUF|DARUEBER|DARUNTER|GIB|GEBE"
        + @"|\w*(?:SCHUESSEL|PFANNE|TOPF|FORM|BLECH|MIXER|TELLER|SCHALE|BECHER|KUECHENMASCHINE)|WOK|ZWISCHENZEIT|HITZE|SCHLUSS|ENDE"
        + @"|WITH|INTO|TO|OVER|ON|UNDER|THEN|NOW|FIRST|NEXT|FINALLY|MEANWHILE|ADD|STIR|MELT|HEAT|PEEL|CUT|CHOP|DICE|SLICE|MINCE|GRATE|HALVE|MIX|COMBINE|WHISK|BEAT|FRY|SAUTE|COOK|BOIL|SIMMER|BAKE|ROAST|BROWN|SEAR|WASH|RINSE|DRAIN|POUR|PUT|PLACE|LAY|ARRANGE|FOLD|TOSS|SEASON|BLEND|KNEAD|CREAM|TOAST|SOAK|CRUSH|MASH|SPREAD|SERVE|REMOVE|USE|BOWL|PAN|POT|SKILLET|SAUCEPAN"
        + @"|CON|EN|SOBRE|A|AL|LUEGO|DESPUES|MIENTRAS|AHORA|PRIMERO|(?:ANAD|AGREG|INCORPOR|MEZCL|DERR[EI]T|FUND|CALI?ENT|PEL|CORT|PIC|COC|CUEC|HERV|HIERV|FRE|FRI|SOFR|SALTE|DOR|LAV|BAT|AMAS|PON|VI?ERT|ECH|TROCE|RALL|ESCURR)\w*)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Lead();

    /// <summary>An article, or an adjective or participle by its ending; adverbs that end alike are none.</summary>
    [GeneratedRegex(
        @"^(?!\w*WEISE$|(?:BEINAHE|GERNE?|LIEBER|BESSER|IMMER|WIEDER|WEITER|ABER|OHNE|OBEN|EBEN|NEBEN|GEGEN|ZWISCHEN|SONDERN)$)(?:DE[NRMS]|DIE|DAS|THE|EL|LA|LOS|LAS|\w{2,}E[NRMS]?|\w{2,}ED|HOT|COLD|SOFT|WARM|FRESH|DRY|RAW)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Describing();

    [GeneratedRegex(@"^(?:RESTLICH\w*|RESTE?S|\w{3,}REST|BEISEITEGE\w+|ZURUECK(?:GE|BE)HALTEN\w*|AUFGEHOBENE\w*|RESERVED|RESERVAD\w*|UEBRIG(?!ENS)\w*|VERBLIEBEN\w*|VERBLEIBEND\w*|REMAINING|REMAINDER|LEFTOVERS?|RESTANTES?|RESTO|SOBRANTES?|SOBRAN?|QUEDAN?|DEMAS)$", Options, RegexLimits.MatchMs)]
    private static partial Regex RestWord();

    [GeneratedRegex(@"^(?:FOR|THE|IT|UNTIL|COVERED|AT|IN|ON|OVERNIGHT|UNCOVERED|BRIEFLY)$", Options, RegexLimits.MatchMs)]
    private static partial Regex RestsAWhile();

    [GeneratedRegex(@"^(?:ANDERE[NRMS]?|ZWEITE[NRMS]?|LETZTE[NRMS]?|OTHER|SECOND|LAST|OTRA|SEGUNDA|ULTIM[AO])$", Options, RegexLimits.MatchMs)]
    private static partial Regex OtherOrSecond();

    [GeneratedRegex(@"^(?:HAELFTE|TEILS?|DRITTELS?|VIERTELS?|PORTION|HALF|PART|THIRD|QUARTER|MITAD|PARTE|TERCIO|CUARTO)$", Options, RegexLimits.MatchMs)]
    private static partial Regex HalfOrPart();

    /// <summary>Stands between "the rest" and what it is one of.</summary>
    [GeneratedRegex(@"^(?:HAELFTE|TEILS?|DRITTELS?|VIERTELS?|PORTION|HALF|PART|THIRD|QUARTER|MITAD|PARTE|TERCIO|CUARTO|DE[RSNM]|DIE|DAS|VON|VOM|OF|THE|DEL?|LA|EL|LOS|LAS)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Between();

    [GeneratedRegex(@"^(?:MIT|UND|ODER|IN|INS|IM|AUF|UEBER|UNTER|AN|ZU[MR]?|FUER|DANN|DAR\w+|DAZU|WITH|AND|OR|ON|OVER|INTO|TO|FOR|CON|Y|E|EN|SOBRE|PARA|A)$", Options, RegexLimits.MatchMs)]
    private static partial Regex EndsTheName();

    [GeneratedRegex(@"^(?:KAESE|CHEESE|QUESO)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Cheese();

    /// <summary>Something made of several foods, the other ingredients, or no food at all.</summary>
    [GeneratedRegex(
        @"^(?:\w*(?:ZUTATEN|SAUCE|SOSSE|TEIGE?S?|MARINADE|FUELLUNG|MASSE|MISCHUNG|DRESSING|GLASUR|GUSS|FLADEN|ZEIT|HITZE|WASSERS?|FLUESSIGKEIT)|MINUTEN?|STUNDEN?"
        + @"|INGREDIENTS?|MIXTURE|DOUGH|BATTER|FILLING|TIME|MINUTES?|HOURS?|WATER|LIQUID|INGREDIENTES?|SALSA|MASA|MEZCLA|RELLENO|MARINADA|TIEMPO|MINUTOS?|AGUA|LIQUIDO)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Mixture();

    [GeneratedRegex(@"^(?:KAESES?|FLEISCH(?:ES)?|FISCH(?:ES)?|NUESSEN?|KERNEN?|KRAEUTERN?|GEWUERZEN?|BEEREN|CHEESE|MEAT|FISH|NUTS|SEEDS|HERBS|SPICES|BERRIES|QUESO|CARNE|PESCADO|NUECES|HIERBAS|ESPECIAS)$", Options, RegexLimits.MatchMs)]
    private static partial Regex KindOfFood();

    [GeneratedRegex(@"^(?:\w*GEMUESES?|VEGETABLES|VEGGIES|VERDURAS?)$", Options, RegexLimits.MatchMs)]
    private static partial Regex Vegetables();
}
