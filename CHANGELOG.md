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
  the translations keep the history (released fragments are folded in now and then with
  `scripts/fold-changelog.sh`); parallel PRs no longer conflict here.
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

## 2026.12.19

### Improved
- The recipe search shows your recent searches while the field is empty; a tap searches again. They stay on this device. <!-- spot:/ search -->
- When today's dish has a photo, the "Today" card now opens with it, with the meal, time and traffic light on a glass caption. <!-- spot:/ today-card -->
- The recipe list starts with the search and a round filter button, with "For" below it. "Show: Suitable · All" now sits at the top of the filter sheet, and the "Today" card is a plain paper card. <!-- spot:/ filter-sheet -->
- The recipe list now shows photo cards on the phone too, two side by side, with the traffic light on the photo. The title now shares its line with "?" and your profile button, the tab marker slides when you switch, and a round search button sits next to the shrunk tab bar. In the list of people, you come first, marked by a ring instead of "This is you". <!-- spot:/ -->
- The title moves into the top bar as you scroll, and the tab bar shrinks to one round button on long pages; scroll up or tap it to open it again. On a tablet or computer the places now sit in a glass bar on the left. The "?" opens the help for the page you are on, with "Show me" for its tour, and the help can be searched. <!-- spot:/shopping -->
- In "Adapted", ingredients you leave out now simply go from the steps instead of a "leave out" mark at every mention; where a sentence still needs the word, it is quietly struck through. A recipe that would lose three or more ingredients without a substitute, or the broth of a soup, is now "Doesn't suit" and says why. <!-- spot:/recipe/* recipe-dock -->
- A calmer look: buttons and chosen chips are now ink and paper instead of green, so the traffic light is the only loud colour. The top bar no longer sits on a slab; the page fades softly under it. Sheets float as glass, and glass controls light up softly under your finger. <!-- spot:/ import -->
- On the phone the bars at the bottom now float as round glass bars, and glass controls catch the light at their edges and spring a little when you tap them. <!-- spot:/recipe/* recipe-dock -->

## 2026.12.12

### New
- **What is that?** Ingredients a usual supermarket rarely has, such as soba, mirin, galangal or Schmand, now have a small "?" in the ingredient list. A tap says what it is, where to buy it and what to take instead, showing only alternatives everyone you cook for tolerates. <!-- spot:/recipe/* ingredients -->
- **Ingredient icons**: Small drawings beside the ingredients on the recipe page and in the cooking mode help you find the garlic or the butter at a glance. A swapped line shows its substitute. <!-- spot:/recipe/* ingredients -->
- **Metric or US units**: Under Settings → "Language and units" you choose metric or US. Recipes then show amounts in grams and millilitres or in cups, ounces and pounds, and oven temperatures in °C or °F. <!-- spot:/profile measures -->
- **Permissions at a glance**: Settings → App → Permissions shows whether this device lets DAOlicious send notifications and use the camera, and how to change it on the iPhone or in the browser. <!-- spot:/profile permissions -->
- **Test result into your settings**: At the end of a low FODMAP test, the diary suggests a result and you choose: "Went well", "Up to 125 g milk", "A little is fine", "Didn't go well" or "Test again later". Your choice goes straight into the person's settings, so recipes re-rate at once; "Undo" takes it back while the pause runs. The group list then shows the latest result. <!-- spot:/diary diary-phase -->

### Improved
- Saving a checked draft now also runs in the background: you are back on the recipe list right away, "Saving …" next to "+" shows it, and a short note says you can carry on. For US and Indian recipes there is now one choice, "USA, India (cup 240 ml)". <!-- spot:/ import -->
- Importing no longer keeps you on a waiting page: after adding a link, photo or text you are back on the recipe list, where "Reading …" next to "+" shows the import until it is done. Then it says "Recipe is in" or what went wrong, and a device with reminders on also gets a notification. <!-- spot:/ import -->
- Your own recipes take a link as their source too, such as the Instagram post your screenshots come from: on the check or edit page under "Where is it from?", next to the cookbook. <!-- spot:/import -->
- When a translated recipe guessed the wrong measures (an Indian recipe read as British, say), pick the right country under "Measures from" on the check page: the amounts are converted again from the recipe's own lines. The button there is now simply "Save", and open drafts show next to "+" on the recipe list. <!-- spot:/import import-drafts -->
- For histamine, lemon and lime juice drizzled over a salad, dip or vegetables now get sumac as a substitute: the sour spice is well tolerated on the histamine list. Its note says that sumac is of the cashew and pistachio family. <!-- spot:/recipe/* recipe-why -->
- The plant-drink substitutes for buttermilk are now soured with spirit vinegar instead of lemon juice: the histamine list rates lemon as a liberator, spirit vinegar as well tolerated. <!-- spot:/recipe/* recipe-why -->
- **English page addresses**: links in the app now read /shopping, /week or /share. Older links and bookmarks no longer open; on the iPhone, set up the share shortcut again with the guide. <!-- spot:/guide/share share-shortcut -->
- **Histamine tests**: in the histamine test phase the diary now walks a test of one food you type, like the FODMAP tests: three days in rising amounts you set, a day check, a pause and a result that goes onto your own lists ("Tolerates it anyway" up to an amount, or "Does not tolerate it"). Foods with an allergen or a diet you avoid cannot be tested at home. <!-- spot:/diary diary-phase -->
- Butter biscuits (also Guetzli and Sablés) now have a plant swap: vegan butter biscuits, or gluten-free vegan biscuits for anyone who also avoids gluten. A sponge base gets a gluten-free swap too: bake it with a gluten-free flour mix. <!-- spot:/recipe/* recipe-adapt -->
- What you list under "Does not tolerate it" now also covers tomato paste and purées made from it: "tomatoes" counts for tomato paste too, "vanilla" for vanilla pulp. <!-- spot:/recipe/* recipe-why -->
- Sesame sprinkled on top of buns, salads or stir-fries now gets toasted pumpkin seeds as a substitute, which carry neither sesame nor a histamine flag. Sesame paste shares the tahini substitutes, and sesame oil no longer counts as sesame seeds. <!-- spot:/recipe/* recipe-why -->
- **Sturdier iPhone share shortcut**: the setup guide now adds the "URL Encode" action, so shared links arrive whole. If your shortcut is from before, the import page says so after sharing and links to the guide. <!-- spot:/guide/share share-shortcut -->
- For histamine, gherkins, cornichons and other pickled cucumbers in a salad, sauce or dip now get diced fresh cucumber with a dash of spirit vinegar as a substitute. The spiced aroma is missing; where the pickles carry the dish, there is still no swap. <!-- spot:/recipe/* recipe-why -->
- **Units, clearly named**: The choice under "Language and units" now says what it shows: "Metric (g, ml, °C)" or "US (cups, oz, °F)". Imported recipes read cups by where they come from: a British, Australian or Japanese cup is converted with its own size. <!-- spot:/profile measures -->
- **Amounts you can measure**: Scaled amounts now land on steps a scale or jug shows (35 g instead of 37 g), and less than a kilo or litre reads in grams or millilitres (130 g instead of 0.13 kg). <!-- spot:/recipe/* -->
- **Person settings at a glance**: A person's page is now a short list (portion, intolerances, allergies, own experience, diet, taste), each with its current value; tap a row to change it in a sheet, then "Save". Common allergens and diets carry a small icon. <!-- spot:/profile/person/* person-age-group -->
- **Recipes in other languages**: A recipe imported in English or another language (photo, text, post or link) is translated and cups, ounces and °F are turned into grams, millilitres and °C, so every ingredient gets rated. You then read it in your app language as usual. <!-- spot:/import import-photo -->
- One word for everyone in the app: "Other people" in Settings, and the groups explain what they are for: several people you pick with one tap under "Cooking for". <!-- spot:/profile people-list -->
- For histamine, salsa and salsa dip now get the rating the list gives tomato, so recipes with salsa no longer show it under "Not on our lists" in "Why this rating?". Salsa verde and fruit salsas stay apart. <!-- spot:/recipe/* recipe-why -->
- Under "Other people" in Settings, "Add person" adds a person who eats with you now and then, outside the household. <!-- spot:/profile people-list -->
- Settings are tidier: household, people, groups and other households are now one section under your household's name. Groups and other households are one row each with what they hold, and open their own page. <!-- spot:/profile people-list -->
- Recipes imported before the recipe site's categories were kept now get them too, a few at a time in the background. Their plain "breast fillet" or "mince" then counts as the meat the site files the recipe under, without importing it again. <!-- spot:/recipe/* recipe-why -->
- A pinch or a knife tip of a sugar alcohol or of flour now counts with a weight: whoever has "small amounts are fine" for sorbitol or fructans sees such a pinch as small when it is spread over enough servings. The weight is an upper bound, so a pinch never counts smaller than it may be. <!-- spot:/recipe/* recipe-why -->
- Nut swaps now help with histamine too: toasted or ground pumpkin seeds and pumpkin seed butter replace hazelnuts, walnuts, cashews, almonds and peanuts for people with histamine intolerance, macadamia nuts are offered for walnuts, hazelnuts and cashews when tree nuts are fine, and hazelnut butter and nut butter get the seed butters as swaps. <!-- spot:/recipe/* recipe-why -->
- **Instagram recipes from screenshots**: Instagram doesn't hand out the caption of a post. For an Instagram link, the import now says so right away and asks for screenshots of the caption under "Photo or PDF"; the link stays as the recipe's source. <!-- spot:/import import-photo -->
- For histamine, spinach now gets pak choi as a substitute in cooked dishes and lamb's lettuce for raw leaves in salads, both rated well tolerated on the histamine list. Where spinach carries the dish, such as spinach soup, there is still no swap. <!-- spot:/recipe/* recipe-why -->
- Under "Adapted" the steps now say so too when an ingredient is left out: "Chop the garlic" gets a small "→ leave out" mark, on the recipe page and in cooking mode, just as substitutes get theirs. <!-- spot:/recipe/* recipe-cook -->
- **"How was it?" in one list**: Each substitute you cooked with is now a row right below the people in "How was it?", with the question "Did the substitute work?" under its name, instead of a block of its own. <!-- spot:/recipe/* recipe-stars -->
- For histamine, strawberries, banana, pineapple, kiwi and orange used as a topping, in muesli or in baking now get substitutes the histamine list rates as well tolerated: blueberries or blackberries for strawberries, blueberries or grated apple for banana, redcurrants or blueberries for kiwi, and apple for pineapple and orange. Where the fruit carries the dish, as in a strawberry tart or banana bread, there is still no swap. <!-- spot:/recipe/* recipe-why -->
- Settings now read like the settings of your phone: every row has a small icon and shows its current value, and Language, Appearance and "How we rate" open as a sheet right where you are. A choice keeps the sheet open, so you see the change at once; × closes it. <!-- spot:/profile text-size -->
- For histamine, wine, sherry, cider and balsamic vinegar in dressings and marinades now get spirit vinegar as a substitute, the vinegar the histamine list rates best. Where the vinegar carries the dish there is still no swap. "Balsamico di Modena" is now also recognised as balsamic vinegar. <!-- spot:/recipe/* recipe-why -->
- What the adapted recipe changes is now in one place: tap the line below the switch ("1 ingredient replaced, 2 ingredients left out") to see which ingredients were replaced or left out and which steps changed. The left-out ingredients no longer always stand under the list. <!-- spot:/recipe/* recipe-adapt -->
- **Tolerated right under "Why?"**: When a recipe says "Unchecked" because of an ingredient we have no data on, tap it under "Why?" if the person has eaten it before without trouble. It goes onto their "Tolerates it anyway" list and no longer counts for them. <!-- spot:/recipe/* recipe-why -->
- **Plain language for substitutes**: With "Texts: Simple", the substitute sheet and the short hints next to an ingredient, in cooking mode too, now say what to do in everyday words, e.g. "Leave it out" or "use 1.5 times as much". <!-- spot:/profile plain-language -->
- Gluten-free bread and rolls as a substitute now remind you on a low FODMAP diet to check the label: some kinds contain inulin, chicory fibre or legume flour. The swap stays available, as it is often the only bread substitute. <!-- spot:/recipe/* recipe-why -->
- When a recipe's title names no meat but the recipe site files it under one, such as "Poultry", a plain "breast fillet" or "mince" in its ingredients now counts as that meat, for recipes imported from now on. Pork, red meat (alpha-gal) and diets guess less often. <!-- spot:/recipe/* recipe-why -->

### Fixed
- Rye wholemeal bread and flours such as rye, barley or oat wholemeal flour no longer count as wheat for a wheat allergy; rye bread still asks you to check the label, and mixed bread stays wheat.
- Vegetable bouillon no longer says "may contain meat", "1 Pack Blätterteig" is read as a pack of puff pastry, and nori sheets are recognised however they are spelled ("Nori-Blätter", "Nori Blätter"), so their histamine rating and swap apply.
- Ingredient names the lists do not know keep the recipe's own capitals: "Gerösteter Sesam" instead of "Gerösteter sesam".
- Recipes with only a few steps judge their ingredients more fairly: an empty step was counted after the last one, so an ingredient used in every step of a three-step recipe looked less important than it is. In pancake batter, for example, the milk now counts as part of the dish.
- Scanned apple sauce, compote, passata, tomato paste and canned tomatoes now count as cooked, so "cooked is fine" for a pollen allergy applies to them in the scan answer too. Products scanned before keep their old answer until they are looked up again.
- Beef, lamb and poultry sausages now say "check the label" for pork, because casing and fat often come from pork; Wienerli, Kalbswienerli and Brät are recognised too.
- **Sharing through the iPhone shortcut**: when a share arrived without a link, the import page opened blank. It now finds the link even when the shortcut splits it, and otherwise says that nothing arrived and what to do.
- Suggestions for guests, the dish vote, "Surprise me" and the nutrient tips in the diary now offer a dish with a known swap before one with an unchecked ingredient, and the tips mark those as "Unchecked".
- Gingerbread, Pfeffernüsse, Printen, Magenbrot and Spekulatius now say that they may contain salicylates from their spices, and ginger biscuits count as rich in salicylates. Pfeffernüsse are no longer taken for nuts, and Honigkuchen is recognised as a bake with flour.
- Veal sausages no longer count as pork-free: a veal bratwurst usually also contains pork bacon and milk, so the recipe asks you to check the label, and a St. Galler Bratwurst always contains pork and milk.
- Importing a recipe link no longer ends with "That didn’t work, check the connection" although the import ran: the app now opens the import's progress as it should. Instagram links shared from the app (`instagram.com/share/…`) also find their post now, so the recipe in its description can be read.
- Skewers, toothpicks, kitchen twine, baking paper and foil in a recipe's ingredients are no longer "Unchecked": nobody eats them, so they never make a recipe uncertain.
- Black pepper and ginger now count as rich in salicylates, as in the classic salicylate lists. Where they only season a dish, "Why?" suggests leaving them out; pink and Sichuan pepper are other plants and stay unmarked.

### Technical
- Knowledge base: checked whether pink pepper should be flagged for cashew and pistachio allergy; the sources show only skin-test co-sensitisation, so it stays unflagged and the decision is documented with its sources.

## 2026.12.11

### New
- **Your photos on the recipe**: Your own photos now belong to the recipe: pick one as the recipe picture and it shows on the recipe page and in the list. A recipe without a picture asks for a "Photo of the finished dish" at the end of cooking mode. Your photos sit in a strip under the title and open full screen to swipe through. Under "⋯" → "Add photo" you can attach a photo to a step too, and the step's camera mark opens it. <!-- spot:/recipe/* recipe-more -->
- **One pot, two portions**: When an ingredient concerns only some of you and goes in late, its "Why?" offers to take their portion out before that step, with a substitute just for them or without it. The others eat the original; never for allergies. <!-- spot:/recipe/* recipe-why -->
- **The list learns your way through the store**: The order in which you tick things off teaches the shopping list how each store is laid out, offline too. Next time the items come in that order, one after the other, for everyone in the household. In an item's sheet you can also note its aisle, and items of one aisle stay together. A store you have not walked yet starts with fruit and vegetables and ends with chilled and frozen food. <!-- spot:/shopping shop-move -->
- **Test one group, day by day**: In the low FODMAP test phase, "Start next test" in the diary walks one food over three days in rising amounts: today's amount with one tap on "Eaten", then "How did it go after the test?" before the next amount, and a break of three days at the end. Medium or strong complaints stop the test. <!-- spot:/diary diary-phase -->
- **Appetite per person**: On a person, "Portion" now has "Rather little · Normal · Rather a lot". Amounts on the recipe, the week plan, the shopping list and the costs count about a quarter less or more for them. <!-- spot:/profile people-list -->
- **Anything else involved?**: In the diary, each day can be marked with alcohol, painkillers, exercise, period, stress or being sick, also from the complaint sheet. Meals of a marked day don't count for the hints and suggestions, and the report shows the marks. <!-- spot:/diary diary-day-marks -->
- **Buckwheat**: A person can now avoid buckwheat on its own, under "All" in the "Other" group. Buckwheat is gluten-free and no EU label allergen, so "gluten" does not cover it. Flour, groats, soba and pizzoccheri count, galettes and blinis count as "check the label", and millet, rice flour and rice noodles are offered as substitutes. <!-- spot:/profile -->
- **Wheat allergy**: A person can now avoid wheat on its own, under "All" in the "Other" group. Unlike gluten, it leaves rye, barley and oats allowed but flags spelt and other kinds of wheat as well as gluten-free wheat starch; rye bread counts as "check the label", and the gluten-free swaps solve it too. <!-- spot:/profile -->

### Improved
- "Original" and "Adapted" switch at once, right on your phone and also offline: the page stays where it is. Recipes that suit you only when you leave something out now have the switch too, with the left-out ingredients named below the list. <!-- spot:/recipe/* recipe-adapt -->
- Ticked ingredients on the recipe page now get a tick instead of being struck through, and a line above the list says how many are ready ("2 of 5 ready") with "Untick all" next to it. <!-- spot:/recipe/* ingredients -->
- The recipe page is calmer: the rating box shows only the verdict until you tap it, "How was it?" opens on a tap too (and stays open while you answer), and under "Adapted" ingredients you should simply leave out no longer stand in the list but are named once below it ("Left out: garlic"). <!-- spot:/recipe/* recipe-why -->
- "Adapt steps and times too" is gone: the first time you open "Adapted", steps and times are rewritten for the substitutes by themselves and show right away, each change marked with its reason. You can still stop using that version. <!-- spot:/recipe/* ingredients -->
- The ingredients no longer show "Recipe: 4 servings": amounts scale by themselves. If a recipe states its servings wrongly, correct them under "⋯" → "Correct servings". <!-- spot:/recipe/* recipe-more -->
- On the recipe page, the choice of who eats along now sits above the rating, because it also sets the amounts. The rating box shows the verdict in one sentence; own experience, small amounts and background open under "Details". The line per person only names the people eating along, no longer every saved guest. <!-- spot:/recipe/* recipe-why -->
- Almond and cashew butter now have a substitute for a nut allergy: sunflower seed butter, or pumpkin seed butter as a second choice. What you list under "Does not tolerate it" now also covers a paste or butter made from it: "sunflower seeds" counts for sunflower seed butter too, "almonds" for almond butter, and the recipe suggests pumpkin seed butter instead. <!-- spot:/recipe/* recipe-why -->
- For histamine, rice flour now gets the rating the list gives rice, so recipes that bake with it no longer show it under "Not on our lists" in "Why this rating?". <!-- spot:/recipe/* recipe-why -->
- Calmer lists: a recipe card shows only photo, title, verdict and time; why, taste notes and "Tolerated it?" wait on the recipe page. On the shopping list a line no longer repeats the market its group is headed by. The week has one "+" per day for recipe, occasion and guests, the diary keeps report and month review behind "⋯", and the allergy card's language is one picker. In the settings, accent colour, text size and texts wait behind one line, and how-to hints such as "Tap ingredients to tick them off" show once. <!-- spot:/week plan-add -->
- **Complaints on marked days**: When complaints came on the days of one mark, such as stress, clearly more often than otherwise, the diary hints now say so ("Stress: on 4 of 5 days"), and the monthly review lists the marked days. <!-- spot:/diary diary-hints -->
- Sugar alcohols (isomalt, maltitol, xylitol, lactitol, sorbitol) are now weighed per serving: whoever has "small amounts are fine" for sorbitol sees a few grams spread over many servings as small, and a personal limit in grams applies to them too. <!-- spot:/recipe/* recipe-why -->
- The recipe page now opens with the photo, up to the top edge, also on tablet and computer. Back, save and "⋯" float on the photo as round buttons, and the app bar stays out of the way. <!-- spot:/recipe/* recipe-more -->
- **A shorter recipe page**: The traffic light says it in one sentence; tap an ingredient's name, or the "i" on its line, for the reason and the substitute. "Original · Adapted" now sits on top of the ingredients, time and categories share one row, and "Add to list" and "Plan it" sit side by side. <!-- spot:/recipe/* recipe-why -->
- Sugar is now suggested for the sugar alcohols isomalt, maltitol, xylitol and lactitol, in an amount that matches their sweetness (half as much for isomalt), and sulphured dried fruit gets the unsulphured kind as a substitute. <!-- spot:/recipe/* recipe-why -->
- **Allergy card for you first**: The allergy card now starts with you. Add others with “For”; each person gets a section of their own, and “Cooking for” stays as it is. <!-- spot:/eating-out kitchen-card-for -->

### Fixed
- **No sun in cooking mode**: The sun in the top bar is gone. It only said that the screen stays on, which cooking mode simply does, and it looked like a light/dark switch.
- Page moves look smoother: on wide screens the previous page now slides all the way to the window's edge instead of vanishing early, and on phones the tab bar and the recipe page's bar take turns instead of overlapping for a moment.
- Opening a recipe from the list and going back moves more smoothly: the photo no longer shows twice while it grows, it stays in view on the way back, the page no longer slides diagonally, and the list comes back where you left it.
- On a wide screen the filter sheet now scrolls when it is taller than the window, so "Show recipes" stays in reach.
- A substitute in a baked or cooked line now counts as cooked too, so "cooked is fine" for a pollen allergy also applies to it: apple sauce instead of egg in a cake no longer counts as raw apple.

### Technical
- Native app, stage 2a: the app API's contract records moved into the shared runtime library together with its JSON settings and route prefix, so the server and the coming app share one shape; a snapshot test pins every request and answer of `/api/app/v1`.
- The import now notes per ingredient line at which step it goes in and whether one portion can be kept without it (taken out of the pot, its own small dish, or served without), as the base for "take one portion out" (ADR 0076). No visible change yet.

## 2026.12.10

### New
- **Choose what you use**: under Settings → Areas you can switch off week, shopping, costs, eating out, diary or nutrition. What you don't use disappears from the tabs, the recipe page and the news; your entries stay. Rating and substitutes are always on. New households are asked at the first start. <!-- spot:/profile/areas areas -->
- **Photo shelves**: The top of the recipe list now shows large photo cards in a few rows you swipe sideways (fits today, quick, in season, cooked lately), each with its time and traffic light on the photo, plus the categories as photo tiles; the chevron opens the full list with that filter. <!-- spot:/ shelves -->
- **Good days count too**: In the diary, “No complaints” under a day records it as a good day. Meals now count as without complaints only on such days or days with complaints logged; days without either are no longer read as good days, and the hints say how many meals that leaves out. <!-- spot:/diary diary-hints -->
- **Cooked is fine for pollen**: With a pollen allergy you can now switch on "cooked is fine" for the person under the allergies. Apple cake then fits, an apple in a muesli still does not; a line counts as cooked only when every step heats it. Celery, carrot, soy, nuts and spices always stay marked, and "Why?" names the cooked lines. <!-- spot:/profile -->

### Improved
- For histamine, garam masala now gets a home-made blend of coriander seed, cardamom, cinnamon and cloves as a substitute, and nori sheets get cucumber strips for rolls: the histamine list rates every part of these as well tolerated, unlike pepper, cumin and nori. <!-- spot:/recipe/* recipe-why -->
- **Calmer first screens**: "Cooking for" is now one pill next to "Suitable · All" and in the traffic light of a recipe; a tap opens every choice, guests included. The "Good to know" card is gone from the list and recipe page; "no medical promise" stays under "How we rate". <!-- tour:heute-fuer -->
- For histamine, lemon and lime juice in dressings and marinades now get spirit vinegar as a substitute instead of only "leave out": it is sour without the citrus, which the histamine list rates as a liberator. <!-- spot:/recipe/* recipe-why -->
- **Filters that show what they find**: In the filter sheet every choice shows how many recipes it leaves and the button says "Show 12 recipes"; the order and the active filters sit right above the list, and the search row slides away while you scroll down. <!-- spot:/ filter-sheet -->
- In the cooking mode, swiping sideways to the next or previous step now works reliably on the iPhone, anywhere on the screen, and on a laptop with two fingers on the trackpad. <!-- spot:/recipe/* recipe-cook -->
- Without milk, Schmand and crème fraîche in sauces and bakes now get a plant swap too: oat or soy cooking cream, as for sour cream. <!-- spot:/recipe/* recipe-adapt -->
- **Tolerated it? the next morning**: the morning after eating out, the Today card asks about each dish from the restaurant that has no answer yet. One tap answers it, and the answer shows on the restaurant's page. <!-- spot:/ today-card -->
- **Calmer loading**: Photos fade in once and are simply there when you come back, a changed filter keeps the old recipes in view until the new ones arrive, and while a recipe is imported or a photo is read you see its outline instead of a running bar. A toast with "Undo" waits while your finger is on it. <!-- spot:/ filter-sheet -->
- **Calmer recipe page**: Sharing, your note, "How was it?", printing, the original, editing and deleting now sit behind "⋯" top right; the page keeps shopping, planning and cooking. <!-- spot:/recipe/* recipe-more -->
- **Set a timer on its ring**: In the cooking mode a time in the step now opens the large timer already set: drag around the ring to change it, it says when it will end ("ends at 12:28"), then start it. The clock at the top sets a timer the step does not name. <!-- spot:/recipe/* recipe-cook -->
- **Jump bar on the recipe page**: On the phone, the tab bar makes way on a recipe for a floating bar with the rating, Ingredients, Steps and Cook. A tap takes you straight there, and the bar shows where you are. Back on the recipe list, the tab bar returns. <!-- spot:/recipe/* recipe-dock -->
- **Photo first**: On the recipe page the photo now fills the top, reaches up under the top bar on the phone and fades into the page, with the title on it. Until the photo appears its place already shows the dish's colour, and a recipe without a photo gets a calm drawing. <!-- spot:/recipe/* -->
- **Softer shapes**: Buttons, search and chips are fully round, cards and sheets have larger, matching corners, and grouped content such as the ingredients sits on a soft card. <!-- spot:/recipe/* -->
- Biscuits, Swiss "Guetzli", butter biscuits, ladyfingers and zwieback now get a gluten-free substitute, so a cheesecake base or a tiramisu shows "With changes" for anyone avoiding gluten. What the gluten-free product still contains (butter, egg) stays marked. <!-- spot:/recipe/* recipe-adapt -->
- Sulphites and sugar alcohols are recognised by name: "sodium metabisulphite", "contains sulphites", sulphured dried fruit and E 220 to E 228 count as sulphites, unsulphured dried fruit no longer does, and isomalt, maltitol, xylitol (birch sugar) and lactitol count for the sorbitol setting. <!-- spot:/recipe/* recipe-why -->
- **Cooked instead of raw**: If cooked fruit is fine for your pollen allergy, a recipe with raw apple, pear, cherries or stone fruit now suggests stewing them briefly as a substitute. <!-- spot:/recipe/* recipe-why -->
- Fewer lines "not on our lists": Salsiz, smoked Rippli, miso, paneer, soft cheese, kumquats, candied peel, nori, wasabi, garam masala, cress, coriander and fennel seeds, cardamom pods, cloves and pear or carrot juice now take the rating of the histamine list entry that covers them, fleur de sel counts as checked, and lemongrass, saffron, capers and passion fruit as checked for allergens. Salsiz, Rippli, miso, nori and garam masala are therefore now marked for histamine. <!-- spot:/recipe/* recipe-why -->
- **Keep it as our version**: Cooked a recipe with substitutes? On the cooking mode's last screen, "Keep with substitutes as our version" opens the edit page with today's substitutes already in place. <!-- spot:/recipe/* recipe-cook -->
- **Pages that move with you**: Opening a recipe slides it in from the right, going back slides it away again, and the cooking mode rises from below. Sheets and the cooking mode close when you pull them down. With "Reduce motion" on your phone, pages switch at once as before. <!-- spot:/ verdict -->
- Under "Why?", fish sauce, sauerkraut, kimchi, Harzer and other acid curd cheese, yoghurt, sparkling wine and port or sherry now also show measured histamine, from the EFSA's European data. The traffic light still follows the SIGHI list. <!-- spot:/recipe/* recipe-why -->
- **Glass bars**: The top bar and the tab bar are now translucent, so the page scrolls visibly underneath; the tab you are in sits on a soft pill. Back on every detail page is one round button at the top left. <!-- spot:/recipe/* -->
- **Amounts in a column**: On the recipe page and in the cooking mode the amounts now stand right-aligned in a column of their own, so the ingredients start at one edge and are quick to scan. <!-- spot:/recipe/* ingredients -->
- **Hot in the list**: When "Today for" includes someone who likes it mild, recipes with a hot line say "Hot for …" right in the recipe list, not only on the recipe page. The traffic light stays the same. <!-- spot:/ verdict -->
- Under "Why?", cheese, salami, cured ham, fish, wine, beer, spinach, aubergine and tomatoes now show what studies measured: typical and highest histamine per serving. The traffic light still follows the SIGHI list; the numbers only explain it. <!-- spot:/recipe/* recipe-why -->
- Milk swaps and FODMAP: soy drink and soy yoghurt now count as possibly high in GOS, like soy milk, and yoghurt also gets plain coconut yoghurt as a swap, so a low FODMAP or soy-free profile gets a swap that suits. <!-- spot:/recipe/* recipe-why -->

### Fixed
- Lines that offer a choice with a slash or "resp.", such as "cream/milk" or "cream (resp. milk)", are now rated by both options like "cream or milk". "Salt/pepper" counts as both, as before.
- Swiss bakery names are now recognised: Brötli, Parisette, Weggli, Weggen, Gipfeli, croissants, Zopf, Cantuccini, Sablés and Zimtsterne. Each carries its gluten, and milk, egg or nuts only where every usual recipe has them; otherwise the ingredient asks you to check the label. Before, most of them were rated as if they contained nothing.
- Imported recipes read a punnet written as "1 Schälchen Himbeeren" or "1 Schale Erdbeeren" as an amount: the berries are rated and land on the shopping list without the word. "Schale" before a citrus fruit stays peel.
- Imported recipes that name a shop brand in front of an ingredient ("Betty Bossi Pesto alla Genovese", "Coop Naturaplan Milch") now rate the food itself, so pesto counts as pesto for the histamine list.
- On the phone, the round back button now sits in the top bar in place of the logo instead of on a row of its own, and its arrow is centred. Round buttons are more see-through, and in the cooking mode the step now scrolls visibly under the top bar and under "Back" and "Next".
- Imported recipes read the Swiss punnet ("1 Kistchen Erdbeeren") as an amount: the strawberries are rated and land on the shopping list without the word "Kistchen".
- In the cooking mode, an ingredient the recipe lists twice (sugar for the dough and for the filling) now shows only its own amount at each step instead of both.
- In the cooking mode, "Back" and "Next" stay at the bottom while the next step slides in, instead of jumping up for a moment and covering the last ingredients.
- Recipes no longer mistake a small ingredient for the heart of the dish because its name hides inside other words: an egg no longer counts as load-bearing just because the steps say "set aside" or "two" in German. Eggs cooked in the sauce, as in shakshuka, stay part of the dish.
- Lines with a choice in brackets, such as "cream (or milk)", are now rated by both options like "cream or milk", so the option in brackets no longer slips past the rating.
- Harissa, sambal and gochujang now carry the histamine of their chili, tzatziki and raita that of their yoghurt, guacamole that of its avocado and baba ganoush that of its aubergine. Before, they were "not on the histamine list". Gochujang now also shows its soy and possible gluten, guacamole its sorbitol, and baba ganoush its aubergine and sesame. A menu dish with guacamole, baba ganoush or harissa asks about the matching ingredients too.
- Apple sauce, compote, passata, tomato paste and canned tomatoes now count as cooked, so "cooked is fine" for a pollen allergy applies to them in every recipe.
- Which ingredients carry a dish is now judged by real amounts: "7 dl stock" weighs more than "300 g rice", so stock, cream or wine in a sauce is no longer treated as a garnish, and the eggs of an omelette or the chickpeas of a hummus count as what the dish is made of instead of something to leave out.
- Recipes recognise their main ingredients better: when the title or the steps call an ingredient by its short name ("stock" for vegetable stock, "prawn soup" for king prawns, "salmon rolls" for smoked salmon), it no longer counts as a garnish that can simply be left out.
- Fewer false warnings: chanterelles ("Eierschwämme") no longer count as egg, shell pasta no longer as molluscs, and gingerbread spice no longer as gluten. Swiss biscuits ("Guetzli") now count as gluten.
- Shopping list: lines with Swiss unit words such as "3 Tranchen Speck" or "1 Päckli Hefe" now read "Speck" and "Hefe", without the unit word in the name.
- A line like "Tomatoes and cucumbers" is now rated by both foods, not only by the last one.
- Pesto, tapenade, hummus and chili sauces now carry the histamine of the ingredient that makes them: the aged cheese in pesto, the olives in tapenade, the chickpeas in hummus and the chili in chili sauce. Before, they were "not on the histamine list". A menu dish with tapenade or hummus now asks about olives, anchovies or chickpeas too.
- Lines like "cream or milk" are rated by both options: the line keeps the stricter rating, and the option that suits you is suggested as the swap, so the second option no longer hides the first.

### Technical
- End-to-end tests check the first run of a household on the phone: the empty week plan (fill offered, no shopping button, "+ Rezept" pick mode and cancel) and the empty shopping list (its hint and the way back to the recipes). A new Playwright project runs these against the fresh household before the other fresh specs touch it.
- Design stage for motion and glass (wish 49a): ADR 0077, revised Motion, new Glass and Corners sections in the design README, glass and page-motion tokens, and the plan for the look-and-feel stages 49b to 50, backed by a spike of view transitions over enhanced navigation.

## 2026.12.09

### New
- **One way through your markets**: With two or more markets on your round, the shopping list shows what each market's part and the whole round come to from your own paid prices, "Order by opening hours" puts the market closing soonest first, and "Directions through all markets" opens the maps app with every stop. <!-- spot:/shopping shop-markets -->
- **Reminders**: Under Settings → App → Reminders, switch on one notification a day at a time you pick, with the "Today" card's lines: thaw tomorrow's fish in the fridge tonight, buy the fish for a later day fresh on the day. Nothing to do means no notification. On iPhone it works from the app on the home screen. <!-- spot:/profile reminders -->
- **Cooked it**: On the Today card above the recipes, "Cooked" next to today's dish logs it in the diary of everyone it was planned for. <!-- spot:/ today-card -->
- **Photograph the label**: When "Check a product" finds no German ingredient list, photograph the label; you check the text it read, and only then is the product rated for "Today for". <!-- spot:/shopping shop-scan -->
- **Pollen allergy**: A person with hay fever can now avoid the foods that cross-react with birch, grass or mugwort pollen, under "All" in the "Other" group, or choose "kind unknown" for all three. Apple, stone fruit, hazelnut, carrot, celery and soy count for birch, tomato and peanut for grass, celery, carrot, mango and umbellifer spices for mugwort. Cooked food counts too for now. "Background" in the help explains the cross-allergy. <!-- spot:/profile -->
- **Another substitute for this recipe**: Tap a substitute on the recipe page and, under "Other options", choose "Use for this recipe" on one that suits everyone. The recipe, shopping list and cooking mode then use it for this recipe only; "Back to the suggestion" undoes it, and the traffic light stays the same. <!-- spot:/recipe/* recipe-why -->
- **Avoid traces too**: In a person's settings, each ticked allergen offers "avoid traces too". A scanned product that says "may contain" that allergen then does not fit for this person; recipes stay the same. <!-- spot:/profile people-list -->
- **Where to buy what**: With two or more markets on your round, the shopping list suggests a market for items not yet placed: where your product for it is bought, where you last paid less, or the drugstore or organic shop on your round for lactose- or gluten-free items. The reason is shown; "Take it" or "Take all". <!-- spot:/shopping shop-markets -->
- **Red meat allergy (alpha-gal)**: A person can now avoid mammal meat on its own, under "All" in the "Other" group. Beef, pork, lamb, game, offal and gelatine count, poultry and fish stay fine, and mince offers poultry mince as a substitute. "Background" in the help explains the allergy. <!-- spot:/profile -->
- **Your own shops**: An Asian shop, a farm shop or a health-food store that the market search does not find can now be added under "Markets" with its name, an address and what they sell, or with a tap on the map right where it is. It joins your markets, so shopping trips and items on the list can go there too. <!-- spot:/shopping/markets market-own -->
- **Calcium during a diet**: During an elimination diet, the phase card in the diary now also says calmly when last week's meals had clearly less calcium than yours before the start, and names up to three of your recipes that suit you and bring more of it. <!-- spot:/diary diary-phase -->
- **Shop together in different markets**: When your round has open items in several markets, "Shop together" gives each person their own markets instead of departments, and every market section on the list says who goes there; tap a market to give it to the next person. <!-- spot:/shopping shop-together -->
- **Our version of a recipe**: Edit a recipe from the web or a portal and save it as "Our version": the original stays one tap away ("Original · Ours"), and cooking mode, print, share, the week plan and the shopping list follow your version. "Delete our version" at the bottom brings the original back. <!-- spot:/recipe/* recipe-more -->
- **Several markets on one trip**: Under "Somewhere else?" on the shopping list, "Here too" adds a second market to your round. The list then shows one section per market in its own walking order, and "Where to buy?" in an item's sheet moves it there. <!-- spot:/shopping shop-markets -->
- **Restaurant memory**: Under Eating out, "Restaurants" keeps what each person had where and whether they tolerated it, so before the next visit you see what went well and what did not. <!-- spot:/eating-out eat-restaurants -->
- **Your own photo per step**: In the cooking mode, "Photo for this step" keeps your own picture of how a step should look. It shows instead of the recipe page's picture next time; the cross removes it again. On the recipe page a small camera marks those steps. <!-- spot:/recipe/* recipe-cook -->
- **Plain language**: Under Settings → Appearance, "Texts: Simple" explains the traffic light, the reasons per ingredient and the note on the rating in short, everyday sentences. The rating itself stays the same. <!-- spot:/profile plain-language -->

### Improved
- Many more ingredients now carry a histamine rating: pepper, nutmeg, cinnamon, cumin, ginger, vanilla, mustard, baking powder, starch, many meats, fruits and vegetables, and the common food additives. The ratings follow SIGHI's current list (2024), which rates a few foods differently than before: garlic is now uncertain, mushrooms avoid, yeast well tolerated. Ingredients the list does not rate, such as pink peppercorns or lemongrass, still say that no rating is known. <!-- spot:/recipe/* recipe-why -->
- A recipe with an ingredient we have no data on is no longer "Suits": it shows "Unchecked" in yellow and names the ingredient, e.g. "Pepper: no data". "With changes" stays for recipes where you really swap or leave something out. <!-- spot:/ verdict -->
- When a recipe's title names the meat, such as "Chicken curry" or "Beef goulash", a plain "breast fillet" or "mince" in its ingredients now counts as that meat. Pork, red meat (alpha-gal) and diets no longer have to guess there. Mixed mince always counts as red meat. <!-- spot:/recipe/* recipe-why -->
- With nickel or salicylates, more lines now get a swap: refined instead of wholegrain, white chocolate, rice drink, rice noodles, coconut aminos for soy sauce, peeled pear for berries and plain stock for wine. These lists are less certain than the histamine list, and every note says so. <!-- spot:/recipe/* recipe-why -->
- Seeds for nuts on top: when chopped nuts or peanuts are sprinkled over a salad, bowl or dessert, the recipe now suggests toasted pumpkin seeds for a nut or peanut allergy. Pumpkin seed butter joins sunflower seed butter as a substitute for peanut butter and tahini; if you mark sunflower seed butter as something you do not tolerate, you get the pumpkin seed butter. Where the nut is the dish itself, the recipe still says it does not fit. <!-- spot:/recipe/* recipe-why -->
- **Clearer wording**: When you note what someone does not tolerate, the app now says it lands under "Does not tolerate it" for that person and links to their settings, instead of a vague "profile". <!-- spot:/diary diary-hints -->
- Fewer lines "not on our lists": olive oil, lemon and lime, zucchini, pak choi and the common kitchen herbs now take the histamine list's rating for their group, starch counts as checked, and pepper, ginger and pudding powder as checked for allergens. Lemon juice is therefore now marked for histamine, like the other citrus fruits. <!-- spot:/recipe/* recipe-why -->
- "Check a product" now knows common additives by their E number too: "E 420" counts as sorbitol, "E 322" as lecithin that may come from soy, and "E 300" or "E 1442" no longer make the answer "Not sure". Lactic acid ("Milchsäure", E 270) no longer counts as milk. <!-- spot:/shopping shop-scan -->
- For histamine, everyday staples now get the rating the list gives their group: flour and wheat noodles as grain products, plain milk, fresh meat such as chicken breast or beef, minced meat, garlic cloves and neutral oils and fats. Fewer lines appear under "Not on our lists" in "Why this rating?". <!-- spot:/recipe/* recipe-why -->
- Meringue, mousse and other recipes with beaten egg white now get aquafaba as a substitute for an egg allergy or a vegan diet, 2 tablespoons per egg white, so they show "With changes" instead of "Doesn't suit". <!-- spot:/recipe/* recipe-why -->
- **Too long in the freezer**: Under "At home", a cooked dish in the freezer quietly says when it should be eaten soon and when it has been frozen longer than the usual months; its sheet names the guide value and its source. <!-- spot:/shopping/pantry pantry-items -->
- The "Today" card now names opened items at home that are past their usual time once open, with a link to "At home". <!-- spot:/ today-card -->
- Without milk, toppings now get a plant swap too: soy yoghurt for a dollop of sour cream or Schmand, plant cream cheese for ricotta and mascarpone, and plant feta to crumble over a salad. <!-- spot:/recipe/* recipe-why -->
- **Background in more places**: "More on this" now also sits under an ingredient you search for, below a person's settings and under the allergy card, with the articles about what they avoid. <!-- spot:/eating-out kitchen-card-articles -->
- **Our version, adapted**: If your version still needs substitutes for someone, the written version now adapts your text, not the original's. Restoring from the data export brings your version back too. <!-- spot:/recipe/* recipe-adapt -->
- Word variants of an ingredient now get its substitutes: Magerquark and Speisequark get lactose-free quark, Naturjoghurt and "Jogurt" lactose-free yoghurt, Hüttenkäse spelled without umlauts its lactose-free version, and Vollei or Hühnerei the egg substitutes for baking. <!-- spot:/recipe/* recipe-adapt -->
- Aubergine dishes with histamine intolerance: zucchini now also replaces the aubergine's histamine, so such dishes are "With changes" instead of "Doesn't suit". <!-- spot:/recipe/* recipe-why -->
- **Thaw in the fridge**: When frozen fish or meat at home or a dish from the freezer is planned for tomorrow, the "Today" card reminds you to thaw it in the fridge tonight, because thawing at room temperature lets histamine build up. <!-- spot:/ today-card -->
- A label photo now also reads the serving size, and you check it with the ingredient list. That way products from a photo know which ingredients come only in small amounts, as products from Open Food Facts already do. <!-- spot:/shopping shop-scan -->
- "Check a product" knows the simple lines of a label now: glucose syrup, dextrose, maltodextrin, starch, carbon dioxide, baking soda, vitamin C (also as "E 300") and more salts no longer make a product "Not sure". Additives written with their class ("Acidifier: citric acid") are recognised by their own name. <!-- spot:/shopping shop-scan -->
- Substitutes can now come in their own unit: instead of 6 sheets of gelatine the adapted recipe, the shopping list and the substitute sheet say ¾ tsp agar-agar, and when baking without egg they say 3 tbsp aquafaba, 1 tbsp ground flaxseed or 60 g apple purée per egg. Steps name the change, for example "(¾ tsp instead of 6 sheets)". <!-- spot:/recipe/* recipe-adapt -->
- **Nut oils explained**: The allergens article now says why every nut oil counts as the nut: refined oil keeps hardly any nut protein, cold-pressed walnut or hazelnut oil can keep enough, and the bottle rarely says which. <!-- spot:/recipe/* recipe-articles -->
- More substitutes for nut, peanut, sesame and soy allergies: ground sunflower seeds for ground almonds or hazelnuts in baking, sunflower seed butter for peanut butter and tahini, and coconut aminos for soy sauce. Where the nut carries the bake, like macarons, the recipe still says it does not fit; coconut aminos are fermented too, so they do not help with histamine. <!-- spot:/recipe/* recipe-why -->
- For histamine, Parmesan, Gruyère, Emmentaler, Sbrinz and other aged hard cheeses grated over a dish or baked in a gratin now get young Gouda as a substitute. It tastes milder; where the cheese carries the dish, such as a fondue, there is still no swap. <!-- spot:/recipe/* recipe-why -->
- **Our version everywhere**: The recipe list now shows your version's title and traffic light too, and the data export carries it next to the original. If the original changes later, the switch on the recipe page says so. <!-- spot:/recipe/* recipe-more -->
- Cakes, muffins and biscuits with egg now get a substitute for an egg allergy or a vegan diet: ground flaxseed with water, aquafaba or apple purée, with the amount per egg. Where the egg carries the dish, like an omelette or a quiche, the recipe still says it does not fit. <!-- spot:/recipe/* recipe-why -->
- **Change markets offline**: "Where to buy?" in an item's sheet now also works without a connection in the shop. The move waits on your phone and goes through with your ticks as soon as you are back online. <!-- spot:/shopping shop-markets -->
- Without milk, yoghurt, kefir, quark, cream cheese and butter now get a plant swap (soy yoghurt, plant quark, plant cream cheese, plant butter), and cheese on a gratin gets plant grated cheese. <!-- spot:/recipe/* recipe-why -->
- **Low FODMAP start**: In the avoidance phase of low FODMAP, the diary's phase card now reminds you to keep an eye on fibre and calcium, because wheat, rye, legumes and dairy with lactose are left out. <!-- spot:/diary diary-phase -->
- **Always at home without signal**: Switch it on in an item's sheet on the shopping list in the shop, and it reaches your household as soon as the phone is back online. <!-- spot:/shopping shop-move -->
- "Why?" on a recipe now also names ingredients that are on none of our lists, so you can check them yourself; for people with histamine on, also those missing from the histamine list. The traffic light stays as it was. <!-- spot:/recipe/* recipe-why -->
- Tomato sauces with histamine intolerance: pumpkin or beetroot as the sauce base now also replaces the tomato's histamine, so many tomato sauces are "With changes" instead of "Doesn't suit"; the swap is marked as noticeable. Where the tomato base is the dish itself, as in a shakshuka with eggs cooked in it, there is no swap: it stays "Doesn't suit", for nightshades too. <!-- spot:/recipe/* recipe-why -->
- **Fruit halves and dried apricots**: "Small amounts are fine" for sorbitol now also understands "4 apricot halves", "peach halves" on a tart and a count of dried apricots, so a few of them in a dish for several people can count as small. <!-- spot:/profile people-list -->
- **Your own amounts in the suggestion**: When the diary suggests counting an ingredient as fine, the amounts you logged show under the amount ("Your meals: 8 to 30 g"), so you choose with more than the middle value. <!-- spot:/diary diary-hints -->
- On a recipe, "Why?" now says for fructans, GOS, sorbitol and mannitol that the published FODMAP values differ and vary with variety and ripeness, as it already did for salicylates. <!-- spot:/recipe/* recipe-why -->
- Menu photos know more sauces: a dish with béarnaise, tzatziki or remoulade now asks about the egg, butter, yoghurt, garlic or mustard they usually contain. Aioli in a recipe now counts its garlic for fructans, and tzatziki notes that it usually has garlic too. <!-- spot:/eating-out/menu menu-dishes -->
- Nutrition values now also count lines like "1 Becher Sahne", "1 Dose Tomaten" or "1 Würfel Butter" with the usual pack weight, and "weiche Butter" or "rote Zwiebel" like butter and onion, so fewer lines stay "not counted" and personal amount limits ("up to 10 g") apply to them too. <!-- spot:/recipe/* nutrition -->
- In the cooking mode, the info button next to a substitute opens the same sheet as on the recipe page: amount, what it works for, taste and the other options. <!-- spot:/recipe/* recipe-cook -->
- Butter in sauces, doughs and on bread now gets lactose-free butter as a substitute, and white wine gets white grape juice, like red wine already did, so these recipes no longer just say "leave it out". <!-- spot:/recipe/* recipe-why -->
- "Cook with what I have" now counts the substitute: when a recipe needs lactose-free cream for the people you cook for, lactose-free cream at home covers that line and plain cream no longer does. The line under the recipe names the substitute you still need. <!-- spot:/shopping/pantry pantry-recipes -->
- **Restock the basics**: "Always at home" now also sits in an item's sheet on the shopping list. A basic that is not at home shows muted as "Not here" under "At home", with "Add to the list", and after cooking the notice says which basics are back on the list. <!-- spot:/shopping shop-move -->
- **One "How was it?" card**: "Did the substitute work?" now sits inside the "How was it?" card on the recipe page and on the last screen of cooking mode, so after cooking there is one place to answer. <!-- spot:/recipe/* recipe-stars -->
- Under "Why this rating?" each ingredient now shows how much of it one serving brings, for example "Parmesan · about 8 g per serving", wherever the recipe gives the amount. <!-- spot:/recipe/* recipe-why -->
- **Amount right in the suggestion**: When the diary suggests counting an ingredient as fine, you set the amount per serving right there with minus and plus before "Yes, count them". <!-- spot:/diary diary-hints -->
- **FODMAP, said plainly**: Under the choices for fructans, GOS, sorbitol and mannitol, one line now says the published tables disagree on these values, so test your own threshold. <!-- spot:/profile people-list -->
- Soy mince, soy chunks and red lentils instead of meat now come in their dry amount: the adapted recipe, the shopping list and the substitute sheet show a third of the meat amount for soy and a bit less than half for lentils, instead of the same weight. <!-- spot:/recipe/* recipe-adapt -->
- On a menu photo, dishes with aioli, hollandaise, pistou or tahini dressing in their name now count what kitchens usually put in them (garlic, eggs, butter, Parmesan, sesame) as likely, so the dish shows "Ask first" with the matching question. <!-- spot:/eating-out/menu menu-dishes -->
- **Fruit counted in pieces**: "Small amounts are fine" for sorbitol or fructose now also understands "4 apricots", "2 plums" or "3 dates": a few pieces in a dish for several people can count as small, where before only gram amounts did. <!-- spot:/profile people-list -->
- Who avoids nightshades now gets swaps where cooking allows: pumpkin or beetroot for a tomato sauce, sweet potato or celeriac for potatoes, zucchini for aubergine. Many potato and tomato dishes are then "With changes" instead of "Doesn't suit"; the swap is marked as noticeable. <!-- spot:/recipe/* recipe-why -->
- **Small amounts of sorbitol**: "Small amounts are fine" now works for sorbitol too, and for fructose in more fruit: a few apricots or blackberries as a garnish, or a spoonful of raisins in a dish for four, no longer count against a recipe for a person who ticked it. The amounts come from the German food composition database (BLS). <!-- spot:/profile people-list -->
- The eating-out tab now opens on the menu, the first thing you need at the table. The kitchen card is now called allergy card, the term restaurant staff know, and is one tap away, also without signal. <!-- spot:/eating-out/menu eat-tabs -->
- On a menu photo, a dish with pesto in its name now counts pine nuts and Parmesan as likely, so for anyone avoiding pine nuts the dish shows "Ask first" and the question about pine nuts. <!-- spot:/eating-out/menu menu-dishes -->
- **Salicylates, said plainly**: Under the salicylate choice for a person, one line now says the values are less certain than the histamine list, so test your own threshold. <!-- spot:/profile people-list -->
- **Change the tolerated amount**: On a person's page, "Amount per serving" under "Tolerates it anyway" changes "up to 10 g" with minus and plus; an empty field means any amount. <!-- spot:/profile people-list -->
- **Kinds of shop**: On "Markets", the chain chips are grouped into supermarkets, drugstores and organic shops when there are several kinds nearby, so the shop for lactose-free and free-from products is quick to find. <!-- spot:/shopping/markets market-chains -->

### Fixed
- Recipes from Swiss sites are rated more accurately: "halved" no longer counts as beer, perch fillets count as fish, and everyday ingredients such as lemon juice, olive oil, herbs, cream and diced bacon now carry their histamine rating.
- Fish, tofu, tempeh, seitan or lupin in front of a cut ("Kabeljau-Steaks", "Seitan-Geschnetzeltes", "Tempeh-Gulasch") no longer count as meat, so these recipes stay open for vegetarians.
- Editing a recipe's title, times or steps no longer changes its traffic light: ingredient lines you did not touch keep how much they carry the dish, also in your own version of a recipe.
- Amounts written in kilos or litres ("1 kg potatoes", "2 dl cream") now scale with the number of people, on the recipe page and in cooking mode.
- Whipped cream without milk: whipping cream and cream that a recipe whips now get a whippable plant cream (soy, oat or coconut) as substitute instead of a cooking cream, which does not whip.
- Lines like "Brustfilet", "Keulen" or "Filetstreifen" without an animal named now count as meat, so vegetarians see them; "Gemüse-Geschnetzeltes" and similar plant-based lines do not.
- Substitutes checked one by one: buttermilk now gets soy or oat drink soured with lemon juice instead of a plain plant drink, condensed milk no longer suggests a thin plant drink, "Sojasoße" counts as soy sauce for histamine, and "creme fraiche" gets the coconut milk substitute too.
- A dish you plan or move into a meal after your guests have answered now counts them too: its traffic light covers what they do not tolerate, and they leave it again when they withdraw or the dish moves elsewhere.

### Technical
- The ingest counts at every start and batch import how many recipe lines none of our rating lists know, with the most frequent names, and `/ops/status` shows the count (`knowledgeCoverage`). It is the work list for the knowledge base and the gate before unknown lines may cap Green.
- Accessibility in CI now covers every page on the phone, in light and dark: the new group form, editing a recipe, a new recipe draft, the menu draft, "At home", sign-in, offline and not-found, the guest form and the invitation (valid and no longer valid links). The shared axe rules live in `e2e/tests/axe.ts`. The offline page no longer asks the server for the device's recipe index when no service worker controls it yet (a 404 in the console on a first visit).
- A knowledge-base test lists every ingredient whose trait or high lactose load has no substitute, against a list of deliberate and still open gaps with a reason, so a missing swap fails CI instead of going unnoticed.
- Nutrition golden set: 84 real ingredient lines with the food and grams they count as run from the Python parser through the nutrition mapping, so amount parsing, piece weights and densities cannot drift unnoticed; known gaps (package units, adjectives in the name) are pinned there too.
- The read models of stored recipes, the evaluation of stored flags for a party, portions, the shopping-list and week-plan logic moved from `DAOlicious.Data` into the new pure library `DAOlicious.Runtime` (ADR 0072), so the native app can rate on the device with the same code as the server; no behaviour changes.
- Golden recipes: the verdict golden set grows from 7 to 39 own recipes that run from the recipe text through the Python ingest (parser, role, cooking context) and the knowledge base to the traffic light, rated for every single trait, small amounts, own experience and a mixed household; CI fails when any trait no longer changes a golden verdict.
- Groundwork for "Our version" of a recipe (wish 43b, stage 1): schema 11 adds title, servings and nutrition values to `recipe_variants`; the ingest can store a household's own version next to the untouched original (`own_version.py`, rated like a recipe, changes from a line and step diff), keeps it when the original is re-imported and re-rates it with new rules; the app reads only the request household's own version and never takes it for an adapted view. No visible change yet.

## 2026.12.08

### New
- **Always at home**: In an item's sheet under "At home", turn on "Always at home" (optionally with an amount to restock below); once it is used up, it goes back on the shopping list by itself, once, marked "Restock". <!-- spot:/shopping/pantry pantry-items -->
- **Larger text**: Under Settings → Appearance, "Text size" makes everything on this device larger (Large or Larger), and every page still fits the phone. <!-- spot:/profile text-size -->
- **Delete a household**: An invited household can delete itself in Settings under "Your household", and household one can delete any other household under "Other households". You type the household's name to confirm; its people, lists, diary, photos, accounts and the recipes only it has are gone right away. <!-- spot:/profile household-invite -->
- **Read new steps aloud**: In the cooking mode, tap the speaker at the top and every step you move to is read aloud, on an iPhone too. The choice stays on this device. <!-- spot:/recipe/* recipe-cook -->
- **Fibre during a diet**: During an elimination diet, the phase card in the diary says calmly when last week's meals had clearly less fibre than yours before the start, and names up to three of your recipes that suit you and bring more. <!-- spot:/diary diary-phase -->
- **Adapted steps and times**: Under "Adapted" on a recipe page you can now have the method rewritten once for your substitutes ("Adapt steps and times too"), with a reason for every change. You check the new version once; if you take it, the recipe page and cooking mode show it from then on, and you can stop using it at any time. <!-- spot:/recipe/* recipe-adapt -->
- **Send a recipe to another household**: In a recipe's share sheet, "To another household" sends it to the household you invited (or the one that invited you). It joins their recipes with your note, your photos and how many of you tolerated it; what they noted already stays, and it is rated for their people. <!-- spot:/recipe/* recipe-more -->
- **Kids can help**: When a child is eating with you, the cooking mode marks the steps children can help with: clearly safe steps like washing, stirring, mixing, kneading or sprinkling, only in recipes with no knife, heat, raw meat, raw fish or raw eggs at all (salads, muesli, cold desserts). You decide what your child takes on. <!-- spot:/recipe/* recipe-cook -->
- **Shop together**: At the market of your trip, "Shop together" splits the shopping list by department between the people shopping along, each walking one stretch of the store; tap a department to give it to the next person. <!-- spot:/shopping shop-together -->
- **From a book**: When you import a cookbook page as a photo, or edit a recipe, "From a book?" takes the book, author and page. The recipe page then shows "From “Title” by Author, p. 42" instead of a link, and the shared text names the book instead of the method. The book stays in your household. <!-- spot:/recipe/* recipe-more -->
- **Occasions with a timeline**: In the week plan, "Occasion" gives a meal a name and a serving time, such as Christmas at 18:30. Its dishes show as starter, main course and dessert, and "Timeline" counts back from the serving time: when each dish starts, what the recipe asks for the day before, and which dishes still need a time. <!-- spot:/week plan-add -->
- **Log by plate photo**: In the diary, "Meal" now offers the dishes planned or cooked today first, and "Photo of the plate" suggests up to three of your own recipes from a photo; one tap logs it, and the photo is deleted afterwards. <!-- spot:/diary diary-add -->
- **Pictures per step**: When a recipe page shows a picture or a video for a step, the cooking mode now shows that picture under the step, and the video as a link to the source. On the recipe page a small camera marks those steps. <!-- spot:/recipe/* recipe-cook -->
- **Guests choose too**: Guests who answered tonight's invitation link now pick tonight's dish on their invitation page. What they told you counts for the three suggestions, and once the dish is decided they sit at its table in the week plan. <!-- spot:/ today-card -->
- **Cooking courses**: Under "Background" in help, "Low-histamine cooking: the basics" leads in five steps through two short backgrounds and three kinds of dishes, filled with your own recipes for "Today for". A step counts as cooked once you answer "How was it?"; during a histamine elimination diet the diary links the course. <!-- spot:/help course-paths -->
- **Surprise me**: Under "Fill the week", "Surprise me" plans the free evenings only with dishes everyone you cook for gave 4 or 5 stars and tolerated, green ones first. <!-- spot:/week plan-fill -->
- **Other households**: In Settings, "Other households" creates a one-time link for friends or family. Whoever opens it gets a household of their own, with their own people, lists and recipes; neither of you sees the other's. <!-- spot:/profile household-invite -->
- **Choose together**: When nothing is planned for tonight and two or more of you are eating, the "Today" card on the recipe list suggests three dishes that suit everyone. Each person picks on their phone, picks stay hidden until the end, and the winner goes straight into the week plan. <!-- spot:/ today-card -->
- **Menu for everyone**: Once guests have answered your invitation, "Suggest a menu for everyone" in their strip on the week plan plans a starter, a main dish and a dessert that are green or yellow for the whole table, host and guests. "Add the week to the shopping list" then takes them along. <!-- spot:/week plan-add -->
- **Likes it mild**: In a person's settings, "Likes it mild" (already on for children from 1 to 6) makes the recipe page note hot ingredients such as chili, wasabi or horseradish for them, so you can set their portion aside before seasoning. The traffic light stays the same. <!-- spot:/profile/person/* person-mild -->
- **Substitutes that worked for us**: Below "How was it?", answer "Did the substitute work?" for the substitutes you cooked with. A "no" puts the next substitute that suits everyone first on your recipes, shopping list and cooking mode; the traffic light stays the same. <!-- spot:/recipe/* recipe-stars -->
- **Weekly budget**: On the week plan, "Set a budget" keeps one amount for the household's week; the week then says whether shopping from today stays within it. <!-- spot:/week plan-budget -->
- **All about a substitute**: On the recipe page and when you search for an ingredient, tap a substitute to see how much to use, where it works, how it tastes, what to look for when buying it and which other substitutes there are, each with whom it suits. <!-- spot:/recipe/* recipe-why -->
- **Guests fill in themselves**: In the week plan, "Invite guests" on a day makes a link for lunch or dinner. Your guests say in it what they can't eat or don't like, without an account; they then count for the traffic light of that meal, and their answers are deleted the day after. <!-- spot:/week plan-add -->
- **Open too long?**: Items under “At home” with an opening date now show a quiet clock line when they reach the usual time they keep open in the fridge, for example milk, cream, yogurt, cheese, cold cuts and bacon. The item's sheet shows the guide value with its source. <!-- spot:/shopping/pantry pantry-items -->
- **What is used up?**: At the end of the cooking mode, the app lists what the recipe used from "At home": amounts in the same unit are taken out, anything unclear you tick when it is empty, and nothing changes without "Save". A pack you used from counts as opened from today. <!-- spot:/shopping/pantry -->
- **How-tos in the cooking mode**: When a step needs a kitchen technique like sweating, poaching or cooking pasta al dente, the step now shows "How to: …". A tap opens a short how-to right there, while your timers keep running. All how-tos are also in Help under "Kitchen techniques". <!-- spot:/recipe/* recipe-cook -->
- **Receipt photo or PDF**: On "Prices from a receipt" you can now choose the PDF from your shop's app or take a photo of the paper receipt instead of pasting its text. A PDF is read directly, a photo with Claude; you check the prices on the same form as before, and the file is deleted once read. <!-- spot:/shopping/receipt receipt-file -->
- **What is in the freezer**: After cooking ahead, one tap in the week plan puts the freezer portions under "At home", with the day they were frozen. When you add a dish to a day, frozen dishes come first; planned from the freezer, nothing is cooked or bought for it, and "Taken out" the evening before takes the portions out again. <!-- spot:/week plan-freezer -->
- **Recipe from what you still have**: If no recipe uses what you typed under "I still have", the list offers "Draft a recipe from these". The AI writes a draft for everyone at the table; you check and correct it, and saving rates it like any recipe. The recipe then says it was drafted by the AI and checked by you. Only with a Claude key, at most five drafts a day. <!-- spot:/ filter-sheet -->
- **Questions for the staff**: Tap a dish on a photographed menu and you get the questions to ask, in the menu's language, ready to show the waiter: "Could you make it without tomato?" in the menu's own words, or whether it contains butter or parmesan. <!-- spot:/eating-out/menu menu-dishes -->
- **Stars per person**: On the recipe page and at the end of the cooking mode, "How was it?" now asks everyone for one to five stars next to "Tolerated it?", and the sort "Most stars" brings up what everyone at the table liked. The traffic light stays the same. <!-- spot:/recipe/* recipe-stars -->
- **Cook ahead**: In the week plan, "Cook ahead" under a dish lets you pick the days you eat it again and how many portions go into the freezer. The cooking day says how much to cook, the other days buy nothing, and "Add the week to the shopping list" buys everything once. This replaces "Plan as leftovers": tomorrow is one of the days in the sheet. <!-- spot:/week plan-meal-prep -->
- **I still have**: In the recipe list's filter, type what needs using up by its German name, for example Reis and Knoblauch. The list shows the recipes that use it, those using most of it and missing least first, and each says what you have and what is missing. The traffic light stays as it is. <!-- spot:/ filter-sheet -->
- **Pine nuts**: A person can now avoid pine nuts on their own, under "All" in the "Other" group. They are seeds, not tree nuts, so "tree nuts" does not cover them; pesto counts as "check the label", and sunflower seeds are offered as a substitute. <!-- spot:/profile -->
- **Menu photo**: Under "Eating out" → "Menu" you photograph a restaurant's menu, check the dishes we read, and see for "Cooking for" which dishes are probably not a good idea and what to ask about, including what kitchens often add (stock, butter, cheese). A menu says little, so no dish is ever shown as fine. Needs the reading service like the photo import. <!-- spot:/eating-out eat-tabs -->
- **Move a planned dish**: In the week plan, the arrows next to a dish move it to another day or meal. The people at the table stay the same, and what to buy fresh on the cooking day moves along on the shopping list. <!-- spot:/week plan-move -->
- **Cook with what's at home**: "At home" now leads to the recipes you already have something for, the best fit for "Cooking for" first and the fewest missing ingredients next. Each recipe says what is still missing; salt, pepper, oil and water count as there. The same filter is in the recipe list as "With what's at home". <!-- spot:/shopping/pantry pantry-recipes -->
- **Children's portions**: On a person you can now choose an age group. A child counts as part of a portion, so the recipe page scales the amounts and says "For 2 adults and 1 child". <!-- spot:/profile/person/* person-age-group -->
- **Your month**: "Monthly review" in the diary counts one person's month: dishes cooked from the week plan, recipes tried for the first time, new favourites, what was tolerated and the diary entries. Plain counts, no rating; in the first days of a month the month just ended shows by itself, and "Share" makes an image without complaints. <!-- spot:/diary diary-month -->
- **What shopping costs**: Under "Add to shopping list" on a recipe and "Add the week to the shopping list" in the week plan, the app now shows roughly what the shopping comes to, from the prices you noted or took from receipts. Basics like salt, oil and spices are left out, and ingredients without a price are counted, never guessed. <!-- spot:/week plan-shop -->
- **Words on labels**: Under the kitchen card, "On labels in the shop" lists in the card's language what packs print for what your party avoids: free-from claims to look for and words that mean it is in. It stays on your phone without signal, like the card. <!-- spot:/eating-out label-words -->
- **Background articles**: Short, sourced explanations behind the traffic light: why matured and fermented foods, why fresh and no leftovers, what DAO is, what "small amounts are fine" means, how much lactose is fine and how we rate. "More on this" under the reasons of a recipe opens the ones that fit, and "How we rate" now opens the full explanation. All of them are listed in Help under "Background". <!-- spot:/recipe/* recipe-articles -->
- **At home**: The Shopping tab now has two views, "List" and "At home". After shopping, "Put away" moves the ticked-off items home with their amount and date; there you add what is already in the cupboard, note how much is left and when a pack was opened, and mark it used up. <!-- spot:/shopping shop-views -->
- **Meals into Apple Health**: On iPhone and iPad, the send button next to a meal in your own diary hands its nutrition values to Apple Health through a shortcut you set up once (steps in the help). <!-- spot:/help apple-health -->
- **Cook by voice**: In the cooking mode, tap the microphone and say "next", "back", "read" or "start timer"; steps can also be read aloud. Recognition runs only on the device (today Chrome and Edge), nothing you say leaves it. <!-- spot:/recipe/* recipe-cook -->
- **Nutrition as a spreadsheet**: In the report for your doctor, "Per meal" and "Per day" download the nutrients of the chosen period as a CSV file for spreadsheets and other tracking apps. <!-- spot:/diary/report diary-export -->
- **Scan to tick off**: When you check a product that is on your shopping list, the answer offers to tick that line off, and "Keep as our product" remembers it for the item. <!-- spot:/shopping shop-scan -->
- **In season, in the filter and the week**: The filter has "In season" for recipes whose main ingredients come fresh from Switzerland this month, and "Fill the week" picks those first when they otherwise fit just as well. <!-- spot:/ filter-sheet -->
- **Low FODMAP step by step**: In the diary, "Follow an elimination diet" can now also start low FODMAP: avoid all six groups, then test one group after the other with your meals, and "Tolerated" takes that group out of your settings. <!-- spot:/diary diary-phase -->
- **In season**: A small leaf marks recipes whose main ingredients come fresh from Switzerland this month, in the recipe list and next to the ingredient on the recipe page. It never changes the traffic light; Help explains where the months come from. <!-- spot:/recipe/* ingredients -->
- **Your own amount per ingredient**: If your diary shows at least five meals with, say, crème fraîche and a known amount per serving, and never complaints after it, the hints offer to count it as fine up to the middle amount you ate. "Yes" puts it under "Your own experience" with that amount ("crème fraîche · up to 75 g"); recipes with more of it, or an unknown amount, still count. <!-- spot:/diary diary-hints -->
- **Check a product**: On the shopping list, "Check a product" reads the barcode with the camera (or take the number) and shows whether it fits for "Today for", with the reason; data from Open Food Facts, and when an ingredient is not recognised it says so instead of guessing. <!-- spot:/shopping shop-scan -->
- **Nutrition in the diary**: A meal logged from your recipes keeps the energy and nutrients of one serving, as the recipe page shows them for you. Each day shows its total next to the date, and the report for your doctor adds the average day and the sum per week. <!-- spot:/diary diary-report -->
- **Our product from the receipt**: When you check a receipt, an item without a product of its own gets a switch "Keep as our product". Turn it on and the receipt's line becomes the product the list shows for that item, at that receipt's market. A product you already chose is never replaced. <!-- spot:/shopping shop-prices -->
- **Low FODMAP**: Open a person: under "Allergies and more" they can now avoid fructans (wheat, onion, garlic), GOS (legumes) and mannitol (mushrooms, cauliflower), each alone or all FODMAP groups at once with "Low FODMAP"; garlic oil and spring onion greens are offered as substitutes. <!-- spot:/profile -->
- **Small amounts from your diary**: If you avoid fructose or sorbitol and your diary shows at least five meals with only a little of it and no complaints, the hints ask whether small amounts should count as fine; "Yes" sets it on the person, "Undo" takes it back. <!-- spot:/diary diary-hints -->
- **Nutrition per person**: At the end of the ingredients, the recipe page shows energy, fat, carbohydrate, protein and more for one serving, counted with the substitutes "Today for" picks and with the share of the daily reference intake. <!-- spot:/recipe/* nutrition -->
- **Nickel**: For a nickel allergy diagnosed by a doctor, a person can now avoid nickel under "More". Cocoa, soy, legumes, nuts, oats, buckwheat, whole grain and canned food count. The content varies with soil and cookware, so treat it as a guide. <!-- spot:/profile -->
- **Prices from a receipt**: Under "Note prices" on the shopping list, paste the text of a digital receipt; the app finds the items of your list, takes the date and the market, and you check the amounts before they are saved. <!-- spot:/shopping shop-prices -->
- **Salicylates**: On a person's page under "Allergies and more", "More" now offers salicylates. Dried spices, dried fruit, many berries, tomato paste, honey, mint, tea and wine then count, and "Why this rating?" says that salicylate levels vary with variety and ripeness. <!-- spot:/profile people-list -->
- **Kitchen card for eating out**: Under "Cooking for" → "More" → "Eating out" (or on a person's page) a card tells the restaurant staff what to leave out and what to ask, in German, English, Spanish, French, Italian or Portuguese, full screen and offline. <!-- tour:auswaerts -->
- **Adapted recipe**: On a yellow recipe, "Adapted" below "Cooking for" shows the recipe with the substitutes in place: the ingredient line names the substitute and its amount, the steps name it next to the original, and every change is marked. "Original" shows the recipe as written. <!-- spot:/recipe/* recipe-adapt -->
- **Small amounts are fine**: For fructose and sorbitol, a person can mark small amounts per serving as fine; a teaspoon of honey in a dressing for four then no longer turns the recipe red. <!-- spot:/profile people-list -->
- **Nightshades**: a person can now avoid nightshades (under "More" in "Allergies and more"). Tomato, potato, peppers, chili, paprika and cayenne powder, aubergine, goji and physalis count; curry, spice mixes, salsa, kimchi and gnocchi say "check the label". Sweet potato and black pepper are no nightshades. <!-- spot:/profile people-list -->
- **Our product**: Next to each item on the shopping list, the signpost now opens the item's sheet with "Our product" on top: note which product you buy for it, for any market or a market of yours. The list shows it under the item, at a chosen market that market's product, shared with the whole household. <!-- spot:/shopping shop-move -->
- **Traffic lights on portal lists**: On Fooby, Betty Bossi, Swissmilk, Migusto and GuteKüche the browser extension now also marks recipe cards in lists, search results and "more recipes" with the traffic light, for recipes you already have in the app. <!-- spot:/profile -->
- **Single nuts**: Under "All" on a person's page you can now pick single nuts (almonds, hazelnuts, walnuts, cashews and four more) instead of all nuts; other nuts then stay fine, and plain "nuts" or a nut mix shows "check the label". <!-- spot:/profile -->
- **Avoid legumes**: Under "Allergies and more" a person can now pick legumes: beans, lentils, peas, chickpeas and fenugreek count, and so do soy, peanut and lupin. Hummus, falafel and dal are recognised; curry powder and glass noodles say "check the label". <!-- spot:/profile -->
- **Traffic light on your own sites**: On the browser extension's options page you can now add any other recipe site under "Own recipe sites"; the browser asks once for access to just that site, and recipe pages there get the traffic light too. <!-- spot:/profile -->
- **Open drafts**: A recipe read from a photo or text, or written down yourself, that you have not saved yet now waits under "Open drafts" on the import page: tap it to continue or discard it. <!-- spot:/import import-drafts -->
- **Today at a glance**: When something is planned for today, the recipe list shows it on top, with the traffic light for the people at that table. Fish or meat planned for the next days gets a reminder to buy it fresh on the cooking day or frozen. <!-- spot:/ today-card -->
- **Cook once, eat twice**: Is the same dish in the week plan on two days? Tap "Cook ahead" under the first one and tick the second day: the first day then says how many portions to cook, and "Add the week to the shopping list" buys everything once for both days. <!-- spot:/week plan-meal-prep -->
- **Traffic light on Swiss portals**: The browser extension now also shows the traffic light next to the recipe title on Fooby, Betty Bossi, Swissmilk, Migusto and GuteKüche; a recipe it does not know yet is imported once. Your extension token is in your access settings. <!-- spot:/profile -->
- **Buy fish fresh**: Fish or meat planned for a later day of the week? For someone with histamine intolerance the week plan now says to buy it on the cooking day or frozen, because histamine builds up while it waits. <!-- spot:/week plan-fresh -->
- **Leftovers hint**: Is the same dish in the week plan on two days in a row for someone with histamine intolerance? Both days now say to freeze the second portion right after cooking, because histamine builds up in the fridge. <!-- spot:/week plan-leftovers -->
- **Note what you paid**: Under the ticked-off lines of the shopping list, "Note prices" keeps what you paid per item; next time the line shows "Last 2.40 at …". <!-- spot:/shopping shop-prices -->
- **Restore from a ZIP file**: On the "Privacy" page, "Restore from a ZIP file" brings people, groups, shopping list, week plan, markets and notes back from a "Download everything" file, for example after a move. Missing recipes with a link are imported again. <!-- spot:/privacy privacy-restore -->

### Improved
- Household and settings have moved from the tab bar to the round button with your initial at the top right. <!-- tour:start -->
- Eating out has its own tab now: the kitchen card and the menu check are one tap away at the restaurant. <!-- tour:auswaerts -->
- **Swap and share a vote**: Whoever started the vote can swap a dish with "Swap" and put another one from the recipe list up for the vote; "Share link" sends the others the link to the vote. <!-- spot:/ today-card -->
- **Fill the week within budget**: With a weekly budget, "Fill the week" takes the cheaper dishes among equally suitable ones and stops before the week's shopping would go over it. It never changes the traffic light. <!-- spot:/week plan-fill -->
- **Limits for households**: The app takes a limited number of households and accounts, so it stays on one small server. When the limit is reached, Settings says so instead of offering a new link; links already handed out still work. Privacy now says who runs the app for an invited household. <!-- spot:/profile household-invite -->
- "How we rate" in the settings now names everything a person can choose: besides histamine, lactose and allergens also the FODMAP groups, salicylates, nickel, nightshades and legumes. <!-- spot:/profile about-rating -->
- The photo import now says that recipe cards from meal-kit boxes work too: photograph front and back together, check the draft, done. <!-- spot:/import import-photo -->
- **More background articles**: Four new short articles with public sources: allergens and what "may contain" means, fructose, sorbitol and FODMAP, salicylates, and nickel in food. "More on this" under the reasons of a recipe now also opens them when an allergen or one of these sensitivities is the reason. <!-- spot:/recipe/* recipe-articles -->
- **Child portions in the week plan**: "Add the week to the shopping list", the week's cost and the "cook … portions" hint now count children as part of a portion, as the recipe page does. <!-- spot:/week plan-shop -->
- **Cost per serving**: When a receipt prints the pack size ("milk 1l", "carrots 0.512 kg"), the app now remembers it with the price. The shopping cost then counts as many packs as the recipe or week needs, and a recipe shows roughly what one serving costs: the part of each pack it uses. <!-- spot:/recipe/* -->
- **Your doctor report, your choice**: Under "Contents" you choose what goes in (settings, overview and hints, nutrition, entries and their notes). Notes and nutrition start switched off, and the last line says when the report was made and what it includes. <!-- spot:/diary/report report-parts -->
- Bought something that was not on the list? After "Check a product", "Put away at home" puts the scanned product straight into "At home", with its package size as the amount. <!-- spot:/shopping shop-scan -->
- **Department picker only when adding**: On the shopping list, "Department: automatic" now only appears once you type an item, so it clearly belongs to that item. <!-- spot:/shopping shop-add -->
- **Share the kitchen card**: "Share card" next to "Show full screen" opens one sheet: send the card as an image or as text, copy it or print it. The card remembers its language on this device. <!-- spot:/eating-out kitchen-card-share -->
- **Small amounts of fructans**: "Small amounts are fine" now also works for fructans: a tablespoon of flour in a sauce for four or half a garlic clove no longer counts against a recipe for a person who ticked it. The food diary can now also suggest it after enough meals without complaints. <!-- spot:/profile people-list -->
- Checking a product now knows small amounts: when a person marked small amounts of fructose or sorbitol as fine and the label shows that one serving has only a little of it (by its printed percentage and serving size), the product is yellow with that ingredient as the reason instead of red. <!-- spot:/shopping shop-scan -->
- Receipts learn: when the app finds no line for an item, pick it once on the check page; the price is taken over and the next receipt matches that line by itself. Abbreviations such as "LF" or "Vollm." are understood too. <!-- spot:/shopping shop-prices -->
- **Adapted version while cooking**: Cooking mode and the shared recipe text now follow the "Original · Adapted" switch: when cooking the adapted version, ingredients and steps name the substitute, marked as on the recipe page. A substitute used in another amount goes onto the shopping list in that amount. <!-- spot:/recipe/* recipe-adapt -->
- **Allergies by group**: On a person's page, chosen allergies and more now come first, then the common ones; "All" shows every choice by group (EU allergens, sugars, plant families, other) with a search field, and "Your own experience" now follows right after. <!-- spot:/profile -->
- Under Markets, the search now also finds drugstores (dm, Müller, Rossmann, Budni), which carry many lactose-free and free-from products, and the organic supermarkets denn's and Bio Company. <!-- spot:/shopping/markets market-chains -->
- "Roadmap" in Help now shows the planned features in your language, also on the features being built; new ideas show in English until they get their translation. <!-- spot:/roadmap -->
- **Diary as a tab**: The diary moved out of Settings into its own tab next to Shopping, so logging a meal or complaints is one tap away. <!-- tour:tagebuch -->
- **Ratings without a button**: The recipe page no longer offers "Re-rate". Ratings follow every update on their own, so there is nothing to tap. <!-- spot:/recipe/* recipe-why -->
- Fructose is now also found where it hides: fructose-glucose syrup counts as fructose, glucose-fructose syrup, isoglucose, fruit juice and fruit sweetener say "check the label", and "Süssmost" and "Birnel" count like apple and pear. For the syrups the recipe suggests glucose syrup. <!-- spot:/recipe/* recipe-why -->
- On the shopping list, fish and meat from the week plan now say which day they are cooked ("For Thursday: buy it on the cooking day or frozen") when someone at that table has histamine intolerance. <!-- spot:/shopping shop-fresh -->
- **Compare market prices**: Next to the last paid price, a line on the shopping list now also shows what the item last cost at up to two other markets ("Last 2.80 at Coop · Migros 2.40"). <!-- spot:/shopping shop-prices -->
- "Note prices" on the shopping list now says when the total includes prices from another market than the chosen one. <!-- spot:/shopping shop-prices -->
- When an item's department is remembered, the move sheet on the shopping list says so and lets you forget it, so the item is sorted automatically again next time. <!-- spot:/shopping shop-move -->
- **Diary in the restore**: "Restore from a ZIP file" on the privacy page now brings back the diary entries of the people whose diary you may see. <!-- spot:/privacy privacy-restore -->
- **Prices per market**: The shopping list keeps the last paid price for each market; on a trip to Coop the line and the total show the Coop price, and otherwise the last one with the market it was paid at. <!-- spot:/shopping shop-prices -->
- "Restore from a ZIP file" now also brings back your own recipes without a link: they are saved again from their text, with their favourites and notes. <!-- spot:/privacy privacy-restore -->
- On the shopping list, an own item you moved to another department, or added with a department picked by hand, goes there again the next time you add it with "automatic". <!-- spot:/shopping shop-add -->
- On the shopping list, "Where are you shopping?" suggests the nearby markets of the chains you chose under Markets while you have no markets of your own yet; shop at one and it joins "Your markets". <!-- spot:/shopping shop-markets -->
- On the shopping list, the small sign next to a line moves it to another department, so it sits where you find it in your store. <!-- spot:/shopping shop-move -->
- **Untick all**: Cooking the same recipe twice? Under the ingredients, on the recipe page and in the cooking mode, "Untick all" clears every tick at once. <!-- spot:/recipe/* ingredients -->
- Under "Note prices" on the shopping list, a "Together" line adds up the noted prices of the ticked-off lines. <!-- spot:/shopping shop-prices -->

### Fixed
- On the shopping list, "1 kg potatoes" now appears as "Potatoes" instead of "Kg potatoes", so it merges with the other potato lines and finds the price you noted.
- **Quiet ticking on the shopping list**: Ticking off a line online no longer flashes "Not synced yet"; the hint only shows when a change really waits on your phone (offline or a failed send).
- **Printing the shopping list on the iPhone**: The printer button now opens the print dialog right away; before, it only came up after leaving the page.
- "How we rate" in the settings now also names fructose and sorbitol, and the installed app describes itself as recipes, week plan and shopping list for households with food intolerances.
- Under "Roadmap", the "Live" column now lists every feature that went live, grouped by day ("Today", "Yesterday", then the date), instead of only the latest twelve. The newest day is open; tap an older day to see its features. <!-- spot:/roadmap -->
- The browser extension now also shows the traffic light on recipe pages that load their recipe data a moment after the page itself, and when a portal switches from a list to a recipe without reloading.
- Items you add to the shopping list without a connection now keep the department you picked for them, instead of being sorted again once the phone is back online.

### Technical
- Operations: `/ops/status` reports further households against the sign-up limit (ids and folder sizes only) and how full the data volume is, with a `tight` flag from 80 %; the live check prints a warning then (wish 17f stage 3, part 1).
- Shop across markets, design stage: ADR 0065 lets each line of the one shopping list carry a market (empty means "anywhere") and turns the trip into an ordered list of markets. The list then shows one section per market in trip order, each in that market's own walking order; "anywhere" lines are bought at the current stop. Where to buy an item is chosen in the existing item sheet, and "Immer dort kaufen" keeps it as the usual market. Suggestions, route, kinds of shop, own shops and shopping together in different markets build on the same field.
- Shopping together, design stage: ADR 0064 builds on the shopping list that is already live (version stream, explicit tick states) and adds only who takes which part. "Gemeinsam einkaufen" in the trip card splits the departments with open lines, in the market's walking order, into one stretch per person (or, later, the trip's markets per person); each phone shows its own part, the trip card each person's open count, and ticked lines say who got them. No new channel, no new service, one machine.
- Nutrient gaps during elimination, design stage: ADR 0063 compares fibre and calcium of last week's diary meals with the person's own meals before the phase (no daily targets, at least six and four meals with values), shows a quiet block with up to three suitable household recipes in the running phase card, and adds calcium as a ninth stored nutrition value.
- Cookbook pages, design stage: ADR 0059 stores the book a recipe was photographed from (title, author, page) as a household detail next to note and photos, entered on the draft check page and shown on the recipe page where the "Original" link would be; recipes from books are never sent to another household.
- Step photos and videos, design stage: ADR 0060 stores a source's per-step pictures at ingest (only when the step counts match, same download limits as recipe images, videos only as links) in a new per-step column, lets a household add one own photo per step as a recipe extra, and shows them under the step in the cooking mode.
- Plate photo into the diary, design stage: ADR 0061 keeps everything in the diary's meal sheet: today's planned and cooked dishes come first as chips, and "Foto vom Teller" starts a background job whose one vision call may only pick up to three of the household's own recipes; the person chooses, the meal is logged like a planned dish, and the photo is deleted right after the call. No nutrition or ingredients are guessed from a photo.
- Surprise me, design stage: ADR 0057 adds "Überrasch mich" as a quiet second button in the "Woche füllen" block of the week plan. It plans only dishes every person of the party gave 4 or 5 stars and nobody marked as not tolerated, Green before Yellow, never Red, with all the variety, recent-week and season rules of "Woche füllen" and a stable order per week; when fewer such dishes than evenings exist, the rest stays open with a notice.
- Cooking course paths, design stage: ADR 0058 adds paths such as "Low-histamine basics" as content files next to the knowledge articles. A step is either an article or a kind of dish (verdict, category, technique, freshness, a load solved by a substitute) filled with the household's own matching recipes, so no third-party recipe is republished; progress per person comes from the existing "Tolerated it?" answers, with no new store, no badges and no streaks. Paths live in help, on a page of their own and as one link on the diary's elimination phase card.
- E2E: the receipt PDF test no longer removes every ticked-off line of the shared test household, which raced with the scan-to-tick-off test.
- Tests prove that households stay apart: every household store writes only into its own folder, each request gets its own household's stores, and neither pages nor writes cross over (wish 17d).
- Several households, part 3 of 17b: the backup carries every household's files (household one as before, further households under `households/<id>/`), and "Download everything" and "Restore from the ZIP" act only on your own household (ADR 0036). Nothing changes while there is one household.
- Substitutes, design stage: ADR 0056 adds one substitute sheet, opened from the substitute's name in the "why" rows and in "Check an ingredient", that shows only what the stored flag carries (amount, where it works, taste, what it still brings for the party, product hint, note, other substitutes), and a household answer "Did the substitute work?" in "Wie war's?" that only reorders the substitutes that work for everyone, so the traffic light never changes and nothing is hidden.
- Several households, part 2 of 17b: recipes join a household by membership (`recipe_households`, schema 6, ADR 0036). Each household reads only its own recipes from the shared database; existing recipes all belong to household one, so nothing changes for it.
- The native app's API (`/api/app/v1`) now reads and writes the shopping list, the week plan and the food diary with an outbox sync that is safe to send twice; the PWA's offline shopping sync shares the same code.
- Technique how-tos in the cooking mode, design stage: ADR 0054 tags steps with techniques at ingest from a curated German vocabulary (stored per recipe and variant, translations reuse the step index), keeps the how-to texts as knowledge articles of kind "technique", and opens them as a sheet from a quiet "So geht's" row on the step's screen; help lists them as "Küchentechniken".
- Rating per person, design stage: ADR 0055 makes the rating one to five stars per person (the words under them say "cook again" or not), stored in recipe extras next to the tolerance answers but separate from them, asked in the same row as "Tolerated it?" (the section becomes "Wie war's?"), and read only by a new list sort "Meiste Sterne" and the later Surprise me, monthly review and vote; it never touches the traffic light.
- Cooking for guests, design stage: ADR 0047 lets the host share an expiring link for one meal of the week plan; each guest states their own intolerances with consent, becomes a dated guest person who joins that meal's party, and is deleted the day after unless they ask to be kept.
- Monthly review, design stage: ADR 0052 adds a month card to each person's diary that only counts stored data (dishes from the week plan, new recipes tried, "Tolerated it?" answers, new favourites through an optional date on the favourite flag, diary meals and complaints), with no scores or inference, and a shared image that never carries complaints or "not tolerated".
- Reminders, design stage: ADR 0049 sends at most one opt-in reminder a day per device with exactly the today card's lines (buy fish fresh, thaw tonight; later opened pantry items and freezer dates), at an hour chosen in Settings → App → "Erinnerungen"; a scheduled workflow wakes the suspended machine instead of an always-on or second machine, and the VAPID keys and wake token need Marvin.
- Meal prep, design stage: ADR 0042 widens "cook once, eat twice" to batches. A planned meal can be cooked in an earlier one on any later day, extra portions go to the freezer, shopping buys the batch once, and storage hints for histamine come from source-backed rules shared with the pantry.
- Vote on tonight's dish, design stage: ADR 0050 makes the vote a state of the "Today" card on the recipe list (offer when no dinner is planned, ballot, result), with three candidates from "Fill the week"'s rules (green first, yellow only to fill up, never red), one ballot per person under the diary's access rule, an end by the last ballot or "decide now" instead of a timer, and the winner written as a normal week-plan entry.
- Occasions and holiday menus, design stage: ADR 0053 makes an occasion a named meal slot of the week plan (serving time, courses as normal plan entries, planned up to a year ahead) with a prep timeline counted back from the serving time from stored recipe times and the recipe's own waits, "time missing" instead of a guess, and nothing moved to the day before unless the recipe or the storage rules for the party allow it.
- Travel mode, design stage: ADR 0046 makes the kitchen card's language the destination, so the eating-out page adds reviewed label words for shops under the card and typical local dishes (rated at import, never Green) next to the menu photo, both kept offline on the same pinned page; no destination picker, no new page or store.
- Sharing the diary with a doctor, design stage: ADR 0051 keeps the report a document the person hands over (PDF or paper) instead of a read-only link, which would be the first page without sign-in showing health data; the next stage lets the person choose the report's parts, with notes left out by default and a closing line on the document that says what it contains.
- Kids profiles, design stage: ADR 0045 makes a child a person with an age group (D-A-CH bands), scales portions by a sourced factor per band, adds "likes it mild" as a taste that marks hot lines tagged at import, and tags steps kids can help with at import, all without touching the traffic light.
- Recipe from leftovers, design stage: ADR 0048 adds "I still have" as a word filter in the recipe list that ranks suitable recipes by how much of it they use (computed from the stored ingredient names, never above the traffic light, shared later with the pantry), and builds a recipe only as an AI draft through the reviewed import when nothing fits.
- Knowledge articles, design stage: ADR 0041 puts short, sourced explanations ("why aged foods?", "what is DAO?") into content files in the web project, translated like the news, and links them from the reasons of the verdict through the stored flag axes, so no lookup runs at runtime; they open from a "Mehr dazu" line on the recipe page and a "Gut zu wissen" list in the help.
- A demo household for the agent key: cloud agents now open the live app's pages and forms in a made-up household with the demo recipes, rebuilt after every start; the real household stays closed to them (ADR 0038).
- Budget planning, design stage: ADR 0044 computes a recipe's and a week's shopping cost from the household's own last paid prices (whole packs, basics like salt and oil left out by a stamp at import, unknown prices never guessed), adds an optional weekly budget on the week plan in its own household file, and lets "Fill the week" prefer cheaper recipes only within the same rank, never above the traffic light.
- Pantry, design stage: ADR 0040 makes "Zu Hause" the shopping list's third state inside the Shopping tab ("Liste · Zu Hause"): ticked lines are put away with one tap, cooking asks what is used up, opened items get quiet hints from source-backed storage rules shared with meal prep.
- Voice in the cooking mode, design stage: ADR 0043 allows speech recognition only on the device (no cloud fallback), with a fixed set of commands per language and local read-aloud voices, as a browser feature without any server part.
- Agent key for automated checks from the cloud: created on your own person page under Access, stored only as a hash, it lets cloud agents read the live app's status (`/ops/status`) without a passkey; nothing personal and no changes (ADR 0038).
- Household data is resolved per request through a household registry instead of app-wide singletons, the first step towards several households (ADR 0036, wish 17b part 1); nothing changes for the one household today.
- Adapted recipes (wish 15c, stage 1): the recipe DB gets the table `recipe_variants` (schema version 4) for variants written once at ingest where a substitute cooks differently, an ingest job that writes, checks and rates one on request (`write_variant.py`, only with an API key), re-rating keeps them current, and the app can read them. Nothing shows in the app yet; the request button and the one-time review follow in the next stage.
- Seasonal and regional, design stage: ADR 0039 puts a sourced Swiss seasonal calendar into the knowledge base and stores month masks per recipe at import, so the list, the recipe page and "Fill the week" can prefer what is in season without any lookup at runtime and never above the traffic light.
- API for the coming native app (`/api/app/v1`): sign-in with the household's passkeys gives a token per device, ended by signing out or by removing a passkey; the app reads recipes with their stored flags, people and groups, and rates on the device with the same domain code.
- Kitchen card: the salicylates trait has its line in all six card languages (master CI was red after #198 and #231 met).
- Product scanner, stage 13b: the ingest fetches one barcode from Open Food Facts (`daolicious_ingest.product_import`), splits the German ingredient list into load-bearing lines, rates them with the recipe scorer (no substitutes, unknown lines named, lactose-free claims recognised) and stores the row in the new `products` table (schema version 3). Nothing in the app reads it yet; the scan sheet follows in 13c.
- Nutri-Score and balanced plate (wish 12e, ADR 0031): the ingest computes the letter with the 2023 Nutri-Score method and the "optimal plate" parts (vegetables, protein, starch) for the original and the default substitution and stores them in `nutrition_json.scores`; a person picks on their page which one the recipe list shows as a neutral badge. The choice and the badges appear once the food table is in the private data repo, so nothing changes in the app yet.
- Several households have a design and an architecture decision (ADR 0036): the household folder is the tenant, accounts belong to one household, recipes are stored once and join a household by membership, and isolation is checked by tests.
- Decision basis for the native app (ADR 0037): one .NET MAUI codebase for iPhone, iPad, Mac and Android with native screens, the shared C# rating running offline on the device, small Swift extensions for the Apple Watch and widgets, and CI builds before any store account.
- Nutrition values at import (wish 12c, ADR 0031): the ingest stores per ingredient line the grams and eight nutrient values, with a vector per substitute candidate, coverage and the lines it could not count, in the new column `nutrition_json` (DB schema version 2). Nothing shows in the app yet; the BLS food table still has to be added to the private data repo.
- Personal thresholds, design stage: ADR 0035 decides how the diary and "Tolerated it?" turn into a reversible offer ("count up to 10 g of parmesan per serving as fine", "count small amounts of fructose as fine"), by counting only, written into the existing "small amounts are fine" and "own experience" settings.
- Product scanner, design stage: ADR 0032 rates a scanned product as a recipe whose every line is load-bearing, with data from Open Food Facts fetched at ingest and never Green on missing data; the plan places "Produkt prüfen" on the shopping list.
- Adapted recipes, design stage: ADR 0034 decides how a whole adapted version sits next to the original (derived at runtime from stored substitutes, or written once at ingest and reviewed once), with one "Original · Adapted" switch that cooking mode, print, share and the shopping list follow.
- Eating out has a design and an architecture decision (ADR 0033): a kitchen card from reviewed sentence templates per language, menu photos as a reviewed draft whose dishes are never better than "ask".
- Nutrition values have a design and an architecture decision (ADR 0031): values per ingredient line at import, the app only adds them up for the substitute it shows.
- End-to-end tests start a second household without favourite markets next to the demo one, so the chain suggestions on the shopping list ("Shop here" turns a nearby market into one of yours) are tapped through on the phone without racing the walking-order spec.
- A test pins that every household store in the app takes the one household lock (ADR 0027), so a store wired with a lock of its own fails CI instead of silently letting a multi-store step interleave with a single write.
- Research: which supermarket chains' websites may be used for product data (`docs/plans/shop-sites.md`); none is cleared, prices stay household data.
- The end-to-end test for noted prices retries its last step too, so other tests sharing the shopping list no longer make it fail.
- The shopping list and the chosen market for the trip share the household's lock (ADR 0027, stage 3).
- Favourite markets share the household's lock (ADR 0027, stage 3).
- Recipe extras (favourites, notes, photos, "tolerated it?") share the household's lock (ADR 0027, stage 3).
- The shared shopping-list link shares the household's lock (ADR 0027, stage 3).
- Last paid prices share the household's lock (ADR 0027, stage 3).
- Walking orders per market share the household's lock (ADR 0027, stage 3).
- Market notes share the household's lock (ADR 0027, stage 3).
- E2E specs share one `afterPost` helper from `fixtures.ts` instead of seven copies.
- Removed the unused, unanchored Chefkoch ID helper; `WebRecipeId.RecipeIdFor` is the only recipe ID rule on the C# side.
- Groups share the household's lock (ADR 0027, stage 3): saving a person and their household switch is one step.
- The ingest, the Docker image and the container start read the .NET target framework from `Directory.Build.props` instead of a hard-coded `net11.0`, so the next .NET major needs no edits there.
- Tests: the endpoint tests for people and groups share one host setup (`ProfileHostTestBase`) instead of two copies.
- The price E2E test no longer fails when another test clears the ticked-off lines at the same moment; `TestResults/` is ignored by git.
- Theme, language and chosen market chains are now remembered for 400 days like every other preference (was 365).
- The accessibility gate now opens every bottom sheet on the main pages and checks it in light and dark.
- Deleting a person removes their diary and account link in one step under the household lock (ADR 0027 stage 2); people, diary and accounts now share that lock.
- The health report flags a recipe DB written with a newer schema than the running app reads (for example after rolling back the image), so the 6-hourly ops check reports it.
- Household data files now hang off one household folder with one shared lock (ADR 0027); the week plan is the first store on it.
- Preference cookies (language, theme, news, notes, market chains) are written by one shared helper with the same safe attributes.
- The week plan reads recipes through the same fail-safe query as the diary instead of its own catch-all.
- The browser extension's detail-page tests stop the page observer after each case, so a late re-render no longer fails CI at random.
- The ingest finds the scoring CLI through `DAOLICIOUS_CLI_DIR` when set, instead of only the Debug build folder.
- The recipe DB carries a schema version (`PRAGMA user_version`), and one contract file (`data/recipes-db-contract.json`) is tested by both the ingest and the app; `/ops/status` shows the version of the DB and of the app (ADR 0026).

## 2026.12.07

### New
- **Your chains**: On the markets page, tap the chains you shop at; the list and the map then show only those, and your own markets always stay. <!-- spot:/shopping/markets market-chains -->
- **Print lists**: The shopping list and the week plan now have a printer button too: a calm page with empty boxes to tick off, or the week for the fridge door. <!-- spot:/shopping shop-print -->
- **Delete your account**: In your access settings, "Delete my account" removes your passkeys, device links and extension token after a confirm step; the household's people, recipes and lists stay. The last person with access cannot delete their account. <!-- spot:/profile -->
- **Substitute for most of you**: When no substitute works for everyone at the table, the recipe page names the one that helps the most people, and for whom the ingredient stays a problem. <!-- spot:/recipe/* recipe-why -->
- **Report for your doctor**: In the diary, "Report for your doctor" puts the last 2, 4 or 12 weeks on one page: the person's intolerances and own experience, how often which complaints came, the hints and every entry with day and time. "Print or save as PDF" makes paper or a file to bring along. <!-- spot:/diary diary-report -->
- **Elimination diet in the diary**: "Follow an elimination diet" walks you through three phases: avoid for 10 to 14 days, then test one food at a time and mark it as a test, then eat by your results. The diary counts the days and shows what followed each test food. Hints only, ideally with your doctor or dietitian. <!-- spot:/diary diary-phase -->
- **Hints in the diary**: After ten meals, three of them followed by complaints, the diary shows which ingredients and which kinds of load (rich in histamine, releases histamine, lactose …) came up before complaints more often than otherwise, and what you ate often without any. Under "More" you can put suspects onto your "Does not tolerate" list. Counting only, a hint for you and your doctor, never a diagnosis. <!-- spot:/diary diary-hints -->
- **Food and symptom diary**: Under Settings → Health (or the app icon's shortcut), "Diary" keeps what you ate and how you felt, by day: a recipe from the collection or anything typed, and complaints with how strong they were. "Tolerated it?" answers show up there too. Only you see your own diary. It gives hints for you and your doctor, never a diagnosis. <!-- spot:/diary diary-add -->
- **What didn't agree with you?**: When an ingredient was in several recipes someone did not tolerate, their page under Settings points it out ("in 2 of 3 recipes"), and one tap notes it under "Does not tolerate it". <!-- spot:/profile people-list -->
- **Your own walking order**: When you have chosen where you shop, "Walking order" on the market lets you move departments up or down until they match your walk through that store. The shopping list follows it whenever you shop there, for everyone in the household. <!-- spot:/shopping -->
- **Check an ingredient**: Type an ingredient into the recipe search, for example "cream", and above the recipes you see what it means for each person of "Today for": suits, which substitute helps, or that there is none, with the reason. <!-- spot:/ search -->
- **Download everything**: On the "Privacy" page, "Download everything" saves people, groups, shopping list, week plan, markets, notes and all recipes as one ZIP file, for your own records or to take along. <!-- spot:/privacy -->
- **Shopping list by department**: On the shopping list, what you still need is now sorted the way you walk through a store: fruit and vegetables, bread, meat and fish, dairy and so on, each under a short heading. A substitute sits where you find it (oat cream in the chilled shelf, not next to the cream). Your own entries and things already on the list before this update show under "Other". <!-- spot:/shopping -->
- **Learn from "not tolerated"**: When someone answers "No" under "Tolerated it?" on a green or yellow recipe, the recipe page now lists its ingredients with histamine or lactose and asks which one it might have been. Tap them and "Note in profile" adds them to that person's "Does not tolerate it" list, so the traffic light takes them into account from then on. <!-- spot:/recipe/* -->
- **Your own tolerance**: In the settings, each person can now list ingredients they tolerate anyway and ones they don't tolerate. The traffic light follows that experience: a tolerated ingredient no longer counts for histamine or lactose, one that isn't tolerated always does, and the recipe page says why. Diets and allergies still apply. <!-- spot:/profile -->
- **Where are you shopping?**: On the shopping list your markets now come open and near first. Tap "Shop here" and that market moves on top of the list with its notes, its own-brand lines and the route, for everyone in the household until the list is emptied. <!-- spot:/shopping -->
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
- **Own items in the right aisle**: Items you add to the shopping list yourself now get a department. "Automatic" guesses it from the ingredients of your recipes, or pick one, so the line sits in your walking order. <!-- spot:/shopping shop-add -->
- **Fairer "What didn't agree with …?"**: On a person's page, an ingredient that was also in many recipes they tolerated now comes further down, and the line says so ("but also in 2 of 3 tolerated ones"). <!-- spot:/profile -->
- When no substitute suits everyone at the table, the shopping list now adds the one that helps most as its own line ("instead of cream, for Robin") next to the original, which stays marked for the others. <!-- spot:/shopping -->
- **Calm week plan**: An empty week now greets you with a small drawing and the next step, and if the recipes can't be reached for a moment, your plan still shows with a calm note instead of an error page. <!-- spot:/week plan-empty -->
- Own recipes from a photo, text or your own notes now get their times and servings on the check page, so the amounts follow "Today for" and the cooking mode knows the times right away. <!-- spot:/import -->
- Under "Settings", people, household and access are now one thing: the household comes first, everyone else under "Other people", and each person's page holds what they eat, the switch "Part of the household" and their access. You invite someone right from their page, and your own passkeys and "Sign out" are on your page. <!-- spot:/profile people-list -->
- Vegan gratins and casseroles no longer turn red: cream (also the Swiss "Rahm") baked in the oven now gets oat or soy cooking cream as a substitute, like in sauces. <!-- spot:/recipe/* -->
- On the shopping list, the market of your last trip now comes first among the open ones and says "Shop here again", so the next shop starts with one tap. <!-- spot:/shopping -->
- The recipe list opens faster with many recipes: they are read once and kept until something changes. <!-- spot:/ filter-sheet -->
- **What to look for when buying**: Many substitutes now come with a short shopping hint, for example "in a can, at least 15 % fat" for coconut milk. You see it on the shopping list under the swapped item and on the recipe page under the substitute. <!-- spot:/shopping -->
- "Fill the week" now varies the dishes: it does not plan the same main ingredient on two evenings in a row (no chicken after chicken), as long as other green recipes are left. <!-- spot:/week plan-fill -->
- Ticked-off ingredients now carry over between the recipe page and the cooking mode, and in the cooking mode you can tick them in every step under "You'll need", too. <!-- spot:/recipe/* ingredients -->
- "Tolerates it anyway" and "Does not tolerate it" in a person's settings are now chips like "Doesn't like": type an ingredient or pick a suggestion from the recipes, tap a chip to remove it. <!-- spot:/profile -->
- "Doesn't like" also works with words typed in English or Spanish: "garlic" or "aceitunas" now find the ingredient when the recipe is shown in that language. <!-- spot:/profile -->
- "Settings" is now a short overview: every person and group opens on its own page, so the page no longer scrolls on and on. <!-- spot:/profile -->
- Help, tours, news and feedback have moved out of "Settings" to the question mark at the top right. <!-- spot:/help -->
- "Doesn't like" is now entered as chips: type an ingredient, pick a suggestion from the recipes or press Enter, tap a chip to remove it. <!-- spot:/profile -->
- On the shopping list you can now add items without a connection too: they wait on your phone, marked "Added without a connection", and land on the list as soon as you are back online. <!-- spot:/shopping -->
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
- Week plan: the "Back to this week" link is now underlined, so it stands out without relying on colour.
- The diary and its doctor report stay open when the recipes can't be read for a moment: your entries remain, a meal is still logged as text, and a calm notice says what is missing.
- Week plan: past days are now toned down by colour instead of fading out, so their text stays easy to read.
- Screen readers now read the "Shop here" button on the shopping list with the same words you see, followed by the market's name.
- The "New" card no longer offers a vague "View" that only opens the change log: it shows "Show me" for a tour through what is new, and "All news" when there is only a fix to read about.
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
- The recipe import in the ingest is split into `importer`, `refresh` and `recipe_images`; `import_recipes` keeps only the command line (878 lines before).
- Accessibility in CI covers nine more pages on the phone (markets list, diary and its report, news, language, person settings, cooking mode, the two how-to pages); map tiles are answered with a blank tile so the markets page checks the same everywhere. The markets note button keeps its visible text as accessible name.
- The ingest's two optional Claude helpers (structural roles, translations) share one module `llm_client.py` for the answer cache, the structured request and the environment settings; behaviour, models, timeouts and cache files are unchanged.
- Verdict API tests share one request helper and one error assertion instead of 18 copied arrange blocks (`VerdictEndpointsTests.cs`, duplication sweep).
- The recipe row of the list and of the tolerable alternatives, the "recipe not found" state and the iPhone/Android switch of the setup guides are shared components instead of copies.
- Accessibility in CI: axe-core checks the main pages and a recipe page in light and dark on the phone and fails on serious or critical violations (`e2e/tests/a11y.spec.ts`).
- The flicker check of the UI (`check-ui/interaction.cjs`) covers people and groups again: it adds a second person and a group, then opens and saves the group.
- Better logging: the ingest writes its diagnostics through Python `logging` (stdout stays the line protocol the app reads), and failed loads of the recipe list, recipe page and cooking mode go to the app log and the error journal instead of a debug-only trace. The recipe list no longer shows a raw error message.
- Every response now carries browser security headers (no framing, `nosniff`, referrer and permissions policy) and a Content Security Policy in report-only mode, checked page by page in the E2E suite.
- CI blocks new copy-pasted code (jscpd, only clones the base does not have yet); the idea agent turns existing duplication into small cleanup rows once a week.
- The recipe database now uses SQLite's write-ahead log: the app keeps reading while an import or the re-rating after a deploy writes, instead of waiting for it.
- Changelog entries are now one file per change in `changelog.d/`, merged into the changelogs at startup, so parallel pull requests no longer conflict on the changelog.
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
- Setup guide for sharing at `/guide/share` (`ShareGuide`, `GuideArt`, `css/guide.css`):
  device from `?device=` or the user agent, drawn SVG steps, no screenshots or logos.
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
