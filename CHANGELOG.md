# What's new in DAOlicious

Written for users: what changes in the app, not how. Every merge to `master` ships
immediately; the version is the release date (`YYYY.MM.DD`, for several on the same day
`YYYY.MM.DD.2` and so on).

This file is the English changelog. The German one is
`src/DAOlicious.Web/Locales/changelog/de.md` (the source of versions and entry keys), the
Spanish one `src/DAOlicious.Web/Locales/changelog/es.md`.

Rules (see `docs/automation/README.md`, section "Releases"):
- **New entries do not go into this file.** Every PR adds one file per change to
  [`changelog.d/`](changelog.d/README.md) with the text in English, German and Spanish;
  the app merges them in under the day they reached `master` (ADR 0023). This file and
  the translations keep the history; parallel PRs no longer conflict here.
- Groups: **New**, **Improved**, **Fixed**. One sentence per item, in the app's own
  wording, with the place in the app ("On the recipe page …").
- Purely technical changes (tests, CI, refactoring) go under **Technical**, briefly, in
  this file only.
- The app shows these files under "News" and as a hint after an update (never
  **Technical**). Items under **New** start with a short title
  (`- **Shopping list**: …`) that the hint lists. Every item under **New** names where
  it lives with `<!-- spot:/path target -->`, or gets a tour (`<!-- tour:id -->`) if it
  needs explaining; on the item in `de.md`, which the app takes them from (CI checks it;
  see `docs/design/README.md`, "News and tours").

## 2026.12.07

### New
- **Set up on the first visit**: On a fresh start, the recipe list asks for your name and
  what you don't tolerate, so the rating fits you right away. Only then the tour is offered.
- **Markets open now**: Markets now say "Open until 20:00", "Closes in 20 min" or
  "Closed, opens tomorrow 08:00" instead of only the raw opening hours, which stay below.
  Tap "Load markets nearby" once to get this for markets loaded earlier.
- **Accent color**: Under "Settings" → "Appearance" you pick the app's accent color next to
  light and dark: Sage (the familiar green), Blueberry, Plum or Beetroot. The traffic light
  keeps its colors.
- **Notes per market**: Under Markets, each of your markets now has notes for the whole
  household ("lactose-free cream: back left in the fridge"), with who wrote them and when.
  They also show on the shopping list next to the market.
- **Write your own recipe**: Under "Import recipe", "Write your own recipe" opens an empty page
  for a family recipe or something you cook from memory. Type the title, ingredients and
  steps; it is rated like every other recipe. This also works without reading photos.
- **Privacy**: Under "Settings" → "Help and tours" a short page explains what the app
  stores, what stays in your browser, where data goes (for example to Claude when you
  import) and how to delete it. No ads, no tracking.
- **Timers on the lock screen**: In cooking mode, every running timer now shows a ring that
  empties as time runs and closes with a check when it is done. On an iPhone, "Timers on
  the lock screen" (under "Help and tours" or next to a running timer) sets up a shortcut
  once; after that, timers start in the Clock app and show on the lock screen.
- **Print a recipe**: On the recipe page, "Print or save as PDF" gives a clean page
  without buttons: the rating with its reasons as numbered notes, the ingredients with the
  substitute for "Cooking for", the steps, and where the recipe comes from. On the phone,
  choose "Save as PDF" in the print dialog.
- **Shortcuts on the app icon**: If you installed DAOlicious on Android or a computer, a
  long press (or right click) on its icon opens the shopping list, the week plan or the recipe import directly.
- **Fill the week**: In the week plan, "Fill the week" plans a green recipe for every free
  evening, suitable for everyone under "Cooking for". Main dishes come first, and nothing
  from this week or last week comes back. Remove any dish you don't want with its x.
- **Suits instead**: A red or yellow recipe now suggests up to three recipes of the same
  category that suit everyone under "Today for". Red is no longer a dead end.
- **Tolerated it? on the list**: On the recipe list, each recipe shows who of the people
  under "Today for" tolerated it (name with a check) or not (with a cross). In the filter,
  "Tolerated by everyone" keeps only the recipes everyone at the table has had and
  tolerated.
