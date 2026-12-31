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
   these sentences, without the name they start with where it can only be one (below). A photo can only be read this way; the
   line beside the button says so before it is taken. One call in a background job
   (`ImportJobKind.ReadPerson`, `person_words.py`), at most 20 a day per household. Without
   `ANTHROPIC_API_KEY` both buttons are hidden.
5. **Both readings check each other** (`PersonReview`). The model answers with settings from a
   fixed list and quotes the words. A quote that is not in the text, and anything only one of the two
   found, is proposed with "Bitte prüfen". What neither placed is listed as not taken over.

## Rules that keep it safe
- **Never milder.** There is no proposal for small amounts, "cooked is fine" or "tolerated", and on
  a stored person `PersonChoice.Apply` only adds: the stricter diet of the two stays.
- **No proposal starts switched off.** The app never reads out of a sentence that a food is tolerated:
  "all but nuts", "hardly", "milk with lactase" and a "not" at the end of a list showed that every
  rule for that sooner or later loses an allergy. Whatever a statement names starts on. Where the
  words sound like the food is fine ("verträgt Milch"), or may mean either, the row says "Bitte
  prüfen" with the whole statement, and one tap turns it off. The same holds for foods an allergy
  merely can go together with (dust mites and shellfish).
- **"Bitte prüfen" is for doubt only.** A "not" at the end counts for the whole list ("verträgt Nüsse,
  Milch und Eier nicht"), so that ordinary sentence carries no mark.
- **Words behind a food belong to it.** "Verträgt Nüsse, aber nicht roh" is listed and sent as a whole;
  "aber nicht roh" alone nobody could place.
- **"Isst Fleisch" is no diet.** It names no setting, so it is listed as not used instead of proposing
  "vegetarian".
- **What a person switched off stays off** when Claude has read the rest.
- **A dislike never hides an allergen.** "Like" can mean "such as" ("can't eat nuts like almonds"), so
  next to a word for eating or avoiding the allergen itself is proposed. So it is when a reaction follows
  ("mag keine Nüsse, ist allergisch", also in the next sentence). The reaction counts for every dislike before it
  ("mag keine Nüsse und keinen Fisch, ist allergisch"), and one in front that names nothing for those behind it.
  Words nobody understands ("muss davon erbrechen") may be such a reaction, so every dislike before them, and
  every one in the same sentence, is proposed as the allergen with "Bitte prüfen". The sentence stays listed as
  a whole, with all foods the words may be about. The price: "mag keine Pilze, wohnt in Bern" asks, too.
- **A denied reaction and an exception ask to be checked.** "Kein Problem mit Nüssen", "reagiert nicht auf Nüsse",
  "isst kein Fleisch, aber Fisch" and "Milch nicht, Fisch schon" still propose the food, with "Bitte prüfen"
  (`PersonReader.Doubts.cs`).
- **A single food is saved with all its names.** Recipes say "Karotte", "Möhre" or "Rüebli", and next to
  "carrots" the app chose the word itself. The row names them all before anything is saved
  (`PersonVocabulary.Names`); singular and plural reach each other in `TasteRule.Matches`. Two names of one food are
  therefore one switch, whether they were typed or the model answers with another name, and off stays off.
- **A name is only a name when it cannot be a food.** It is taken out of what is listed and sent, so
  "Hafer" in "Hafer verträgt sie nicht" must not pass for one. `PersonReader.Names.cs` wants proof: a
  food, an illness or "auf …" behind a verb only a person goes with, or "mein Sohn" in front. Where
  either reading is possible ("Luca verträgt Blubber nicht", "Lachs verträgt Luca nicht") the word stays
  in the sentence. In front of a colon it always stays ("Luca: Nüsse" looks like "Hirse: Nüsse"), unless "mein
  Sohn" introduces it, and so it does where an illness is only the reason ("Hafer verträgt bei Zöliakie nicht
  jeder"): a name that is sent does less harm than a food that is lost, and the page shows the
  exact words before the tap.
- **A food that is a verb, too, stays a food.** Spanish "soy" is "I am" only at the start of a clause with "alérgica",
  "vegetariano" and the like behind it; everywhere else it is proposed as soy (`verbs` in `person-words.json`).
- **Traces come with their food.** A confirmed "auch Spuren" also saves the food itself. Traces in a
  clause or sentence of their own count for the foods before it, with "Bitte prüfen". Where the app has no
  such setting (kiwi, lactose) the statement is listed as not taken over; it is not sent, Claude could
  not place it either.
- **Only the same setting covers a proposal.** When Claude reads "Meeresfrüchte" as crustaceans alone,
  the molluscs the app read stay, with "Bitte prüfen".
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
