# Sharing the diary with a doctor: the report stays a document the person hands over, no read-only link

> How the feature works and why. Formerly ADR 0051 (2026-12-08); kept as a feature description since the feature is live.

## Context

Wish 29 (Marvin, 2026-12-08, [big-directions.md](../plans/big-directions.md#29-sharing-with-a-doctor-or-dietitian)):
a doctor or dietitian should see a person's diary report, with explicit consent. The
backlog row 29b asked for "a revocable expiring access to the diary report, every view
visible to the person", and left the ADR to decide whether a read-only link is worth an
extra unauthenticated page; if not, the feature is the report plus consent and the link
goes to `rejected.md`.

What exists today:

- The diary is personal (ADR 0025): `DiaryAccess` shows a diary only to the account linked
  to the person, or to every account of the household for people without one (children,
  people who never sign in). Every diary page and endpoint goes through it.
- The report `/tagebuch/bericht` (ADR 0025 stage 3) shows one person over 2, 4 or 12 weeks:
  the person's settings (intolerances, phase, test foods, FODMAP groups, not tolerated and
  tolerated foods), counts of meals and complaints, the counted hints, nutrition per day
  (wish 12f), and every entry with its free-text note. "Print or save as PDF" uses the
  browser's print dialog; on the phone that dialog also shares the PDF to mail, messengers
  or the files app.
- Unauthenticated pages exist with a random token of which only a SHA-256 hash is stored,
  an expiry and `LoginThrottle`: account invitations (ADR 0015), the shopping share link,
  the agent key (ADR 0038) and, proposed, the guest form ([features/guests.md](guests.md)). None of them shows
  health data; the guest form only collects it.
- `share-recipe-link` was rejected (2026-12-07) because an unauthenticated page would
  publish data that is already shareable as text.

## How it works

1. **No link to the report.** The report is not served on an unauthenticated page, not
   with a token, an expiry or a view log. The person hands the report over as a document
   (PDF via the print dialog, or paper), as today. The reasons are in "Rejected
   alternatives"; the line goes to `docs/product/rejected.md`.
2. **Consent is what the person puts in.** Wish 29b becomes "choose what the report
   shows": on the report page one "Contents" sheet (standard sheet, switches) next to the
   period. Parts, each on or off:
   - *Settings* (intolerances, phase, tests, FODMAP groups, tolerated and not tolerated
     foods), on by default;
   - *Overview and hints* (counts, complaint kinds, counted hints), on;
   - *Nutrition* (wish 12f), off by default (not every doctor visit is about it);
   - *All entries*, on; with a separate switch *Notes* (the free-text note of each entry),
     **off by default**, because notes are where people write things about others or
     unrelated private matters.
   The choice is part of the URL (`?teile=…`) like the period, so reloading and printing
   keep it; nothing is stored, no new store. An unknown or missing value means the
   defaults.
3. **The document says what it is.** The printed report ends with one line: created on
   (date and time, household time zone), for whom, the period, and which parts are
   included or left out ("Notes and nutrition left out"). A reader can see that the document is
   a chosen excerpt and when it was made; no claim beyond that.
4. **Only those who may see the diary.** The report keeps going through `DiaryAccess`; no
   new rule. A person with a linked account is the only one who can create their report
   (the household admin cannot, rule 2 of ADR 0025). For people without an account, the
   household's accounts can, as for the diary itself (parents for a child).
5. **No sharing log.** The app cannot know whether a PDF was printed, sent or deleted, so
   it records nothing about it; a log that only records taps would suggest control the
   person does not have. What was handed over is the document itself.

## Consequences

- No new unauthenticated page, no new store, no token, no change to the data contract or
  to the runtime path (the report stays a read over the diary and the DB, ADR 0001).
- 29b is a small change of the report page: one sheet, a URL parameter, a filter over the
  sections that already exist, the footer line, locale keys in all languages, a phone E2E
  test for the sheet. The help gets one question ("How do I give my doctor my diary?")
  that names the parts, the default for notes and the print dialog's share.
- A doctor who wants an update needs a new PDF from the person. That is the point: each
  handover is a decision of the person.
- If a practice later asks for structured data (e.g. a CSV for a dietitian's software),
  the nutrition CSV export (wish 12g, #248) is the pattern: a file the person downloads and sends.
- Should DAOlicious go public (17f) and a real need for live access show up, a new ADR replaces
  this design and also covers third-party privacy terms, link previews and
  revocation of copies; the link stays rejected until then.

## Rejected alternatives

- **Signed, expiring, revocable read-only link with a view log** (the original 29b). The
  infrastructure exists (hashed token, expiry, throttle), so the cost is not the code. It
  is rejected because:
  - it would be the first page without sign-in that shows health data, the most sensitive
    data the app holds; everything else of that kind is behind passkeys;
  - a link travels further than a document: forwarded mail, practice systems, link
    previews and mail scanners that open every URL (each of them would show up in the
    "view log" as a visit, so the log could not tell the person who actually read it);
  - revoking does not undo anything once the page was saved or printed, so "revocable"
    promises more than it can keep;
  - a doctor documents what they were shown; a dated document fits a medical record better
    than a page that changes after the visit;
  - it adds a third-party privacy notice and a new kind of data flow that the app does not
    need while it serves one household (CLAUDE.md: private for now).
- **Account for the doctor** (read-only member of the household). Needs an account and a
  passkey for every practice, mixes household members with outsiders and breaks the
  household boundary of ADR 0036.
- **Sending the report by mail from the app.** Needs a mail service (account, cost,
  rejected for sign-in on 2026-12-07) and puts the app between the person and the doctor;
  the phone's share sheet already does it.
- **Remembering the chosen parts per person.** One more stored setting for a choice made a
  few times a year; the defaults cover the usual case and the URL keeps the choice while
  the person is on the page.