- **Amounts for your table**: The recipe page and the shopping list now give the amounts
  for everyone under "Cooking for", guests included: count guests in with + and −, no
  person needed. Without servings on the recipe you set them once on the recipe page.
  People outside your household now wait behind "More". <!-- tour:heute-fuer -->
- **Tastes on the list**: On the recipe list, a quiet note under a recipe says who at the
  table doesn't like something in it ("Robin doesn't like olives"). The new filter
  "Everyone likes it" shows only recipes without them. The traffic light stays the same.
- **Markets on the map**: Under "Shopping list" → "Choose markets" a map shows the
  markets. Move it anywhere, tap "Search this area" and mark a market right from its pin.
  Kaufland, Penny, Netto, Norma, Globus, Manor, Landi and other chains are found too.
- **Cooking mode**: On the recipe page, "Cook step by step" shows one step per screen in
  large type, with what the step needs and its substitute. Tap a time like "10 minutes" to
  start a timer; the screen stays on while you cook, also offline.
- **Roadmap**: Under "Settings" → "Help and tours" you see at a glance which features are
  planned, being built and already live, with a tag where something waits for a decision.
- **Passkey sign-in**: Everyone now signs in with their own passkey (Face ID, fingerprint
  or device PIN) instead of the shared password. Under "Settings" → "Access" you set up your
  account, invite others with a link and add more devices. There you also say which person
  you are, so "Cooking for" starts with you, and create your own token for the browser
  extension. The shared password is gone. The shopping list shows who added what. Someone
  new lands right on their own settings to set what they can eat.
- **Share recipe**: On the recipe page, the share button next to the heart sends the recipe
  as text to WhatsApp, Messages or Notes, or copies it. The ingredients already carry the
  substitutes for the people you cook for, and the traffic light is named at the top.
- **Week plan**: The new "Week" tab shows the week day by day. Tap "+ Recipe" on a day or
  "Add to week plan" on a recipe page; each dish keeps the people chosen under "Today for"
  and shows their traffic light. "Add the week to the shopping list" puts everything from
  today on onto the list in one tap, with substitutes and amounts added up. <!-- tour:woche -->
- **Set up sharing**: Under "Import recipe" → "Share from Instagram, TikTok & co." and in
  "Help and tours", an illustrated guide for your phone shows step by step how to add
  DAOlicious to the home screen and send recipes to it from other apps. On iPhone it shows
  the quick way with a copied link and a shortcut for the share menu.
- **Live shopping list**: When someone ticks something off in the shop or adds to the list,
  you see it on your phone right away, without reloading. While you type, the list waits.
- **Fructose and sorbitol**: In the settings each person can now also pick fructose and
  sorbitol under "Allergies and more". Recipes with apple, pear, mango, honey, stone fruit or
  dried fruit then show it, and honey gets maple syrup as a substitute.
- **Tolerated it?**: At the bottom of the recipe page you note after cooking whether each
  person tolerated the dish, with a short note if you like ("half a portion was fine").
  The answer stays with the recipe; the traffic light stays the same.
- **Recipes in Zurich and Bernese German**: If the app speaks Züritüütsch or Bärndüütsch,
  title, ingredients and method are now in your dialect too, with Swiss terms such as Rahm
  or Rüebli. "Show original" on the recipe page brings back the source text.
- **Tastes**: Under "Settings" you note per person what they don't like, e.g. olives or
  coriander. The recipe page then shows "Robin doesn't like olives" with the line from the
  recipe; the traffic light stays the same.
- **Offline**: Recipes you have opened, your favourites and the shopping list now also
  open without a connection. In the shop you tick items off without reception; the app
  syncs as soon as you are back online.
- **Favourite markets**: Under "Shopping list" → "Choose markets" you load Migros, Coop,
  Denner, Aldi, Lidl and other supermarkets near you and mark your markets with the heart.
  They then appear on the shopping list with opening hours and a link for directions in
  your maps app.
- **Substitutes on the shelf**: When the shopping list has a swap such as oat milk, your
  markets show which own brand has lactose- or gluten-free products, for example "aha!" at
  Migros or "Free From" at Coop.
