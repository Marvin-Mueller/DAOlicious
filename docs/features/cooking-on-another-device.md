# Cooking on another device: one tap moves the step and the timers

> How the feature works and why. Part of the [cooking mode](cooking-mode.md).

## Context
The phone is at hand when cooking starts; the tablet is what one wants to read from across the
worktop. A second device used to open the recipe at the beginning, without the timers.

## How it works
1. **The offer.** While a recipe is being cooked, every other device of the household shows one
   small card (`CookMoveCard.razor`): the dish, what it is being cooked on, a bell when timers
   run there, and an arrow. It stands on the start page, which is live and so shows it by itself,
   and on the first screen of that recipe's cooking mode. No code, no pairing, no setting. The
   device that cooks sees the card on its start page too, as the way back to the step. The start
   page shows one card at most, for what was cooked last; any other recipe on the stove offers
   itself on its own cooking page.
2. **One tap goes on there**: same step, same ticks, same timers, for the same people ("Today
   for" and its guests move along). With another language, whose steps are cut into other screens,
   it opens the recipe's step.
3. **The first device stands by**: the dish in place of the step, with the arrow back, and its
   screen may sleep. A tap there takes the cooking back. When the other device is done, it returns
   to the recipe page.
4. **When it begins and ends.** Opening the page is not yet cooking; the first turned step or the first
   timer is. It ends with "Fertig" or the close button, with a timer still running when that one is
   over, and on its own 90 minutes after the last sign of life.
5. **Somebody else cooks**: a signed-in person who is not the cook gets a second button for
   [cooking together](cooking-together.md). It opens the recipe with the cook set at the
   stove, and the steps they have done when the other person starts count as done. The steps are divided as
   the cook sees them, because other people at the table can mean another text.

## Which device rings
The one that shows the timers, and that is the one that has the cooking. "Never on none" comes before "never twice":

- The old device keeps its timers until the new one has said that it holds them (`Held`).
- Before a timer rings, the device asks whether the cooking has moved while it slept. Without an
  answer within two seconds (offline) it rings.
- After handing over, the old device still looks after the timers it gave away
  (`localStorage['dao-cook-away']`). One that nobody has rung 15 seconds after its end (tablet
  asleep, closed or empty) rings on the old device after all.
  It goes on asking: a minute more, given on the new device later, takes the timer back there.
- A device that already cooks the recipe itself keeps its own timers beside the ones that arrive.
- A timer that rang there does not ring again when the cooking comes back.
- A timer in the iPhone's Clock app cannot be moved. It rings there and on the new device.
- A web page can only ring while the system lets it run, on every device
  ([cooking-mode.md](cooking-mode.md)): with both devices locked, the timer rings when one wakes.

## How it is built
- `cook-now.json` per household (`CookNowStore`, in the backup). A turned step is saved without raising the
  household's stamp, so no open page refreshes for it; beginning, moving and ending raise it.
- `js/cook-move.js` posts the place (`/cook-now`), only the device that has the cooking can
  change it, and the answer tells any other one that it has lost it. A device is a random id in the cookie
  `dao-device`, set with its first cooking.
- Lost and late answers: a device that took a cooking over says nothing before it has the timers, it asks
  again until it has them. An answer older than the device's own last post is thrown away.
- The page without the steps (stand-by, just moved) is not stored for offline use.
- Timers from another device are data from outside: only those that point to the recipe's own pages are kept.
- **Tablet layout**: from 48rem on the step stands in `--size-far` with its ingredients beside
  it, upright and across; the first screen uses the whole width.

## Limits
- Two people cooking together keep their timers on the phone that started them.
- Not in the native app's own cooking screen yet.
- Voice control is switched on per device.

## Rejected alternatives
- **A code or a list of devices to pick from:** the household is already signed in everywhere.
- **The same step on both devices at once:** then both ring, or nobody knows which one does.
- **Asking "move or cook together?":** who is signed in answers it.

A fixed kitchen display would be one more device that takes a cooking over; nothing here stands in its way.
