# Learned taste: the app follows what each person likes

Status: stage 1 live, stages 2 and 3 built except for the parts that wait for the simpler structure (2b, 3b). The maintainer picked the idea on 2026-12-25.

## Problem

The app knows exactly what each person tolerates, but orders dishes that suit equally well by a
hash or the alphabet. What the household likes is stored in several places and read by almost nobody.

## Fit

1. **Flow:** no new page, no questionnaire, nothing to switch on. Places that already choose among
   dishes choose better.
2. **Concepts:** taste stays a second axis next to the verdict (ADR 0006,
   [rating](../features/rating.md)). "Does not like" words, stars and the heart stay what they are.
3. **Design system:** nothing to see in the normal case; what was learned sits in the "Taste" sheet of a person (stage 3).
4. **Architecture:** worked out at runtime from stored rows by comparing names, no knowledge base, no
   network, no model (ADR 0001). No second taste store: the result is never written, so taking a star
   back takes back everything that was learned from it. Only what a person took back by hand is stored.

## What counts

| Sign | Per | Strength |
|---|---|---|
| Stars 1 to 5 | person | decide alone for that dish; four count half of five, because one tap after cooking gives them to everybody |
| "Does not like" word on the person | person | decides alone unless the person gave the dish stars |
| Heart | household | medium |
| Cooked again (planned on two or more past days, leftovers not counted) | people of that meal | light, grows up to the fourth time |
| Picked in a vote that is over | person | light |
| Offered in that vote and not picked | person | very light, against |

Once on the plan counts for nothing: it may have been the app's own suggestion, and the app must not
learn from itself.

**From dishes to similar dishes** (`LearnedTaste`): every ingredient and category gets the mean of its
dishes, pulled towards neutral while there are few. A dish is the weighted mean of its parts:
defining ingredients count three times, what is in nearly every dish (onion, salt) hardly counts.
With fewer than three dishes nothing is concluded about others.

## Rules that must hold

- **Never a verdict.** Taste only orders dishes of the same verdict. It hides nothing and removes no warning.
- **Tolerance teaches no taste.** "Tolerated" is no praise. Low stars, repeats and votes about a dish the
  person did not tolerate are ignored. A dish somebody of the party did not tolerate is never put
  forward, however much it was liked.
- **By hand wins**, and can be taken back. An ingredient the person took back counts for nothing.
- **Everybody gets a turn.** With several suggestions the turns go round the party; a dish one of them
  dislikes comes last in everybody's turn.
- **Something new on purpose.** One suggestion in three is a dish nobody had yet, whatever it is made of;
  offered in a vote and passed over does not count as had.
- **Same data, same order.** No clock, no random numbers.

## Stages

| Stage | Content | State |
|---|---|---|
| 1 | `LearnedTaste`, `HouseholdTaste`, past votes stay as long as the plan (62 days), candidates of the vote, order of "New finds" | built |
| 2 | "Fill the week" and "Surprise me" (`WeekFillTaste`), order of the recipe list and of search hits within the same verdict (`RecipeListView.Apply`) | built |
| 2b | The idea on "Today": among recipes with the same verdict the people's turns go round, every third one is new (`IdeaTaste`) | built |
| 2c | The dishes offered per day, and a swapped-away proposal as a light sign against | after the week part of the simpler structure (it brings those places) |
| 3 | What the app learned, visible per person: ingredient pictures that grow with the liking; a tap takes one back | built |
| 3b | A small symbol where a dish was put forward for somebody | with 2c |

Stage 2 replaced two older decisions: "taste is never the default order" (rating.md) and "no stars in
the plain fill" (surprise-me.md).

**The week** (`WeekFillTaste`): every evening first asks for what it wishes among the dishes of the best
category and the same verdict. The evenings count through the party, on from week to week, so nobody
gets every Monday; every third evening (Wednesday, Saturday) asks for a dish nobody had yet. Season,
variety against the neighbouring days and the week's shuffle choose among the wished dishes as before.
A main dish somebody dislikes waits until no other one of its verdict is left, even if the others
repeat an ingredient of the day before.
With a weekly budget the cheaper dish stays first, because the budget is set by hand, and a roll of the
dice stays chance: in both, taste only keeps disliked dishes for last. When the evening's pick
is too dear, a dish of an equally good category and verdict that fits takes its place, a disliked one only when no other fits.

**The list**: search relevance, then the verdict, then liked before open before disliked, then the title.
Only the orders "Best fit" and "In season" follow it; an order chosen by hand (title, time, newest, stars)
stays as chosen. The device's own offline list does not learn (it has no plan or votes).

## Tests

`LearnedTasteTests` holds one test per rule above; `DishVoteTests` the past votes, `NewFindsTests` the
order of finds, `TasteOrderTests` the week and the list.

## Risks

- A self-fulfilling loop (suggested, cooked, suggested again): repeats are capped, the week and the
  vote skip recent dishes, and one suggestion in three is new.
- Meals from before somebody joined: the plan stores "everyone" or a group, not the people of that day, so a
  person added later is taken to have eaten what was cooked for "everyone" before. It counts lightly, only for dishes
  cooked again, and ends when those days leave the plan (62 days); their own stars win at once. Keeping the people with each
  meal would end it, but changes the plan's file and every place that moves a meal; not built while the
  effect stays this small.
- Speed: the recipe rows are cached in memory; a household without any sign does not read them at all.

## Out of scope

Asking for tastes, learning from the diary (private to one person, health data), sharing tastes
between households.