- **Sharing**: On the shopping list, the share icon at the top right puts it all in one
  place: send via WhatsApp, Messages or any other app, copy as text, or send to Bring!.
- **Bring!**: On the shopping list, "Send to Bring!" sends the open items to the Bring!
  app, with swaps instead of originals. The app creates a secret link for this that you
  can turn off at any time.
- **Diet and allergies**: Under "Settings" you choose for each person what they eat
  (everything, pescatarian, vegetarian, vegan) and what they cannot have: gluten, milk
  protein, egg, nuts and all other major allergens, also pork or alcohol. Traffic light and
  swaps follow these choices. Takes effect with the next update.
- **Feedback**: Under "Settings" → "Feedback" you report bugs or ideas right from the
  app. They go straight to the development to-do list.
- **Search recipes**: Above the list you find recipes by title or ingredient, as you type
  and even with typos ("potatoe" still finds the potato gratin).
- **Filters and sorting**: Under "Filter" you show only recipes ready in 30 or 60 minutes
  or your favourites, and sort by best fit, A to Z or quickest. Active filters sit below
  the search and disappear with one tap. Every row shows the total time.
- **Favourites**: On a recipe, mark it with the heart. The list then shows the heart, and
  the "Favourites" filter shows only these.
- **Categories**: When importing, the app suggests categories such as soup, main course or
  dessert. On a recipe you change them and add your own. Tap a category to see all recipes
  in it; under "Filter" you can pick one too and sort by "Newest first".
- **Your own note**: Below the method you write down what you changed or will do
  differently next time. Search also finds words from the note.
- **Your own photos and videos**: On a recipe, add your own photos under "Photos and
  videos"; the app shrinks them before uploading. YouTube and Vimeo videos play right in the
  recipe, only once you tap; other links open in a new tab.
- **Delete recipes**: At the bottom of a recipe you delete it. Right after, "Undo" brings it
  back, and on the recipe page that still works for seven days.
- **Edit recipes**: At the bottom of a recipe, "Edit" lets you change the title,
  ingredients, steps and times. The recipe is then rated again; fetching it from the source
  no longer overwrites your changes.
- **Filter by diet**: Under "Filter" → "Diet" you show only pescatarian, vegetarian or
  vegan recipes, as written.
- **Recipes from a photo, PDF or text**: Under "Import" → "Photo or PDF" take a picture of
  a cookbook, a note or handwriting; the app reads the recipe. You check and fix the
  title, ingredients and steps, then it gets rated.
- **From Instagram and TikTok**: A link to a post, or its caption under "Paste text",
  becomes a recipe, with the same check page.
- **Share to DAOlicious**: On Android the installed app shows up as a share target. For
  iPhone, "Import" explains how a shortcut does the same.
- **Recipes in English and Spanish**: Title, ingredients and method appear in your
  language, and so do ingredient and substitute names under "Why this rating?" and on the
  shopping list. On a recipe, "Show original" shows the German recipe. In Swiss Standard
  German and the dialects it says Rahm instead of Sahne. New recipes are translated on
  import, existing ones with the next update.
- **Recipes from almost any site**: Under "Import" the app now accepts links from
  Chefkoch and most other recipe sites. If it finds no recipe on a page, it tells you.
- **Install as an app**: "Add to Home Screen" in your browser puts DAOlicious on your
  phone with its own icon and opens it without the browser bar.
- **News**: After an update the recipe list briefly shows what's new; everything is under
  "Settings" → "News", where you can also turn the hint off. A short tour can show you
  new features, and on your first visit a five-step tour walks you through the app.
- **Multilingual**: The app speaks German, English and Spanish and picks your browser's
  language. Choose your own under "Settings" → "Language"; "Advanced" also offers Swiss
  Standard German, Zurich German and Bernese German.
- **Shopping list**: On a recipe, "Add to shopping list" puts every ingredient on the
  list, matched to "Cooking for". Anything someone can't tolerate goes on as its
  substitute ("lactose-free cream instead of cream, for Robin"). Tick items off under
  "Shopping", add your own, and copy the list as text into Bring!, WhatsApp or your
  supermarket's app. The text keeps the notes ("no known substitute, for Marvin"). Recipes
  with an old rating show a note on the list; add them again from the recipe page.
  <!-- tour:einkauf -->
