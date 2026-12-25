using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The steps of a recipe shared between two people (docs/features/cooking-together.md): one goes on at
/// the stove, the other does what can be done beside it. The recipes do not say which steps can run
/// side by side, so only what clearly stands on its own (<see cref="StepWork"/>) leaves the recipe's
/// order; a wrong guess costs one line that says whom to wait for, never a blocked step.
/// </summary>
/// <param name="Screens">The screens; finer than alone, so that cutting and frying are not one screen.</param>
/// <param name="Owners">Who has each screen: 0 = at the stove, 1 = the other person.</param>
/// <param name="WaitsFor">Per screen the numbers (from 1) of earlier screens it needs.</param>
public sealed record CookDivision(IReadOnlyList<CookScreen> Screens, IReadOnlyList<int> Owners, IReadOnlyList<IReadOnlyList<int>> WaitsFor)
{
    /// <summary>The person at the stove.</summary>
    public const int Stove = 0;

    /// <summary>The person who does what runs beside it.</summary>
    public const int Beside = 1;

    /// <summary>Fewest screens worth sharing.</summary>
    public const int MinScreens = 2;

    /// <summary>The suggested division of a recipe's steps.</summary>
    public static CookDivision Of(IReadOnlyList<string> instructions, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(ingredients);
        var screens = CookScreen.Of(instructions, SameWork);
        var work = Read(screens, ingredients);
        return new CookDivision(screens, Share(screens, work), Waits(work));
    }

    /// <summary>One screen's text as far as sharing needs it.</summary>
    /// <param name="Kind">What kind of work it is.</param>
    /// <param name="Meanwhile">The author says it runs beside the step before.</param>
    /// <param name="Follows">Goes on with the pot that the screen before it put on.</param>
    /// <param name="Everything">Takes up everything prepared so far.</param>
    /// <param name="Oven">Names the oven.</param>
    /// <param name="OnTray">Does not name the oven, but something seems to cook on a tray.</param>
    /// <param name="Lines">The ingredient lines it names.</param>
    private sealed record Work(StepWorkKind Kind, bool Meanwhile, bool Follows, bool Everything, bool Oven, bool OnTray, IReadOnlySet<int> Lines)
    {
        /// <summary>Goes on at the stove, after the screen before it there.</summary>
        public bool Main => Kind == StepWorkKind.Main && !Meanwhile;
    }

    /// <summary>
    /// Sentences share a screen only while they are the same work. A short one without heat
    /// ("Grosszuegig salzen.") says nothing on its own and stays.
    /// </summary>
    private static bool SameWork(string part, string sentence)
    {
        var next = StepWork.KindOf(sentence, cold: true);
        var saysNothing = next == StepWorkKind.Main && sentence.Length < StepSplitter.ShortSentence && !StepWork.IsHot(sentence);
        var before = StepWork.KindOf(part, cold: true);
        return saysNothing || next == before || (next != StepWorkKind.Prep && before != StepWorkKind.Prep);
    }

    private static List<Work> Read(IReadOnlyList<CookScreen> screens, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        var used = StepIngredients.ForAll([.. screens.Select(s => s.Text)], ingredients);
        var work = new List<Work>();
        IReadOnlySet<int>? tray = null;
        var filledLast = false;
        foreach (var screen in screens)
        {
            var kind = StepWork.KindOf(screen.Text, cold: work.All(w => w.Kind != StepWorkKind.Main));
            // Salt, oil and pepper are in half of the steps and tie none of them together.
            var lines = used[screen.Number - 1].Where(i => !ingredients[i].Basic).ToHashSet();
            // "Schneiden" without a named ingredient is about what the step before left on the board.
            if (kind == StepWorkKind.Prep && lines.Count == 0 && work.Any(w => w.Kind == StepWorkKind.Main))
            {
                kind = StepWorkKind.Main;
            }

            // Boiling in water is a pot of its own only with a food of its own; "mit Wasser 20 Minuten
            // koecheln" goes on with what is in the pan.
            if (kind == StepWorkKind.SidePot && work.Any(w => w.Kind == StepWorkKind.Main) && !StepWork.StartsMeanwhile(screen.Text)
                && !lines.Any(i => !StepWork.IsWater(ingredients[i].RawText) && work.All(w => w.Kind != StepWorkKind.Main || !w.Lines.Contains(i))))
            {
                kind = StepWorkKind.Main;
            }

            // The words stand on the step's first screen and hold for all of it.
            var before = screen.Part > 1 ? work[^1] : null;
            var meanwhile = before?.Meanwhile ?? (work.Count > 0 && StepWork.StartsMeanwhile(screen.Text));
            var follows = kind == StepWorkKind.Main && before is not null && (before.Kind == StepWorkKind.SidePot || (before.Kind == StepWorkKind.Preheat && !before.Oven));
            // Cutting and cooking are two screens: "Cook for 30 minutes" means the food just put on the tray.
            var goesOn = tray is not null && (lines.Count == 0 ? filledLast : lines.Overlaps(tray));
            var (cooks, filled) = OvenDishes.Read(StepWork.Fold(screen.Text), goesOn);
            filledLast = filled && !cooks;
            tray = (filledLast, cooks) switch
            {
                (true, _) => goesOn && lines.Count == 0 ? tray : lines,
                (_, true) => null,
                _ => tray,
            };

            work.Add(new Work(follows ? StepWorkKind.SidePot : kind, meanwhile, follows, StepWork.TakesEverything(screen.Text), StepWork.NamesOven(screen.Text), cooks, lines));
        }

        // Water put on in the same step as what goes into it is one pot.
        for (var i = 1; i < work.Count; i++)
        {
            if (work[i].Follows && work[i - 1].Kind == StepWorkKind.Preheat)
            {
                work[i - 1] = work[i - 1] with { Kind = StepWorkKind.SidePot };
            }
        }

        return work;
    }

