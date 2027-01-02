# Data contract of recipes.db

`recipes.db` (SQLite) is the boundary between the Python ingest, which writes it, and the C#
runtime, which only reads it (and deletes single rows from the trash, ADR 0013). The contract is
versioned ([ADR 0026](adr/0026-versioned-db-contract.md)).

| What | Where |
|---|---|
| Machine-readable contract (tables, columns, types, versions) | `data/recipes-db-contract.json` |
| Schema and migrations (writer) | `ingest/daolicious_ingest/write_db.py` (`create_schema`, `SCHEMA_VERSION`) |
| Reading | `src/DAOlicious.Data/SqliteRecipeQuery*.cs`, `RecipeTranslations.cs`; versions in `RecipeDbSchema` |
| Contents of `flags_json` | `src/DAOlicious.Ingest.Cli/Dtos.cs` (`RecipeOutputDto.CurrentFlagsVersion`, ADR 0007) |
| Tests on both sides | `ingest/tests/test_db_contract.py`, `tests/DAOlicious.Data.Tests/RecipeDbContractTests.cs`, `tests/DAOlicious.Ingest.Cli.Tests/FlagsVersionContractTests.cs` |

## Versions

- **`schemaVersion`** (`PRAGMA user_version`): which tables and columns a file has. The ingest
  stamps it after all migrations and never lowers it. `0` = file from before the stamp.
  `/ops/status` shows `schema.db` (the file) next to `schema.app` (the newest version this
  app knows). A file newer than the app (`schema.db > schema.app`, e.g. after an image
  rollback) turns `health` to `Degraded` (health check "schema"; `/healthz` stays 200), which
  the 6-hourly ops check reports.