- **"Cooking for"**: Above the recipe list, tap who is eating today. Rating, filter and
  substitutes follow exactly these people. <!-- tour:heute-fuer -->
- **Groups**: Create groups like "Household" under "Settings" and make one the default.
  Today's choice lasts until tomorrow morning, then the default group is back.
- **Guests**: Having someone over? Under "Cooking for", "+ Guest" adds another person in
  seconds who counts right away.
- **Dark mode**: The app follows your phone's setting; under "Settings" you can also
  pick light or dark for good.
- **Tick off while cooking**: On the recipe page, tap an ingredient or a step to tick it
  off; it is struck through so you see where you are. The ticks stay on your device only
  and are gone when you leave the recipe.

### Improved
- With very large text (font size up to 200 % on the phone), pages no longer scroll sideways:
  buttons, switches and the tabs on "Settings" and "Roadmap" wrap instead. In dark mode the map
  credit under Markets is readable again, and screen readers name roadmap entries as they appear.
- While the app is being updated, your taps are no longer lost: links and buttons wait for it and then go through, and a thin line at the top shows that something is on its way. Updates now also wait for a pause in your use.
- In cooking mode, long steps are split into short parts of one or two sentences, each on
  its own screen ("Step 4 of 4 · part 2 of 3"). Remarks such as "Note: makes 12 pieces"
  move into a small note below the step.
- One kind of guest: "Add guest" under "Cooking for" counts a guest for the amounts. If
  the guest has an intolerance, an allergy or a diet such as vegetarian, add it in the same
  sheet; a name is optional.
- The app opens faster after a pause: instead of starting from scratch it now wakes up where it fell asleep, and the check for outdated ratings after an update waits a minute and gives way to your taps.
- On the "Roadmap" page, "Planned" now lists every idea: the best eight open, the rest behind "more ideas".
- Under "Settings" → "Help and tours" the bottom line shows which version of the app is
  running, and leads to "News".
- After an update, "Show me" in the note on the recipe list walks you straight through the
  new features; "All news" is one tap away in the note and in every step.
- On large screens the recipe list uses the width and shows more recipes side by side.
- Collapsed sections open and close smoothly, and chips and icon buttons give a little
  when you tap them. With "Reduce motion" switched on, nothing moves.
- Ratings follow every update on their own, so "Re-rate all" is gone. "Re-rate" fetches a
  single recipe fresh from its source and sits quietly next to "Original".
- On the recipe page, the total time now shows once, at the top. The line "Rated for" on
  the recipe page and the list is gone: the "Cooking for" chips right below already say it.
- In the cooking mode, the last step asks "Tolerated it?" for everyone under "Cooking for"
  who has not answered yet: one tap on Yes or No, and you land on the recipe page with the
  answer.
- In cooking mode, a timer now opens large when it starts or when you tap it: a big ring
  with the time in the middle, readable from across the kitchen, +1 minute, and your other
  timers below. In the last minute it turns warm; when it's done it closes with a check and
  a little steam.
- Empty pages and error messages show a small drawing (a pot, a bowl, a basket, a map),
  and ticking something off or flipping a switch now lands with a soft little bounce.
- On your first visit, the recipe list and recipe page show once that "Suits" means tolerated
  according to the list and you test your own threshold. "Got it" hides it for good; it stays
  under "How we rate" next to the traffic light.
- Under "News", features with a tour now come first, so "Show me" is right at the top.
- On the shopping list, "Open in Bring!" now works with a single tap; the secret link is
  created on the way.
- After an update the app re-rates stored recipes on its own when knowledge or rules
  changed. You no longer need to tap anything for this.
- On the recipe page, "Add to shopping list" is no longer the main button for recipes that
  don't fit (red): it stays there as a quiet button instead of inviting you to cook.
- On the recipe page, the traffic-light box now shows one line per problem ingredient:
  why it is a problem and what you can do (substitute, leave out or no substitute).
