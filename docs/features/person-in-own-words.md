# A new person in own words

> How the feature works and why (2026-12-25).

## Context
Adding a person meant going through six sheets and a list of more than fifty choices. Most people
can say in one sentence what somebody does not tolerate, or hold an allergy card in their hand. A
missed or misread allergy is dangerous, so what is understood is only ever a proposal.

## How it works
1. **Where.** On top of `/profile/person/new` and of the page a new account lands on
   (`PersonWordsForm`): a text field, and a button for photos or a PDF of an allergy card. The
   lists stay right below and work as before.
2. **The app reads the words itself** (`PersonReader`, `person-words.json`): German, English and
   Spanish words for every setting, the household's ingredient names, and the cross-reactions of
   the allergy picker (`TraitLeads`). No model, no network. A statement counts as understood only
   when the app knows every word of it, so "only cooked", a typing error or "no nut allergy" never
   pass unnoticed.
3. **A review page** (`/profile/words/{id}`, `PersonWordsPage`) shows one switch per setting with
   the words it comes from. Doubtful ones say "Bitte prüfen". What was not understood is listed.
   Nothing is stored before the person confirms, and everything switched off is no answer.
4. **Claude reads the rest, only when asked.** Under the open sentences a button sends exactly
   these sentences, without the name they start with. A photo can only be read this way; the
   line beside the button says so before it is taken. One call in a background job
   (`ImportJobKind.ReadPerson`, `person_words.py`), at most 20 a day per household. Without
   `ANTHROPIC_API_KEY` both buttons are hidden.
5. **Both readings check each other** (`PersonReview`). The model answers with settings from a
   fixed list and quotes the words. A quote that is not in the text, and anything only one of the two
   found, is proposed with "Bitte prüfen". What neither placed is listed as not taken over.

## Rules that keep it safe
- **Never milder.** There is no proposal for small amounts, "cooked is fine" or "tolerated", and on
  a stored person `PersonChoice.Apply` only adds: the stricter diet of the two stays.
- **Doubt stays switched on.** A switch starts off only on evidence: a word for eating or tolerating
  that stands with the food, and beside it only words known to be harmless ("verträgt Milch"). "Can" or
  "may" alone prove nothing ("may have coeliac disease"); a word for a reaction, an illness or a limit
  ("schwer", "kaum") rules it out. A first name is a guess and could be a "hardly" the app does not
  know, so "Robin verträgt Milch" stays on with "Bitte prüfen"; "Robin: verträgt Milch" is sure. The
  other way to start off is an allergy that merely can go together with a food (dust mites and shellfish). A "not" at the end of a list counts for all of it ("verträgt Nüsse, Milch und Eier
  nicht"); where it may count for one food only ("verträgt Nüsse, aber Milch nicht"), all stay on with
  "Bitte prüfen".
- **Untouched switches follow the next reading.** Only what the person changed by hand is kept when
  Claude has read the rest, so a food first read as tolerated is not left off by accident.
- **A dislike never hides an allergen.** "Like" can mean "such as" ("can't eat nuts like almonds"), so
  next to a word for eating or avoiding the allergen itself is proposed.
- **Traces come with their food.** A confirmed "auch Spuren" also saves the food itself.
- **Nothing is dropped silently.** One found food does not settle a sentence: it stays listed until
  the answer covers every word the app did not know. Too many single foods for the list, or too many entries on a
  photo, stop with a message. After saving with open parts the person page asks to add them.
- "Milch" by itself proposes milk and lactose, "kein Fleisch" vegetarian, both to be checked.

## Privacy
The words and the answer sit in a draft folder (`kind.txt` = `person`), never in an address. The
folder is deleted when the person is saved, else after 24 hours (`DraftCleanup`). The photo is
deleted right after reading, on success and on failure. A text that is too long waits in such a folder
too, so it can be shortened, and is deleted with the next try.
The model is told not to write down names, birth dates or doctors from a card.

## Limits
Other languages are only read by Claude. Fine settings (small amounts, uncertain foods) are left to the
person page. Not in the native app yet.
