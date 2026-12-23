# Personal thresholds: suggested from counting, stored in the existing settings

> How the feature works and why. Formerly ADR 0035 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 16 ([big-directions.md](../plans/big-directions.md#16-learn-personal-thresholds)): from
the diary and "Tolerated it?", the app should notice what a person tolerates in small amounts
and offer to count those as fine. Several pieces exist or are on their way:

- ADR 0028 (#192, `trait-dose`): an amount class `small`/`large`/`unknown` per flag and trait
  for traits with a published threshold per serving (fructose, sorbitol; FODMAP groups in 8c),
  and the per-person mask `SmallAmountsFine`.
- ADR 0029: options belong to the trait as a strictness ("Avoid | Small amounts ok"), shown in
  the picker's "How strict?" rows. No second switch list.
- "Own experience" (#70, #79): `IntoleranceSettings.Tolerated` lifts an ingredient's
  histamine and lactose load completely, `NotTolerated` makes it count whatever the list says.
- ADR 0025: diary hints are deterministic counts with minimum numbers, and the "Fine" list
  already names foods eaten at least four times without complaints afterwards.

What is missing is a rule that turns those counts into a concrete offer, and a way to say
"parmesan is fine **in small amounts**" for one ingredient. Histamine has no published
threshold per serving (SIGHI rates foods, not doses), so the amount class of ADR 0028 cannot
exist for histamine; the only honest "small" for a single ingredient is the person's own
experience, in grams.

## How it works
1. **Counting, not inference.** A pure, deterministic rule in the domain
   (`ThresholdSuggestions`, next to `DiaryPatterns`) reads the person's counted meals (the same
   input as the diary hints: diary meals plus "Tolerated it?" answers, `DiaryHints.Meals`) and
   returns offers. No LLM, no probabilities, no diagnosis wording. A meal counts as
   **tolerated** when no complaints followed within the diary window (`DiaryPatterns.Window`)
   and its day is recorded (confirmed "Ohne Beschwerden" or with a complaint entry,
   `DiaryPatterns.Known`; a day without either is unknown and not counted), or the answer was "Yes"; as **not tolerated** when complaints followed or the answer was
   "No", whatever else was in the meal (conservative on purpose).
2. **Two kinds of offer, one rule.**
   - **Trait** (16b): the person avoids a dosable trait without `SmallAmountsFine`, and within
     the last **90 days** at least **5** tolerated meals had that trait only in class `small`,
     and **no** not-tolerated meal had the trait at all. Offer: "count small amounts of
     fructose as fine".
   - **Ingredient** (16c): an ingredient that counts against the person (a histamine or lactose
     load, or a dosable trait), not on `Tolerated` or `NotTolerated`, with at least **5**
     tolerated meals with a known amount within 90 days and **no** not-tolerated meal with it
     (all spellings of a food count together, "Clementine" and "Klementine").
     Never for a line that also carries a trait the person avoids and that has no published
     threshold (EU allergens, diets): an allergy is not a matter of amount.
     Offer: "count up to *X* g per serving as fine", where *X* is the **median** of the
     tolerated amounts, rounded **down** to a step of 5 g (1 g below 10 g). Half of the
     person's good experiences had more than that, so the offer stays below what they ate.
   The numbers are constants in the rule, like the diary hints; at most **2** offers show at
   a time, trait offers first, then by tolerated count.
3. **The answer goes into the settings that already exist.** No third list:
   - a trait offer sets the trait's bit in `SmallAmountsFine` (ADR 0028, the "How strict?"
     row of ADR 0029 shows "Small amounts ok");
   - an ingredient offer adds the word to `Tolerated` **with an amount**: `Tolerated` entries
     become `{ word, maxGramsPerServing? }`. No amount (today's entries, and words typed by
     hand) keeps today's meaning, "tolerated in any amount". JSON stays readable both ways: a
     plain string is an entry without an amount.
   Nothing changes without the person's "Yes". "Not now" is stored per person and offer
   (`threshold-dismissed` entries in the diary store, ADR 0025 rule 1, with the count at that
   time); the same offer comes back only after 30 days **and** 3 more tolerated meals.
4. **Undo anytime, in the place where the setting lives.** After "Yes" the hint shows "Undo"
   until the page is left; later the person changes it on the person page: the trait's
   "How strict?" row, or the "Own experience" chip, which shows the amount ("Parmesan · bis
   10 g") and can be edited or removed. A "No" in "Tolerated it?" for a recipe with that
   ingredient at a larger amount does not remove the threshold by itself; it is offered as a
   suspect as today (#79), and noting it moves the word to `NotTolerated` (the existing rule:
   the new experience wins).
5. **Ingest stores grams per serving per flagged line.** The verdict needs the amount of a
   line, which only the ingest can compute (ADR 0001). The flag gets `grams` (grams of the food
   per serving, from the unit conversion that ADR 0028 rule 2 and the nutrition ingest
   (ADR 0031) already do), left out when it cannot be computed. Contract change with
   `flags_version` and the automatic re-rating (ADR 0019), in stage 16c.
6. **Runtime only compares.** `VerdictRule` lifts a line's histamine and lactose load (and its
   dosable traits) for a person when the line matches a `Tolerated` entry **and** either the
   entry has no amount, or the line's stored `grams` is known and at most the entry's amount.
   Unknown grams always count (as ADR 0028 rule 3). In a group the strictest member decides,
   as today. A lifted line stays visible under "Why?" with "bis 10 g ok für dich".
7. **Diary snapshot keeps the amount.** A logged recipe meal stores, per food, the amount
   class per trait and the grams per serving as stored at that moment (ADR 0025 rule 3: a read,
   no rating). Older entries without them count for the trait offer only through "Tolerated
   it?" answers (read from the current flags, as the hints do today) and not at all for the
   ingredient offer. Free-text meals never count for an offer: they have no amount.
8. **Where it shows.** The offers live in the diary's hints (`DiaryHintsPanel`): a short
   "Vorschlag" block at the top of the panel, above the "More" disclosure, so it is seen
   without opening anything; each offer is a `diary-hint` row (name and count, as in the
   existing "Ohne Beschwerden dabei" list) with "Ja, zählen" and "Nicht jetzt". The offers have
   their own minimums and show even before the general hints have enough meals. No new page,
   tab, section or setting. Not during a running elimination phase (ADR 0025): then the
   person avoids on purpose, and a FODMAP reintroduction writes its own result (ADR 0029
   rule 2). Visibility follows `DiaryAccess`.
9. **Text without diagnosis.** "Deine Notizen zeigen …", never "du verträgst"; under the
   offer the line that the diary already carries: test your own threshold, talk to your
   doctor or dietitian. No medical promise (CLAUDE.md).

## Consequences
- The runtime stays a comparison of stored fields with the profile; the only new stored field
  on the recipe side is `grams` per flag.
- Stage 16b needs only ADR 0028 (amount classes in flags and the `SmallAmountsFine` mask) plus
  the diary snapshot of amount classes; it adds no contract change of its own.
- Stage 16c widens `Tolerated` and the flag contract; everything that reads `Tolerated`
  (`VerdictRule`, `ToleranceSuspects.Note`, the person page, the export) learns the amount
  in the same PR.
- The counting thresholds (5 meals, 90 days, median, rounding) are a product choice, not a
  medical one; they are named in the help text so a person can see why an offer came.
- People who never use the diary still get offers from "Tolerated it?" answers alone, for
  traits only (no amounts there before 16c's snapshot).

## Rejected alternatives
- **Suggest from the largest tolerated amount**: one big portion that went well would set the
  limit; the median stays below most good experiences.
- **Learn automatically, without asking**: changes ratings behind the person's back and reads
  like a diagnosis; ADR 0025 and rejected.md rule out judging for the person.
- **A separate "thresholds" list or page**: a third place for "does this person tolerate X",
  next to `Tolerated` and the trait strictness (ADR 0029 rule 1 and 2).
- **Histamine amount classes from a published threshold**: there is none per food and
  serving; inventing one would be a medical claim.
- **Ask the "Tolerated it?" question with an amount**: more friction on a one-tap answer; the
  amount is already known from the recipe and the servings.

## Addendum: stage 16c as built (2026-12-08)
- **Stored shape of the amount (rule 3).** `Tolerated` stays a list of words; the amount of an
  entry lives next to it in `ToleratedUpTo` (word → grams per serving). Same meaning as an
  entry `{ word, maxGramsPerServing }`: an amount whose word is not on `Tolerated` means
  nothing and is dropped on every save (`ToleratedAmounts.Keep`). This keeps `profiles.json`,
  backups and exports readable by older images (a plain string list) without a custom
  converter, and every place that only lists the words keeps working unchanged.
- **Grams per flag (rule 5).** The scorer stores `grams` (one decimal) from mass units and the
  dose data's own units; where the nutrition table counted the line, its grams win (more
  units: volume through density, the food's own units). `flags_version` 6.
  The recipe page shows the stored grams on every "Why?" row, for everyone ("about 8 g per
  serving", `FlagText.Amount`: under 1 g said as such, whole grams below 50 g, steps of 5 g above).
- **What a tolerated line lifts (rule 6).** Histamine and lactose load as before, and its
  dose-sensitive traits (fructose, sorbitol); never an allergen or a diet.
- **Offer order.** A food whose only reason is a dose-sensitive trait that already has a trait
  offer (also one put off with "Not now") gets no ingredient offer of its own: one question
  per thing. Foods with an avoided trait without a threshold are found from the stored flags
  of the logged and answered recipes (`DiaryHints.NotByAmount`).
- **Editing the amount (2026-12-08):** under the "Own experience" chips, every word with an
  amount has a stepper ("Menge pro Portion", `ToleratedAmountFields`): steps of 5 g, of 1 g at
  10 g and below (as the offers round), typed when there is no script. It posts with the
  person form as `upToWord`/`upToGrams` pairs; an emptied field keeps the word with "any
  amount", larger values are capped at `ToleratedAmounts.MaxGrams`.
- **Amount in the offer (2026-12-09):** an ingredient offer carries the same stepper
  (`ToleratedAmountStepper`, shared with the person page), starting at the offer's median, so
  the person sets the amount where it is learned before "Ja, zählen". The endpoint already
  took the grams from the form and still checks them (1 to `ToleratedAmounts.MaxGrams`);
  "Nicht jetzt" posts without validating the field.
- **Own amounts under the stepper (2026-12-09):** the offer also shows the range of the
  amounts it counted ("Deine Mahlzeiten: 8 bis 30 g", or "jedes Mal 75 g" when they were all
  the same; `ThresholdOffer.Logged`, smallest rounded down, largest up), linked to the field as
  its description, so the choice rests on more than the median.