- The ingredient list marks problem ingredients, with the substitute or a hint right below.
- In Settings, "Add group" is now collapsed like "Add person" until you need it.
- Substitutes now only count for what they actually solve: lactose-free crème fraîche
  helps with lactose, but not with histamine. Takes effect with the next update.
- Dairy is also recognised in compound names (low-fat quark, clarified butter, coffee
  cream), as are lines like "2 tsp, level chicken stock powder" or "0.7 litres red wine".
  Takes effect with the next update.
- Histamine is also recognised in compound ingredients: vegetable stock, cherry tomatoes,
  dried yeast, red wine and other alcoholic ingredients. Takes effect with the next update.
- Aged cheeses (Parmesan, Gouda, feta, Camembert …), tomato paste, peanut butter and
  plant drinks (soy drink, oat drink) now get their histamine rating from the list.
  For red wine the app suggests grape juice. Takes effect with the next update.
- Import recipes with the "+" at the top of the recipe list. The navigation only shows
  places (Recipes, Shopping, Settings) and stays active on recipe and import pages.
- A new look like a phone app: navigation at the bottom, large titles, calm lists with
  the recipe photo and the rating right under the title.
- The rating speaks plainly ("Suits", "With changes", "Doesn't suit") and the recipe
  page shows right away which ingredient to swap for what, or what rules it out.
- By default the recipe list shows only what suits you; "All" is one tap away.
- Clearer empty states and error messages with a next step.
- On tablet and desktop the app uses the width: recipes as a photo grid, the recipe page
  in two columns with the ingredient list alongside.
- Tidier settings: switch on "Histamine intolerance" and "Lactose intolerance" per
  person; fine-tuning appears indented only when it matters, and "Add person" is
  collapsed. All texts in the app are shorter and consistent.
- The note on how we rate no longer sits at the bottom of every page, but under
  "Settings → How we rate", linked from every recipe page.
- The rating is now called "Suits", "With changes" and "Doesn't suit". That also covers a
  vegetarian or vegan diet, where "tolerated" sounded wrong.
- Meat, poultry and sausage now have swaps too: firm tofu, chickpeas, soy chunks, seitan
  or vegetarian sausages. Where the ingredient doesn't carry the dish, leaving it out is
  enough; for fish the app still says plainly that the recipe doesn't suit. Takes effect
  with the next update.

### Fixed
- "Show me" in the note about what's new now always walks you through the new features,
  one step each, instead of only opening the news.
- In the "Who else is eating today?" sheet, + and − (and the other taps inside it) no
  longer close the sheet.
- Closing the "New" card during a tour no longer starts the tour over, and reloading the
  page ends a tour quietly instead of bringing it back.
- The shopping list now names the same substitute as the recipe page: one that works for
  everyone under "Cooking for". Lactose-free cream no longer lands on the list for someone
  with a milk allergy, and the note "for …" names only people the substitute really helps.
- Tours keep going when you do what a step says: tapping a "Today for" chip during the tour
  no longer starts it over from the first step. And after the first tour, started from the
  settings, the recipe list shows what's new again after the next update.
- Fish is now rated as fish: a salmon or cod fillet no longer counts as a meat fillet. Tuna,
  mackerel and herring stay high in histamine whatever the cut, smoked, salted and pickled fish
  (smoked salmon, matjes, rollmops, anchovies) count as high, and fresh fish without its own
  entry counts as "depends on freshness".
- The shared link that opens the shopping list in Bring! now survives a restore from the
  daily backup, so it keeps working for everyone who already uses it.
- Vegan stays vegan: if "cheese with animal rennet is OK" was still on from an earlier
  vegetarian setting, recipes with animal rennet no longer count as fitting.
- Under "Shopping list" → "Choose markets", "Load markets nearby" works again: when
  the map service is busy, the app asks other servers instead of giving up.
- On the recipe page, the per-person rating shows the right dot colour again.
- More protection for the password: after ten wrong attempts within 15 minutes the app
  accepts no more from that device for a quarter of an hour (the extension too).
- Tapping "Cooking for" no longer visibly reloads the page.
- Switches have a visible knob again and clearly read as on or off.
- No more flicker: saving, "Cooking for", re-rating and importing no longer reload the
  page, the scroll position stays, and the import status updates quietly. "Saved." shows
  as a short note at the bottom.

