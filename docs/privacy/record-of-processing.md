# Record of processing activities

Draft (nDSG art. 12, GDPR art. 30). Controller and contact: see [README](README.md#roles)
and open point 3 there. Data subjects: account holders, the people a household sets up
(including children), guests who answer an invitation. All data sits on the Fly.io volume
in Frankfurt unless a recipient is named. Retention periods name the constant in the code
that enforces them, so a change there shows up here in review.

**Backups apply to every row:** Fly.io volume snapshots, 14 days, and a daily backup
file in the private GitHub repo, 14 days (ADR 0009). Deleted data leaves the backups
about 14 days after it leaves the app.

| # | Activity and purpose | Data | Recipients and transfers | Retention |
|---|---|---|---|---|
| 1 | **Rating recipes per person**: traffic light, substitutes, groups, "Today for" | names, intolerances, allergies, diets, thresholds, dislikes, learned tastes taken back (`profiles.json`, `groups.json`), a profile photo if one is added (`person-photos/`, deleted when it is replaced, removed or the person goes); health data | none | until the person or household deletes it |
| 2 | **Food diary**: meals, complaints, cofactors, patterns, doctor report | entries per person (`DiaryStore`); health data | none; the doctor report leaves only when the person shares it themselves | entries older than 730 days are dropped at the household's next diary change (`DiaryEntry.KeepDays`); no timer purges an unused diary yet (README, open point 6) |
| 3 | **Week plan, shopping list, pantry, markets** | meals per day and which dishes were exchanged there, who picked which dish in a vote (`dish-votes.json`), list items, chosen markets, prices | Bring! only when the person sends the list | past plan days older than 62 days are dropped at the next plan change (`MealPlanStore.KeepDays`), votes after the same time at start-up, when the week plan is shown and at the next vote (`DishVoteStore.Expire`), and the picks of a deleted person or guest with them (`DishVoteStore.Sweep`); shared shopping session 6 hours (`ShoppingListStore.TogetherLifetime`); what the app added or took out lately (`history.json`, `cooked.json`; the latter also what each person answered right after cooking, tolerated or not and stars, until it is undone) 30 days (`HistoryStore.KeepDays`); the rest until deleted |
| 4 | **Recipe import and own recipes**, recipes drafted from leftovers or for a missed dish | URLs, recipe text, photos, PDFs, notes, own photos, recordings of people telling a recipe with their name and photo (`recipe-voices/`); for a draft the dish name or leftovers, what is avoided at the table (health data, without saying by whom) and the person's words on what the last version lacked | the recipe website; Meta or TikTok for post text; Anthropic (USA) for reading, translating, classifying and drafting; the app never adds names or profiles and never sends recordings | upload files deleted once read, drafts after 3 days (`DraftStore.Lifetime`); deleted recipes after 7 days (`RecipeTrash.KeepDays`) |
| 5 | **Plate photo** in the diary | the photo, plus titles and main ingredients of the household's recipes | Anthropic (USA) | photo deleted by the ingest once read; the match is offered for 24 hours (`DraftStore.PlateLifetime`) |
| 6 | **Label photo, receipt, menu photo** | photo of a product label, a receipt or a menu | Anthropic (USA); barcode numbers to Open Food Facts | photo deleted once read; draft folder after 3 days |
| 7 | **Guests** | name and intolerances given with consent on the guest form, their pick in the vote on that meal | none; only the inviting household sees them | the day after the meal, or up to 7 days while the household decides to keep them (`GuestVisit.KeepDecisionDays`); kept guests until deleted |
| 7a | **Link for a host** (`/host/{token}`) | what the chosen people together do not tolerate and do not like, without names; stored are only the link's hash, the day, person ids and two counters (`host-guides.json`); health data. What the host has checked (list, recipe, link, photo) is kept about two hours, photos only until read; a recipe goes to the household only when the host shares it | whoever has the link, without sign-in; photos, whole recipes and texts to translate go to Anthropic | until the end of the day of the meal, at most 60 days, or until someone in the household ends it (`HostGuideStore`) |
| 8 | **Accounts and sign-in** | account name, device names, public passkey part, invitation tokens | none | sign-in cookie 180 days (`AccountSetup.SignInLifetime`), invitations 7 days (`AccountStore.InvitationLifetime`); accounts until deleted (today on request via feedback) |
| 9 | **Reminders** | push subscription of the device, chosen time | Apple, Google or Mozilla push service; payload end-to-end encrypted | until switched off or the push service drops the subscription |
| 10 | **Feedback** | message text, app version, UI language, no name | GitHub (USA), private repo issue | pending until filed (at most 200); filed log `feedback-filed.jsonl` without a limit yet (README, open point 2) |
| 11 | **Operations**: error log, request timings, web vitals, app start times | error messages and stack traces, per area timings, web vitals with the day; for an opening of the installed app also the time of day it was reported, the load type and the area; no ids | GitHub issue `prod-error` (paraphrased) | error log last 500 entries (`ErrorJournal.MaxEntries`); web vitals 7 days (`WebVitals.DaysKept`); timings and the last 30 app start times in memory until the next deploy |
| 12 | **Usage counters** | how often a page or action is used per month, no person, household or recipe | none | 13 months (`UsageCounters.MonthsKept`) |
| 13 | **Markets map** | the visible map area | Overpass servers (OpenStreetMap data); the browser loads tiles from OpenStreetMap | not stored by the app |
| 14 | **List opens in the shop** (per device: after a yes to the app's question, or where the location was already allowed for the app; off again in the settings) | the location, compared with the saved markets on the phone only; the server gets the market, like one chosen by hand | none | the location is not stored |
| 15 | **A person in own words**, allergy card | what somebody wrote about a person's intolerances, a photo or PDF of an allergy card (health data; the card usually shows the name) | Anthropic (USA): the photo, and only those sentences the app could not read and somebody chose to send | photo deleted once read; words deleted when the person is saved, else after 24 hours (`DraftStore.PersonLifetime`) |

## Technical and organisational measures

- Passkeys only, no passwords; household gate on every store (ADR 0027); `/ops/*` behind
  the site password, the agent key (status only) or an account of the operator household.
- TLS everywhere, HSTS one year, strict CSP and the security headers of `SecurityHeaders`;
  a weekly ZAP scan (`zap.yml`) and CodeQL.
- Runtime makes no LLM calls (CLAUDE.md); LLM calls run in the ingest with recipe content
  and, for a drafted recipe, the restrictions it has to keep to. The prompts never carry a stored
  profile; what a person does not tolerate goes only from an allergy card or sentences somebody sends (row 15).
- Data portability: "Download everything" (`DataExport`) and restore (`DataRestore`).
- Exactly one machine and a capped number of households and accounts (`CapacityCheck`).
