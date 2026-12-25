# Cooking together: two phones, one recipe, the steps divided

> How the feature works and why. Part of the [cooking mode](cooking-mode.md).

## Context
Two people cook, one recipe lies between them, and one of them keeps asking "what can I do?".
Recipes list their steps in one order and do not say which of them can run side by side. The
live channel between a household's phones already exists (`GET /live`, ADR 0089), and so does a
split of work between people ([shopping-together.md](shopping-together.md)).

## How it works
1. **Start.** "Zu zweit kochen" on the cooking mode's first screen (`CookTogetherStart.razor`)
   asks only who is at the stove and who prepares. With fewer than two people (guests do not
   count) or fewer than two screens it is not shown. The second phone joins by itself when it has
   the recipe open; otherwise the recipe list says "Ihr kocht zu zweit" and leads there.
2. **The division** (`CookDivision`, `StepWork`, pure and computed for display like the step
   timers, so it covers every stored recipe, our versions and translations without a schema
   change). The words of a step say what kind of work it is: goes on in the pan (the default),
   chopping and mixing, a pot of its own (pasta, rice), or only preheating. The stove goes on in
   the recipe's order; what stands on its own goes to the other person until they have more than
   the stove. Steps that all build on each other are taken in turns. Screens are cut finer than
   alone, so that "chop the onion and fry it" can be shared.
3. **Waiting.** Each screen knows which earlier ones it needs: the same named ingredient, the
   step before it at the stove, the oven for whatever goes into it, everything for "alles
   vermengen". A guess can be wrong, so nothing is ever blocked: the line below the bar says
   "Warte auf Robin" with the step, and "Weiter" still works.
4. **Each phone walks through its own person's steps.** "Weiter" marks a step done, "Zurück"
   opens it again. The line below the bar says what the other one is doing; a tap opens "Wer
   macht was", where a tap on a name hands the step over. Whoever has nothing left is offered the
   next step the other has not begun.
5. **Whose phone:** the signed-in person, or whoever is picked once on the phone (cookie
   `dao-cook-me`, 6 hours).
6. **Stored per household** in `cook-together.json` (`CookTogetherStore`, in the backup): at most
   one cooking. It keeps the language, the version, the party and the guests of the phone that
   started, so both show the same screens, substitutes and amounts. It ends with the last step,
   with "Beenden", or after 6 hours. When the recipe is edited meanwhile and the number of
   screens changes, the page goes on as for one person.
7. **Taps are states, not toggles** ("step 3 is done", with the cooking's id), so sending one
   twice changes nothing and a late tap of yesterday's cooking is ignored. Without a connection
   they wait on the phone and are sent once it is back (`js/cook-together.js`).

## Limits
- Timers stay on the phone that started them; only one person's cooking moves with them
  ([cooking-on-another-device.md](cooking-on-another-device.md)).
- A dish from one pan stays mostly with the stove; the other person is offered its next steps instead
  of being given some that would only wait.
- Two people, not three; one recipe at a time.
- Matching is by German, English and Spanish wording. Unknown wording stays in order at the stove.
- Not in the native app's own cooking screen yet (`/api/app/v1` does not carry it).

## Rejected alternatives
- **A model that reads the dependencies at ingest:** better guesses, but every recipe would need a
  new column and a paid pass, and a wrong guess costs only one line here. The place to go if the
  wording turns out to be too weak.
- **Blocking a step until the other one is done:** the kitchen knows better than the app.
- **One shared position, both phones on the same step:** that is one phone.
- **Websockets:** the version stream already does it.