### Technical
- Deploys build the image first, then wait for 2 minutes without page use (at most 15, `/ops/status` `timings.lastRequestAt`) and skip when master has moved on; the service worker retries pages and form posts on 502/503/504 for up to 45 s.
- Golden set of verdicts: example recipes with the expected traffic light and reasons for
  ten audiences, from ingest through the stored flags to the runtime rule.
- `/ops/status` reports server time per page area (median, p95, max, slow requests); the 6-hourly ops check flags areas with p95 over 3 s and the deploy smoke test times the sign-in page.
- Food trait names (allergens, diet traits) are defined in one place (`TraitText`); a test
  makes sure every trait has a word in every UI language.
- Recipes store their number of portions (`servings` column from schema.org `recipeYield`
  or the draft); older web recipes get it read in small batches at startup
  (`daolicious_ingest.servings`, after the re-rating).
- The backup and the restore script read the data files from one central list; a test
  makes sure every new file store is in it.
- Setup guide for sharing at `/anleitung/teilen` (`ShareGuide`, `GuideArt`, `css/guide.css`):
  device from `?geraet=` or the user agent, drawn SVG steps, no screenshots or logos.
- Service worker and offline sync (ADR 0017); criteria for native apps (ADR 0018).
- Repository presentation for the public repo: README with screenshots and badges,
  contributing guide, security policy, code of conduct, issue and pull request templates;
  hosting details moved to `docs/hosting.md`.
- The review agent turns on GitHub auto-merge for approved PRs whose checks are still
  running, instead of waiting for them.
- Re-rating after updates: fingerprint of the rating rules per row (`rules_stamp`),
  `daolicious_ingest.rerate` at startup (ADR 0019).
- CI runs in full on every push and pull request, drafts included, on standard runners
  (free now that the repo is public); up to 10 open automation PRs at once.
- The rating knows diets and allergies (14 EU allergens, meat, pork, alcohol), not yet
  configurable in the app (ADR 0007, rating version 4).
- Preparation for a public repo: the full SIGHI list comes from a private data repo at
  deploy time; demo and tests use a small excerpt (ADR 0016).
- Flags in the import remember their recipe line (`canonical_name`), so the substitute is
  assigned to the right ingredient (rating version 3). Older recipes count as an old
  rating and keep working; "Re-rate all" brings them up to date.
- Move to .NET 11 and C# 15 (packages, container images, CI); the .NET version now lives
  in one place.
- Health check `/healthz` and a smoke test after every deploy: a version that does not
  start is no longer shipped silently.
- Weekly dependency updates (Dependabot), Python lockfile, setup hook and repo skills for
  the agents, this changelog.
- Architecture docs with decision records (ADRs) and automated architecture rules in CI,
  so the code stays tidy as it grows.
- Design system (`docs/design/`, catalog at `/design`) and the `ui-design` skill; UI PRs
  are reviewed with screenshots (phone and desktop, light and dark).
- Development agents do several tasks one after another per run instead of just one.

## 2026.12.06

### New
- **Online**: The app runs online at daolicious.fly.dev, protected by a password.
- **People**: Everyone has their own profile with their intolerances. At the top of the
  app you choose who the rating is for; "Everyone together" shows the strictest rating.
- **Background import**: Recipes load in the background, with a progress display.
- **Use matters**: The rating considers how an ingredient is used (e.g. butter for frying
  rather than in the dough).
- **Extension online**: The Chefkoch extension talks directly to the online app.

### Improved
- Borderline cases of whether an ingredient carries a dish are decided more precisely on
  import.

### Technical
- Automated development by agents with review and guardrails.

## 2026.06.29

### New
- **Photo and times**: The recipe page shows the recipe photo and the preparation times
  (including resting time).
- **Lactose-free substitutes**: Suggestions for every fresh dairy product.
- **Safari**: The browser extension also runs in Safari.

### Fixed
- Duplicate quantities on ingredients.
- Sour cream is recognised as containing lactose.

## 2026.06.15

### New
- **Browser extension**: It shows the rating right on chefkoch.de.
- **Preparation**: The recipe page shows the preparation steps.