- **`flagsVersion`** (column `flags_version`, per row): the format of `flags_json`. Rows with an
  older version are read as "legacy" (flags only for the default profile) until the ingest
  re-rates them (ADR 0019). Version 7 ([ADR 0070](adr/0070-knowledge-gaps-as-flags.md)) also stores every line a
  rating list does not know, as a flag with `gap` (`unknown` or `histamine`); a pure gap flag
  has an empty load, so a reader that ignores `gap` rates it as before. Version 8 ([ADR 0071](adr/0071-heat-state-per-flag.md)) adds
  `heat` (`heated`, `raw` or `unknown`) and `heat_labile` (pollen kinds cooking removes) to flags
  with a pollen kind; a reader that ignores them counts the line as raw, as before. Version 9
  ([ADR 0073](adr/0073-homemade-ingredients-as-stored-flag-overlay.md)) adds `via` (the id of the
  household's homemade recipe) to flags carried from it in `recipe_homemade_flags`; a reader that
  ignores it rates the same. Version 10 adds the `gap` kind `allergens` (the histamine list knows the
  line, nobody checked its allergens and lactose); a reader that does not know it reads `unknown`. Products (`full_label`) may also
  carry the kind `unlabelled` (a flavouring or yeast extract: allergens and lactose are settled by the labelling rules, other traits are open,
  [ADR 0032](adr/0032-products-as-one-line-per-ingredient-recipes.md)); it came without a new version, because an older reader
  takes it for `unknown` and stays on the safe side. Version 11 adds
  the trait `Rye` next to `Gluten`. Saved menus are not re-rated by themselves (products only since schema 19), so an older
  row reads as "may be rye" where its gluten leaves that open (`GrainKinds.OldFlagMayBeRye`), and wheat among its traces as "wheat and maybe
  other cereals" (`GrainKinds.OldTracesMayBeRye`). Known limit: a product whose only trace was the Open Food
  Facts tag `en:rye` stored no trace at all before version 11, so it shows none until it is fetched again (a row
  without `source_json`). Version 12 ([ADR 0097](adr/0097-foods-only-the-steps-name.md)) adds flags for foods
  only the steps or the title name, with `named_in` (`step` or `title`), further words of the steps for it in `also_named`, and no line in `ingredients_json`;
  they stand behind the flags of the lines. The scorer takes them from `mentions` of its input.
  Optional fields of a substitute added without a new version, because a reader that ignores
  them shows the substitute as before: `ratio` (ADR 0034) and `units`
  (`[{"from": ["Blatt"], "per": 6, "amount": 0.75, "unit": "TL"}]`: the substitute in its own
  unit for an original measured in one of `from`; `Stück` also matches a line without a unit), and
  `cooks` (`true` for the cooked form of the same food, [features/pollen-food-fit.md](features/pollen-food-fit.md)
  point 6: its `remaining` keeps the line's pollen kinds and the runtime lifts the flag's `heat_labile`
  kinds for a person who takes them cooked; a reader that ignores it never chooses that substitute), and
  `cooked_away` (pollen kinds of `remaining` that cooking took away because the line is `heated`: the
  substitute takes the heat state of its line, and the runtime lifts them for a person who takes them
  cooked; a reader that ignores it counts the substitute as raw, as before), and `shelved_as` (what the
  substitute is on the shelf when its shown name also holds the food of the line, `Glutenfreier Kuchen` for
  `Glutenfreier Kuchen mit Äpfeln`; `departments.py` and `ingredient_icons.py` go by it, the runtime does not read it).
  Optional field of a flag added the same way: `histamine_measured`
  (`{"group": "raw-milk-cheese", "source": "CB20", "samples": 20, "median": 18.38, "mean": 59.37, "max": 389.86}`,
  mg/kg, `median` left out when the source gives none; [ADR 0075](adr/0075-measured-histamine-as-detail.md)):
  detail under "Why?", never read by the verdict.
  Optional fields of an ingredient line in `ingredients_json`, added the same way (a reader that
  ignores them shows the line as before; the rules stamp re-rates older rows): `department`
  (ADR 0024), `basic`, `tastes` (`["hot"]`) and `split` (`{"step": 4, "at": "pot" | "dish" |
  "serve"}`: the 1-based step in `instructions_json` at which the line goes in, and how one
  portion is kept without it; missing = no split; never on written variants or own versions;
  [ADR 0076](adr/0076-split-point-per-line.md), `split_point.py`) and `icon` (id of a drawn
  icon in `wwwroot/img/ingredients.svg`, lower-case letters and `-`; missing = none;
  `ingredient_icons.py`, [features/ingredient-icons.md](features/ingredient-icons.md)). Every
  substitute (suggestion and alternatives) in `flags_json` carries its own `icon` the same way.
  `rated_as` is the food the recipe makes of a name with two meanings ("hörnchen" cooked al dente
  are "hörnchennudeln", `crescents.py`): the scorer looks the line up by it, while
  `canonical_name` stays the name the steps, links and texts use; missing = `canonical_name`.

| Schema version | Change |
|---|---|
| 1 | First stamped version: `recipes` (20 columns), `recipe_translations`, `ingest_meta` |
| 2 | `recipes.nutrition_json`: nutrient values per ingredient line, coverage, not-counted and negligible lines ([ADR 0031](adr/0031-nutrition-as-its-own-axis.md), wish 12c); NULL = not computed. Inside the JSON, without a schema change: `scores` (wish 12e) with the Nutri-Score letter and plate parts for the original and the default substitution plus the default picks per flag; missing when any non-negligible line was not counted. JSON version `v: 2` (wish 44b, [plans/nutrient-gaps.md](features/nutrient-gaps.md), still schema 2): a vector may carry calcium in mg as its ninth value, left out when the food table has none; readers take `v: 1` and `v: 2`, a vector with eight values has unknown calcium |
| 3 | `products`: products from Open Food Facts, one row per barcode (ADR 0032, wish 13b) |
| 4 | `recipe_variants`: written variants of a recipe, one row per recipe, base and the swaps it resolves (column `concerns`, `line=substitute` joined with `\|`), with their own lines (each with `replaces`: the base line it stands for, -1 = new), steps, flags, times and the list of changes ([ADR 0034](adr/0034-recipe-variants.md), wish 15c) |
| 5 | `recipes.season_json`: month masks per region for seasonal lines and the recipe ([ADR 0039](adr/0039-seasonal-calendar-as-stored-month-masks.md), wish 19b); NULL = no seasonal line or not rated since |
| 6 | `recipe_households`: which household has which recipe (`recipe_id`, `household_id`, `added_at`; [ADR 0036](adr/0036-households-as-tenants.md) decision 5, wish 17b). Created with a `home` membership for every existing row; a row without any membership counts as `home`'s, so a reader without the table (older file) shows everything to household one |
| 7 | `recipes.techniques_json` and `recipe_variants.techniques_json`: kitchen techniques per stored German step (`[{"step", "at", "id"}]`, [features/techniques.md](features/techniques.md), wish 34b); NULL = not tagged yet, `[]` = nothing found |
| 8 | `storage_rules`: how long an opened, refrigerated food keeps (`id`, `position` = match order, `words_json`, `unless_json`, `opened_days`, `source`, `source_url`; [features/pantry.md](features/pantry.md) point 5, wish 20d), replaced from `ingest/daolicious_ingest/storage_rules.json` on every ingest run; a file without the table shows no opened hint |
| 9 | `recipes.step_media_json`: picture and video link per stored step, aligned with `instructions_json` (`[{"image": "/recipe-images/<id>-s1.jpg", "video": "https://…"}]`, either may be null; [features/step-media.md](features/step-media.md), wish 41b, `step_media.py`); NULL = the page had none, or an older row. Re-rating keeps it, a re-import refreshes it |
| 10 | `recipes.step_tags_json`: tags per stored step, one list per step parallel to `instructions_json` (`[["kids"], []]`, [features/kids.md](features/kids.md) point 5, wish 26b, `kids_steps.py`; `"oven"`: needs the oven, [features/one-field.md](features/one-field.md), `step_appliances.py`); NULL = not tagged yet. Written variants carry no step tags |
| 11 | `recipe_variants.title`, `recipe_variants.nutrition_json`, `recipe_variants.servings`: a household's own version of a recipe (row with `base = own:<household>`, empty `concerns`; [features/our-version.md](features/our-version.md), wish 43b, `own_version.py`); NULL = the base's title, values and servings. Re-imports keep `own:*` rows; changes add the kinds `removed_ingredient` and `removed_step` (index in the original) |
| 12 | `recipes.source_hash`: hash of the recipe's text (title, raw lines, steps; `variant_store.source_hash`, the same hash own versions and written variants store), so the app can say "the original was changed since" by comparing two stored strings ([features/our-version.md](features/our-version.md) point 5); NULL = older row, backfilled from the stored text when the ingest next opens the file |
| 13 | `product_labels`: a household's own label photo of a product Open Food Facts has no German list for (`household_id`, `barcode`, the `products` columns without `source_modified`, `saved_at` instead of `fetched_at`; [ADR 0032](adr/0032-products-as-one-line-per-ingredient-recipes.md) addendum, `label_extract.py`, `product_import --label`). Read only for that household, and only while the `products` row has no German list (`state` other than `ok`); never written by an Open Food Facts refresh |
| 14 | `freezer_rules`: how long a cooked dish frozen at home keeps its quality (`id`, `position` = match order, `words_json` matched against the dish title, empty = every other dish, `unless_json`, `frozen_months`, `source`, `source_url`; [features/meal-prep.md](features/meal-prep.md) point 4), replaced from the `freezer` part of `storage_rules.json` on every ingest run; a file without the table shows no freezer hint |
| 15 | `recipe_image_tones`: one calm colour per recipe photo (`image_path` = the web path in `recipes.image_path`, `tone` = `#rrggbb` average of the photo, NULL = unreadable; [design README](design/README.md), "photo first", `image_tones.py`), so the recipe page tints the photo's place before it is painted. Keyed by the photo, not a `recipes` column, so a re-rating keeps it; written by the import, filled in for older photos when the re-rating opens the file; a file without the table shows the neutral surface |
| 16 | `recipes.source_categories_json`: the portal's own categories and keywords as scraped (`["Hauptspeise", "Geflügel"]`, `categorize.source_categories`), so the scorer can settle a generic cut's species from them when the title names none (`TraitMatcher.SpeciesOfRecipe`) on the import and on every re-rating; NULL = none known (photo, text, older row; older web rows are filled from their page on quiet starts, `categories_backfill`, ADR 0019 addendum). An import path that knows no categories keeps the stored ones. The app does not read it |
| 17 | `recipes.finds_json`: hard-to-find lines (`[{"line", "key", "what", "what_names", "where", "where_names", "alternatives"}]`, `line` = index into `ingredients_json`), each alternative shaped like a substitute in `flags_json` with its own load in `remaining` ([features/hard-to-find.md](features/hard-to-find.md)); NULL = no such line, or an older row until it is re-rated |
| 18 | `homemade_links` (`household_id`, `canonical_name`, `recipe_id`, `linked_at`; key household and canonical name): in that household, every line of the ingredient is the household's own recipe. `recipe_homemade_flags` (`recipe_id`, `household_id`, `flags_json`, `flags_version`, `verdict`, `has_unfixable_core`, `links_stamp`; key recipe and household): the recipe's flags for a household that links one of its lines, read in place of `recipes.flags_json` for that household ([ADR 0073](adr/0073-homemade-ingredients-as-stored-flag-overlay.md), `homemade.py`). Written only by the ingest; a file without the tables reads as "no links". An own version (`own:<household>`) gets no overlay: its row in `recipe_variants` is rated with the links in place, recorded in `ingest_meta` (`homemade_own:<household>:<recipe>`) |
| 19 | `products.source_json`, `product_labels.source_json`: the fields of the product answer (or the checked label) the rating was read from, as they came (`product_import.source_of`), so a rule change re-rates scanned products too, traces and amounts included ([ADR 0032](adr/0032-products-as-one-line-per-ingredient-recipes.md) item 7, `product_rerate.py`); NULL = an unknown product, or an older row until it is fetched again: that one is re-rated from its `lines_json`. The app does not read it |
| 20 | `discoveries` (`id`, `source_url`, `portal`, `title`, `total_time_minutes`, `lines_json`, `flags_json`, `flags_version`, `found_on`): recipes the nightly search read and rated, which nobody has imported ([ADR 0094](adr/0094-discover-recipes-at-night.md), `discover.py`). `lines_json` holds only `canonical_name` and `role` per line, never the recipe's text; a row is deleted after seven days. The app shows only rows of its current `flags_version`; a file without the table reads as "nothing found" |
| 21 | `web_recipes` (`id`, `source_url`, `portal`, `title`, `words`): the names of all recipes Fooby's sitemap lists, for the search by name ([ADR 0094](adr/0094-discover-recipes-at-night.md) item 9, `web_recipes.py`). `words` is the title folded like `RecipeSearch.Normalize`, for the preselection in SQL. Rows follow the sitemap; a file without the table reads as "no names" |

## Rules

- Only **add**: new columns nullable or with a default, never drop, rename or retype one, never
  recreate a table. The DB on the Fly volume holds real data, and an older app image (rollback)
  must still read a newer file.
- The reader keeps working without a new column (`ColumnOrNull`, `pragma_table_info`).
- A new table or column changes, in one PR: the contract file (and the table above),
  `SCHEMA_VERSION`, `RecipeDbSchema.KnownVersion`, the migration in `create_schema`, the reader.
  The contract keeps a fingerprint of the tables per schema version (`tablesFingerprints`,
  frozen in `test_db_contract.py`), so a changed table list without a new version fails CI.
  A new `flags_json` format raises `flagsVersion` in the contract and in both constants.
  Step by step: skill `.claude/skills/change-schema`.

## Recipe IDs

`recipes.id` is `chefkoch-<digits>` for a Chefkoch recipe and `web-<16 hex>` (SHA-256 of the
canonical URL) for every other page (`scrape_web.recipe_id_for_url`). The Verdict API derives
the same ID from a URL to find a stored recipe without importing it again
(`WebRecipeId.RecipeIdFor` in `DAOlicious.Web`). Both sides read the shared fixture
`ingest/tests/fixtures/web_recipe_ids.json`; a change to the URL normalisation changes both
and the fixture in one PR, and changes the ID of already stored rows (re-import duplicates).

## Menu photo (wish 14c, ADR 0033)

Two job files in the draft folder, not in `recipes.db`, versioned on their own (`v: 1`):

- `menu.json`, written by `daolicious_ingest.menu_photo` and corrected on the review page:
  `{ "v": 1, "language": "it", "dishes": [{ "name", "type": <dish type of
  hidden-ingredients.json or null>, "lines": [{ "text": <menu wording>, "de": <German food
  name>, "main": <bool> }] }] }`.
- `dishes.json`, written by `menu_photo --rate` through `DAOlicious.Ingest.Cli rate-dishes`
  (input: the dishes with `canonical_name` per line): `{ "v": 1, "dishes": [{ "name",
  "lines": [{ "text", "likely", "canonical_name", "role" }], "flags": [<same objects as
  flags_json>], "likely": [<canonical names of flags that are only likely>], "flags_version" }] }`.
  `canonical_name` and `role` (`Defining`/`Supporting`) are optional (null for a line that
  names no food and in menus kept before they were added); the runtime uses them for the
  party's own experience (`RecipeEvaluation.WithOwnExperience`), like recipe lines.

A dish guessed from a plate photo ([features/plate-photo.md](features/plate-photo.md)) goes through
the same `rate-dishes` command as one dish and is kept as `dish.json` in the plate folder. Its
input lines may also carry `likely` and `grams` (`[low, high]` per serving); output lines then
carry `grams` and `per_100g` (nutrients in contract order, ADR 0031; missing when the food table
lacks the food), and `unrated: true` for a food no list knows. The dish also carries `language`
(`de`, `en`, `es`), and foods the person added are lines with `typed: true` in that language: the
command finds their German name (`TypedFoods`) or the line they mean. The output line lists the
words it stands for in `typed`, so the app knows which food came back. Menus leave all these
fields out.

The web app keeps the rated dishes in the household's `menus.json` (flags as a JSON string,
read with the recipes' flag parser). Tests on both sides: `test_menu_photo.py`,
`MenuRatingTests`, `MenuDraftTests`.

## A host's ingredient list

Job files in the draft folder, never in `recipes.db`. The app writes one input: `text.txt` (a list), `url.txt`
(a page or post), `input/` (photos, PDF), or `text.txt` with an empty file `whole` (a whole recipe). `rated.json` is written by
`daolicious_ingest.host_list` ([features/host-guide.md](features/host-guide.md)): `{ "title":
<first line when it is the dish's name, else "">, "ingredients": [<same objects as
ingredients_json>], "headings": [<positions of lines that may be a name instead of a food>], "flags": [<same objects as flags_json>], "flags_version", "uncertain": [<lines that were hard to read>] }`. For
everything but a list the ingest also writes what it read: `recipe.json` (as in a draft) and `text.txt`. The app
(`RatedList`) gives no answer for another flags version. Tests on both sides: `test_host_list.py`,
`RatedListTests`.
