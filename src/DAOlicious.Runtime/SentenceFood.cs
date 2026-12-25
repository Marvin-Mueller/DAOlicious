using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>What was eaten, as written.</summary>
/// <param name="Text">The person's words.</param>
/// <param name="Words">Which words of the sentence that is.</param>
/// <param name="IsNamed">A known food, or the sentence itself says that it was eaten ("nach dem Raclette", "Raclette gegessen").</param>
internal sealed record EatenFood(string Text, IReadOnlyList<int> Words, bool IsNamed);

/// <summary>What a diary sentence says was eaten: the words left over next to "gegessen" or a known food.</summary>
internal static class SentenceFood
{
    /// <summary>Finds the food; <c>At</c> is where it stands.</summary>
    /// <param name="tokens">The sentence, with times and complaints taken.</param>
    /// <param name="words">The words of the language.</param>
    /// <param name="isFood">Whether a word is a food or a dish of the household.</param>
    /// <param name="hasComplaint">Whether the sentence names a complaint: "hatte" goes with that.</param>
    /// <param name="times">The times of the sentence, with the meals it names.</param>
    /// <param name="wellAt">Where it says that something went well.</param>
    public static (EatenFood? Food, int? At, bool Ate) Read(
        SentenceTokens tokens, DiaryWords words, Func<string, bool> isFood, bool hasComplaint, SentenceTimes times, IReadOnlyList<int> wellAt)
    {
        var eatenMeal = times.EatenMeal;
        var verbs = tokens.Find(words.Ate).Select(v => v.Start).ToList();
        // "Didn't eat much cheese" is some cheese.
        var notEaten = verbs.FindAll(v => SentenceFelt.IsDeniedAltogether(tokens, words, v) && !tokens.Is(v + 1, words.Degree));
        var denied = notEaten.Count > 0;
        var served = tokens.Find(words.Served);
        if (verbs.Count == 0 && served.Count > 0 && !hasComplaint)
        {
            verbs.Add(served[0].Start);
        }

        var runs = Runs(tokens, words).ToList();
        var known = runs.Where(r => Enumerable.Range(r.First, r.Last - r.First + 1).Any(i => isFood(tokens[i]) || tokens.Is(i, words.Factors[DayFactors.Alcohol])))
            .Where(r => !notEaten.Exists(v => tokens.InOneClause(v, r.First))).ToList();
        if (known.Count > 0)
        {
            return (new(string.Join(", ", known.Select(r => tokens.Written(r.First, r.Last))), [.. known.SelectMany(r => Enumerable.Range(r.First, r.Last - r.First + 1))], true), known[0].First, true);
        }

        if (!denied && runs.FindIndex(r => r.FollowsAfter || (hasComplaint && r.Last < times.Later)) is >= 0 and var index)
        {
            // "Bauchweh nach dem Raclette", "Raclette, danach Bauchweh": no list knows every dish.
            return Of(runs[index], true);
        }

        if (denied || (verbs.Count == 0 && eatenMeal is null))
        {
            return (null, null, false);
        }

        var at = verbs.Count > 0 ? verbs[0] : eatenMeal!.Value;
        // German ends with "gegessen", most else goes on after the verb or the meal.
        var before = runs.Where(r => r.Last < at).ToList();
        var after = runs.Where(r => r.First > at).ToList();
        return (before, after) switch
        {
            (_, [var next, ..]) => Of(next, IsBeside(next.First)),
            ([.., var last], _) => Of(last, IsBeside(last.First)),
            // "Gefrühstückt": the meal's own name is the verb.
            _ => (null, at, verbs.Count > 0 || tokens.Is(at, words.Ate)),
        };

        // "Abendessen alles gut, unruhig": what stands behind the good word or in another clause is no dish.
        bool IsBeside(int word)
        {
            return tokens.InOneClause(at, word) && !wellAt.Any(w => w > Math.Min(at, word) && w < Math.Max(at, word));
        }

        (EatenFood, int, bool) Of((int First, int Last, bool FollowsAfter) run, bool isNamed)
        {
            return (new(tokens.Written(run.First, run.Last), [.. Enumerable.Range(run.First, run.Last - run.First + 1)], isNamed), run.First, true);
        }
    }

    /// <summary>The words nothing else explains, in a row, without small words at both ends.</summary>
    private static IEnumerable<(int First, int Last, bool FollowsAfter)> Runs(SentenceTokens tokens, DiaryWords words)
    {
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens.IsTaken(i))
            {
                continue;
            }

            var end = i;
            while (end + 1 < tokens.Count && !tokens.IsTaken(end + 1) && !tokens.Is(end + 1, words.But))
            {
                end++;
            }

            var (first, last) = (i, end);
            i = end;
            var followsAfter = false;
            while (first <= last && (tokens.Is(first, words.Edge) || tokens.Is(first, words.GoodAlone) || tokens.Is(first, words.Limits) || tokens.Is(first, words.Food)))
            {
                followsAfter |= tokens.Is(first, words.After);
                first++;
            }

            while (last > first && (tokens.Is(last, words.Edge) || tokens.Is(last, words.No) || tokens.Is(last, words.Limits) || tokens.Is(last, words.GoodAlone) || words.Strength.Values.Any(w => tokens.Is(last, w))))
            {
                last--;
            }

            // "Keine Milch": not eaten.
            if (first <= last && !tokens.Is(first, words.No))
            {
                yield return (first, last, followsAfter);
            }
        }
    }
}