    /// <summary>
    /// The stove goes on in order; what stands on its own goes to the other person until they have
    /// more than the stove. A pot that opens the recipe is the stove's too. When that leaves one of
    /// them without real work, they take turns step by step.
    /// </summary>
    private static int[] Share(IReadOnlyList<CookScreen> screens, List<Work> work)
    {
        var owners = new int[work.Count];
        for (var i = 0; i < owners.Length; i++)
        {
            var opens = work[i].Kind == StepWorkKind.SidePot && !work[i].Meanwhile
                && work.Take(i).All(w => w.Kind is StepWorkKind.Prep or StepWorkKind.Preheat);
            var alone = work[i].Main || opens ? Stove : Beside;
            owners[i] = work[i].Follows ? owners[i - 1] : alone;
        }

        for (var i = 0; i < owners.Length && owners.Count(o => o == Beside) > owners.Count(o => o == Stove) + 1; i++)
        {
            if (work[i] is { Kind: StepWorkKind.Prep, Meanwhile: false })
            {
                owners[i] = Stove;
            }
        }

        if (owners.Contains(Stove) && owners.Index().Any(o => o.Item == Beside && work[o.Index].Kind != StepWorkKind.Preheat))
        {
            return owners;
        }

        var steps = screens.Select(s => s.Step).Distinct().Count();
        return [.. screens.Select((s, i) => (steps > 1 ? s.Step - 1 : i) % 2)];
    }

    private static IReadOnlyList<int>[] Waits(List<Work> work)
    {
        var waits = work.Select(_ => new SortedSet<int>()).ToArray();
        for (var i = 0; i < work.Count; i++)
        {
            for (var j = 0; j < i; j++)
            {
                if (work[i].Lines.Overlaps(work[j].Lines))
                {
                    _ = waits[i].Add(j + 1);
                }
            }

            if (work[i].Follows)
            {
                _ = waits[i].Add(i);
            }
            else if (work[i].Main && work.FindLastIndex(i, i + 1, w => w != work[i] && w.Main) is >= 0 and var before)
            {
                _ = waits[i].Add(before + 1);
            }
        }

        // What nobody names again still has to be ready for the step that follows it at the stove.
        for (var j = 0; j < work.Count; j++)
        {
            if (!work[j].Main)
            {
                Users(work, j).ForEach(user => waits[user].Add(j + 1));
            }
        }

        for (var i = 0; i < work.Count; i++)
        {
            if (work[i].Everything && work[i].Main)
            {
                waits[i].UnionWith(Enumerable.Range(1, i));
            }
        }

        return [.. waits.Select(w => (IReadOnlyList<int>)[.. w])];
    }

    /// <summary>
    /// The later screens that need a free one: the first, or none when nothing follows at the stove. The
    /// oven is also waited for by a tray that comes before the first screen that names it; that is a
    /// guess and never takes the wait away from the screen that surely bakes.
    /// </summary>
    private static List<int> Users(List<Work> work, int free)
    {
        var later = Enumerable.Range(free + 1, work.Count - free - 1).ToList();
        int? First(Func<Work, bool> needs)
        {
            return later.Where(i => needs(work[i])).Select(i => (int?)i).FirstOrDefault();
        }

        int?[] users = work[free].Kind == StepWorkKind.Preheat && work[free].Oven
            ? [First(w => (w.Oven || w.OnTray) && w.Kind != StepWorkKind.Preheat), First(w => w.Oven && w.Kind != StepWorkKind.Preheat)]
            : [First(w => w.Lines.Overlaps(work[free].Lines)) ?? First(w => w.Main)];
        return [.. users.OfType<int>()];
    }
}
