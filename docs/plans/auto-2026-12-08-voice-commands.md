# Voice in the cooking mode (wish 22b)

Status: done · 2026-12-08 · origin: automatic (developer agent), wish 22b
(`voice-commands`). Design: [auto-2026-12-08-voice-design.md](auto-2026-12-08-voice-design.md),
[ADR 0043](../adr/0043-voice-in-the-cooking-mode-on-device-only.md), mock-up
`docs/design/mockups/voice.js`.

## Problem and benefit
While cooking, hands are wet or full. "weiter", "Timer starten" or "vorlesen" keep the phone
clean and the cook at the stove. The design stage (22a) settled privacy (recognition on the
device only), the command set and the place in the flow; this stage builds it.

## Alternatives considered
All alternatives of the design (cloud recognition, any browser recognition, LLM intents, a
wake word, voice everywhere) stay rejected for the reasons given there. Two smaller choices
in this stage:
- **Remember "on" per device across reloads:** the design mentioned it, but browsers need a
  tap for the microphone anyway and the design itself shows the switch "off" after a
  reload. Only "first-use sheet seen" is stored (`localStorage`), nothing else.
- **Plain JS unit tests (Vitest) for `matchCommand`:** would add a test runner to the web
  project. The pure functions are exposed as `window.daoVoice` and tested in the E2E harness
  instead (design: "decided in 22b").

## Fit (developer.md 4b)
1. **Flow and navigation:** only inside the cooking mode: the switch in the cooking bar next
   to the "screen stays on" mark, the read-aloud button at the end of each step label. No
   new page, tab or setting. Help gets one question; the news item points at "Cook step by
   step" on the recipe page (`spot: /recipe/* recipe-cook`), the way into the feature.
2. **Concepts:** no new store or server state. Commands call the same functions the buttons
   use (`window.daoCook`: `go`, `startStepTimer`, `stopTimer`, `plusMinute`, added next to
   the timer functions `timer-hero.js` already uses). Read-aloud speaks what the screen
   shows (label, step text, "You'll need: …" with the substitute notes).
3. **Design system:** existing `icon-btn` with `aria-pressed`, existing `sheet` for the
   first-use explanation. New icons `mic` and `speaker` in `Icon.razor`. The reconnect
   notice's look became the shared `.status-pill` (connection.css, design README, `/design`
   catalogue); the voice feedback uses it. No new colour.
4. **Code architecture:** pure browser feature as in ADR 0043: `wwwroot/js/cook-voice.js`
   and `wwwroot/css/cook-voice.css` (auto-loaded), component `Components/UI/CookVoice.razor`
   for the switch, phrases and sheet; `CookingMode.razor` gets two lines. Nothing in
   Domain, Data, ingest, API or the extension; no network, no LLM.

## Design
- **Availability:** the switch shows wherever `SpeechRecognition.available` exists; the
  question `available({langs, processLocally: true})` is asked only on the first tap, never
  on page load (some Chromium builds without a speech engine crash the tab on it, and the
  cooking mode must never be at risk from an optional feature). "unavailable" says "only over
  the internet" and puts the switch away for the visit. The
  recognizer is created with `processLocally = true`; if the browser does not keep that
  flag, voice switches off with the "only over the internet" pill. Errors `network` and
  `language-not-supported` switch it off the same way; never a cloud fallback.
  "downloadable": a pill says the browser loads its speech pack, and switching on calls
  `SpeechRecognition.install(...)` (the browser's own model, not from our server).
- **Read-aloud:** shown only when `speechSynthesis` offers a voice marked `localService` for
  the UI language (exact culture first, then base language). Recognition pauses while it
  speaks.
- **Commands:** phrases per UI language as Locales keys `Cook.Voice.Say.*` ("|" between
  alternatives), rendered into `data-say-*`; Swiss German UIs use the standard German
  phrases with recognition language `de-CH` (the UI culture). Matching: folded (case,
  accents, punctuation), equal to or ending with a phrase, longest phrase wins, final
  results only.
- **Listening:** continuous, restarted on `end` while on and visible; stops when the page is
  hidden, the cooking mode is left, after 30 minutes without a command, or when a
  recognizer ends more than five times in ten seconds (no restart loop).
- **Feedback:** status pill for 1.5 s with what was done ("Weiter", "Timer läuft"); "no time
  in this step" when the step has no timer; denied microphone and cloud-only say so for
  4 s and turn the switch off.

## Test strategy
E2E on the phone profile (`e2e/tests/cook-voice.spec.ts`) with stubbed `SpeechRecognition`
and `speechSynthesis` (like the virtual authenticator for passkeys): first-use sheet once,
`processLocally` and the recognition language set, next/back across a split step, a sentence
with "weiter" in the middle ignored, timer start and stop, "no time" pill, "Stopp" turns it
off, read-aloud text, no switch without the API, no switch for cloud-only recognition while
read-aloud stays, and the pure `matchCommand` (prefix noise, accents, punctuation, Spanish).
The real microphone is never used.

## Risks
- Narrow support (no iPhone recognition today): read-aloud still works there, the help says
  so. Feature detection on every page load; an API change can only switch voice off.
- False triggers in a noisy kitchen: fixed phrases, end-of-utterance match, final results.

## Acceptance criteria
- The switch appears only with on-device recognition; commands work in de, de-CH, gsw, en, es.
- Read-aloud only with a local voice. No network request from the feature.
- Help question, news item, `/design` entry, E2E green on the phone profile.

## Out of scope
Voice outside the cooking mode, automatic read-aloud of every step, voice selection and
speech rate, native iOS recognition (comes with the app, 18c/18e).
