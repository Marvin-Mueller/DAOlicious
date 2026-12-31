# "Surprise me" fills the week from dishes everyone liked, as a mode of "Fill the week"

> How the feature works and why. Formerly ADR 0057 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 37 ([big-directions.md](../plans/big-directions.md#37-surprise-me)): a week plan from
dishes everyone likes and tolerates.

What exists today:
- **"Woche füllen"** (#48, #107, `WeekFill.Suggest`, `POST /week/fill`): one green
  dinner per open evening of the shown week for the party under "Today for", main dishes
  first, nothing planned this or last week, no main ingredient shared with the day before or
  after, in-season first within a category (ADR 0039), a stable order per week (FNV hash of
  week and recipe id), never Yellow or Red. [features/budget.md](../features/budget.md) point 8 lets a set budget prefer cheaper
  recipes within a category.
- **Stars per person** ([features/rating.md](rating.md), `RecipeExtras.Ratings`, `RatingSummary.For`): "liked by
  everyone" = every person of the party gave 4 or 5 stars; a person without stars counts as
  unrated. Never part of the traffic light; the default order follows them only among recipes that
  suit equally well ([learned taste](../plans/learned-taste.md)).
- **"Vertragen?"** per person (`RecipeExtras.Tried`): the latest answer per person.
- **Favorit** (the heart): one per household and recipe.

Open questions: where the mode lives, which recipes it may pick (stars, heart, tolerance,
Yellow), what happens when there are fewer such dishes than open evenings, how "surprise"
fits the determinism rule, and which words it uses.

## How it works
1. **A second button in the "Woche füllen" form, not a page or a setting.** Next to "Woche
   füllen" the same form has a second, equal button "Überrasch mich"
   (`name="mode" value="geschmeckt"`), both without a hint line. It is shown only when the party
   has at least one dish that the mode could plan (decision 2) and the week has an open
   evening; otherwise it is left out, never shown disabled. Same endpoint, same redirect,
   same undo (every dish keeps its x). No new page, tab or navigation.
2. **The pool: dishes everyone of the party liked and tolerates.** A recipe can be picked
   when all of these hold for the party under "Today for":
   - `RatingSummary.For(...).LikedByEveryone` (every person 4 or 5 stars, [features/rating.md](rating.md));
   - no person of the party has "nicht vertragen" as their latest "Vertragen?" answer;
   - verdict Green or Yellow for this party (Red never; the shopping list and the cooking
     mode already carry the substitutes of a Yellow dish). Green comes before Yellow and a
     known swap ("Mit Anpassung") before an unchecked line ("Ungeprüft", ADR 0074), so a
     Yellow dish never takes an evening a Green one could have;
   - not deleted, a dinner by category (the same ranks as "Woche füllen").
   The heart is **not** a criterion: it is one per household and says nothing about this
   party. A guest without stars makes the pool empty, which is honest: nobody knows yet
   whether the guest likes it.
3. **The rules of "Woche füllen" apply unchanged on top of the pool.** One pure function
   decides both modes: `WeekFill.Suggest` gets the pool as an argument (a `WeekFillMode`
   that selects and orders the candidates), and everything after it is shared code: category
   rank, nothing planned this or last week, variety against the neighbouring days, in-season
   first, the budget preference of [features/budget.md](../features/budget.md) point 8 once it exists. Order inside the pool:
   category rank, Green before "Mit Anpassung" before "Ungeprüft", then the same stable weekly hash.
4. **"Surprise" means a new mix each week, not a new mix each tap.** The order is stable for
   a week (same plan and stars, same suggestions), like "Woche füllen" (determinism,
   CLAUDE.md). It differs from the plain mode by its seed (`geschmeckt|` before the week), so
   the two buttons do not suggest the same dishes in the same order. No random numbers, no
   clock.
5. **Fewer liked dishes than evenings: fill what fits, leave the rest open.** No silent
   fall back to unrated dishes: the notice says how many were planned and that the other
   evenings are free ("2 Gerichte eingeplant, die allen geschmeckt haben. Die übrigen Abende
   sind noch frei."), and "Woche füllen" stays right there for the rest. When nothing in the
   pool is free (all planned this or last week), the notice says so ("Alles, was allen
   geschmeckt hat, steht schon im Plan dieser oder der letzten Woche.").
6. **Words.** "Überrasch mich" for the button; everything else uses the [features/rating.md](rating.md) words:
   "hat allen geschmeckt", "Sterne". Never "Favoriten" or "Lieblinge" (the glossary keeps
   "Favorit" for the heart), never "Bewertung". The page itself does not explain the rule: the
   notice after the tap says what was planned, and the help answer "Was macht „Überrasch mich“
   im Wochenplan?" says where the dishes come from.

## Consequences
- 37b: one optional parameter on `WeekFill.Suggest` (the plain mode stays the default and
  gives identical results, tested), one pure pool function next to it
  (`WeekFillMode.Liked`), one form value on `/week/fill`, a second button on
  `/week`, locale keys in all languages, a help answer in "Wochenplan", a tour step on the
  button, an E2E on the phone profile. No DB, contract, ingest, store or verdict change.
- The pool reads the extras the endpoint already loads (`extras.GetAll()`) and the people
  of the resolved party; no second query.
- The vote on tonight's dish (31, [features/dish-vote.md](dish-vote.md)) and the monthly review (32) can reuse the pool
  function when they want "liked by everyone"; they do not have to.

## Rejected alternatives
- **A page or tab "Überrasch mich":** a second way to plan a week next to `/week`; the
  plan is where weeks are filled.
- **A switch "nur Gerichte, die allen geschmeckt haben" on "Woche füllen":** a setting to
  remember for a one-tap action; two buttons say the same with no state.
- **Stars that decide what the plain "Woche füllen" may pick:** the plain mode is about fit for the
  party. Since stage 2 of the [learned taste](../plans/learned-taste.md) both modes order what they
  may pick by it: each person's turn, disliked dishes last. Every third evening the plain fill also
  asks for something new; "Überrasch mich" cannot, because everyone has rated every dish in its pool.
- **Random picks on every tap:** breaks determinism and makes a bug look like a feature;
  the weekly seed already gives a new mix every week.
- **The heart as the pool:** household-wide, so a dish one person loves and the guest
  never ate would count as liked by everyone.
- **Falling back to unrated dishes:** the person asked for dishes everyone liked; the
  plain button is one tap away.
- **Yellow only behind a party setting "Ersatz ist ok":** no such setting exists, and a
  dish everyone rated 4 or 5 was cooked by this household already, most likely with the
  same substitutes; Green still comes first.
