# The list opens by itself in the shop

## What it does
Somebody opens the app while standing in or at one of the household's saved markets: the
shopping list appears at once, with that market chosen for the trip, so in its walking order
([learned-walk.md](learned-walk.md)).

## Where it lives
- `js/in-store.js` decides on the phone. `/shopping/places` gives it the open lines and the places of
  the saved markets, `/shopping/arrived` takes the market it is at (`ShoppingArrivalEndpoints`).
- Switched on per device: a switch on the unfolded trip card (`InStoreSwitch`) and the same one in
  Settings → App → Permissions. The tap is where the system asks for the
  location, never the first start.

## Rules
- **Only when the app is opened:** a fresh start on `/`, or coming back after five minutes to a tab
  (`/`, `/recipes`, `/week`, `/shopping`) without a query. Never a recipe, the cooking mode, a page
  opened through a link, or a tap inside the app.
- **The person goes first:** a tap, key or open sheet before the position is there ends it.
- **Only with something to buy**, and not at a market known to be closed, public holidays
  included (`PublicHolidays`: Switzerland and Germany by the postcode; a holiday that only some
  regions keep makes the hours unknown).
- **At a market** means within 75 m of its map point plus the inaccuracy (at most 75 m more). A
  position less exact than 150 m counts as unknown.
- **Two markets close together:** the one already chosen, else the clearly nearer one, else the list
  opens and the person picks.
- **By hand wins:** a market changed or ended by hand is not chosen again within three hours.
  Another person who ticked a line at the trip's market in the last 30 minutes keeps the trip.
- **Living next door:** a market whose list was left within 15 seconds three times in a row, without
  a tick, no longer opens it on this device. Switching it on again starts over.
- **Without a signal** the places of the last time are used and the stored list opens; the market is
  then not set.
- **The position never leaves the phone** and is not kept there either; the server learns only the
  market, as when it is chosen by hand.

## Limits on the iPhone
From WebKit's bug tracker (275479, 293089, 275950) and user reports, not measured by us:
- Safari does not keep "Allow" for good: after two answers it stays quiet for about a day, then asks
  again. The lasting answer is Settings → Apps → Safari → Location → Allow, for all websites.
  The trip card says so in one line, on an iPhone and only after a refusal at the start: a
  question answered with yes looks to the app like no question.
- The Permissions API reports "prompt" at every start, allowed or not, so the app cannot know
  beforehand whether the question will show. That is why nobody is asked who has not switched it on, and
  why a refusal switches it off.
- An installed web app cannot be woken by a place: it has to be opened. The native app could keep the
  permission and offer the list on arrival.

## Rejected alternatives
- **Sending the position to the server:** not needed, the phone can compare.
- **Asking at the first start:** nobody knows yet what for.
- **Matching unsaved markets nearby:** it would need the position on the server or a large download.
