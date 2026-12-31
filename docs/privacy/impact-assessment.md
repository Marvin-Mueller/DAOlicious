# Data protection impact assessment

Draft (nDSG art. 22, GDPR art. 35). Why one is needed: the app processes health data
(intolerances, allergies, complaints, a food diary) of several households, including
children, and sends imported content to a processor in the USA. Before going public that
counts as a likely high risk for the people concerned.

## What is processed and why

See the [record of processing](record-of-processing.md). In short: health data per person
to rate recipes and keep a diary, ordinary data for lists and accounts, operations data
without ids. The rating itself runs on the server without any outside service. Recipe
content goes to Anthropic and, when somebody has a recipe drafted, what must not be in it.
A photo of an allergy card, or sentences about a person the app could not read, go there only when
somebody sends them.

## Necessity and proportionality

- **Purpose limitation:** health data serves only the rating, recipes the person has drafted,
  the diary and its reports for that person and household. No ads, analytics, profiling across households or sale.
- **Data minimisation:** profiles hold only what the rating needs; usage counters and
  timings carry no person, household or recipe; feedback carries no name.
- **Storage limitation:** retention periods per activity in the record of processing;
  diary entries older than two years leave at the next change (a timed purge is still
  open, see risks), guests after the meal or the household's decision.
- **Rights:** access and portability ("Download everything"), correction and deletion in
  the app, whole household in the settings, accounts via feedback (to be replaced by an
  in-app step, see risks).

## Risks and measures

| Risk | Likelihood / severity | Measures in place | Still open |
|---|---|---|---|
| Health data of a household read by another household or an outsider | low / high | passkeys only, household data folders behind a gate (ADR 0027), `/ops` behind a password, CSP, HSTS, weekly ZAP scan, CodeQL, Dependabot (security updates merge even during a pause) | external penetration test before going public |
| Diary visible to others in the same household | medium / medium | a person with an account of their own sees their diary alone; others only for people who never had one; after an account is removed the diary stays private until a new invitation for that person | explain it at the moment a diary is first used, not only on `/privacy` |
| Health data leaves for the USA | low / high | prompts carry recipe content, never profiles or names added by the app (an allergy card or sentences about a person: see below); only a recipe somebody has drafted carries the combined restrictions of the people at the table (without saying whose) and, for a next version, their own words on what the last one lacked (free text, at most 300 characters), and only when they tap the button; Anthropic deletes API data within 30 days and does not train on it by default; DPA with SCCs | Swiss addendum to the SCCs (README, open point 4) |
| Health data in the backup read at GitHub (USA) | low / high | the daily backup (ADR 0009) is a release file in a private GitHub repository, readable only by the maintainer, and expires after 14 days; GitHub's DPA | encrypt the backup before upload (README, open point 7) |
| Old health data stays in an unused diary | medium / medium | entries older than two years leave at the next change; `/privacy` says so | a timed purge of old diary and plan entries (README, open point 6) |
| A plate photo shows people or a home | medium / low | the photo is deleted once read; only recipe titles and main ingredients go with it | hint on the photo button to show only the plate |
| An allergy card names a person and their allergies, and goes to the USA | medium / high | only when somebody takes the photo; the line beside the button says before that where it goes, with everything on it; the photo is deleted once read; the model writes down neither names, birth dates nor doctors; typed sentences are read on the own server and only the open ones go, on a tap of their own | the lists below do the same without sending anything |
| An allergy is missed or misread | low / high | every setting is confirmed one by one with the words it comes from; what was not understood is listed; nothing makes a setting milder | the person page shows everything that was saved |
| A verdict is read as a medical promise | medium / high | "Green" means "tolerable according to the list", disclaimer and reasons per verdict (`FlaggedIngredient`), no medical claims | dietitian review of the texts (needs the maintainer, cost) |
| Consent for health data not explicit | high / medium | guests give explicit consent; everyone else enters their own data and can delete it at any time | required consent switch at the first profile and in invitations (README, open point 1) |
| Backups keep deleted data | certain / low | backups expire after 14 days; `/privacy` says so | none |
| Server loss or ransomware | low / high | two independent backups, a restore test in every backup run (ADR 0009) | none |

## Result

With the open points of the [README](README.md#open-before-going-public) done, the
remaining risk is acceptable for a small public instance. Until then, the app stays
private (one household and the households it invites). If a later feature adds a new
kind of health data, a new outside service or analytics, this assessment is redone.
