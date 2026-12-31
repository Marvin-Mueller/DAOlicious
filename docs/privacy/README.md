# Privacy pack

Status: **draft for the maintainer's review before the app goes public**. Not legal advice;
written from the code as it is on master, with the sources named below. Each document says
what is still open. Keep it true: a PR that adds a data file, an outside service or a
retention period updates the record of processing and the `/privacy` page together.

| Document | For |
|---|---|
| [Record of processing](record-of-processing.md) | Every processing activity: purpose, data, people, recipients, transfers, retention (nDSG art. 12, GDPR art. 30) |
| [Data protection impact assessment](impact-assessment.md) | Risks of the health data and the measures against them (nDSG art. 22, GDPR art. 35) |

The page people read is `/privacy` (`PrivacyPage.razor`, texts `Privacy.*` in the
Locales). It says the same in plain words; these documents add the legal frame.

## Which law applies

- **Today (one household and the households it invites):** the app is run by a private
  person. Processing purely for personal or household purposes is outside the nDSG
  (art. 2 para. 2 let. a) and the GDPR (art. 2(2)(c)). Invited households are other
  people, though, so the operator already acts as a controller towards them; the
  documents are written as if the law applied in full.
- **Once public:** the operator is the controller under the Swiss nDSG and, because the
  app is offered to people in the EU and hosted in Frankfurt, the GDPR (art. 3(2)).

## Roles

| Who | Role |
|---|---|
| Whoever runs the instance ("Who runs the app" on `/privacy`) | Controller |
| Fly.io (hosting, volume snapshots; data centre Frankfurt) | Processor |
| GitHub (daily backup, feedback and error issues in a private repo) | Processor |
| Anthropic (Claude API: reading imports, translating, drafting recipes, plate and label photos, receipts, menus, allergy cards and sentences about a person on request) | Processor (DPA with SCCs is part of the Commercial Terms) |
| Apple, Google, Mozilla push services | Transport only, end-to-end encrypted payload |
| Overpass servers, Open Food Facts, Meta, TikTok, YouTube, Vimeo, Bring! | Independent third parties; no data about people goes to them |

## Legal basis

| Data | nDSG | GDPR |
|---|---|---|
| Intolerances, allergies, diets that follow from them, complaints and diary entries (health data, nDSG art. 5 let. c no. 2, GDPR art. 4(15)) | sensitive personal data; disclosure to third parties only with explicit consent (art. 6 para. 7 let. a, art. 30 para. 2 let. c, art. 31) | explicit consent, art. 9(2)(a) |
| Guests' names and intolerances | explicit consent on the guest form (required switch, `GuestEndpoints`) | art. 9(2)(a) |
| Accounts, passkeys, lists, plans, recipes | performance of the service the person asked for | art. 6(1)(b) |
| Error log, request timings, web vitals, usage counters, backups | legitimate interest in a working, safe service | art. 6(1)(f) |

Consent can be withdrawn at any time by deleting the person, the entries or the whole
household (`/privacy`, "Deleting"); processing before that stays lawful.

## Transfers outside Switzerland and the EU

- **Anthropic (USA):** only recipe text, imported files and photos; the app never adds names or
  profiles; a plate photo goes with recipe titles and main ingredients, a drafted recipe
  with what is avoided at the table (without saying by whom) and what the last version lacked;
  a photo of an allergy card goes with everything on it, and sentences about what a person does not
  tolerate only when somebody sends them. By default the API
  deletes inputs and outputs within 30 days and does not train on them
  ([retention](https://privacy.claude.com/en/articles/7996866-how-long-do-you-store-commercial-api-data),
  [training](https://privacy.claude.com/en/articles/7996868-is-my-data-used-for-training));
  flagged usage-policy violations are kept up to 2 years. The DPA with standard contractual
  clauses is incorporated in the Commercial Terms
  ([DPA](https://privacy.claude.com/en/articles/7996862-how-do-i-view-and-sign-your-data-processing-addendum-dpa)).
- **GitHub (USA):** backup files and issues. Covered by GitHub's DPA.
- **Fly.io:** US company, data stays in the Frankfurt region.

## Open before going public

1. **Explicit consent at sign-up:** today people enter their own intolerances, but no step
   asks for consent in so many words. Add a required consent switch (like the guest form)
   to the first profile and to invitations, with a link to `/privacy`.
2. **Filed feedback** (`feedback-filed.jsonl`) has no retention period yet; cap it
   (for example 12 months) or drop the text once the issue exists.
3. **Name the controller and a contact address** on `/privacy` (today: "via feedback").
4. **Swiss addendum to the SCCs** for Anthropic and GitHub: check that the DPAs cover
   transfers under the nDSG (FDPIC recognises the EU SCCs with Swiss adaptations).
5. **Have the maintainer or counsel review** this pack and the `/privacy` text.
6. **Timed purge of old diary and plan entries:** `DiaryStore` and `MealPlanStore` drop
   entries past `KeepDays` only on the next change, so an unused diary keeps older health
   data. Purge on startup or daily, then `/privacy` can promise a fixed period.
7. **Encrypt the daily backup** before it goes to GitHub (ADR 0009), so the
   USA transfer carries no readable health data.
