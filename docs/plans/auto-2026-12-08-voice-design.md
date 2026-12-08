# Voice in the cooking mode: design (wish 22a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 22a
(`voice-design`), direction 22 of [big-directions.md](big-directions.md#22-voice-in-the-cooking-mode).
Decision: [ADR 0043](../adr/0043-voice-in-the-cooking-mode-on-device-only.md).
Mock-up: [`docs/design/mockups/voice.js`](../design/mockups/voice.js).

## Problem and benefit
While cooking, hands are wet, floury or holding a pan. Today the cooking mode needs a tap or
a swipe for every step and every timer. Saying "weiter" or "Timer starten" keeps the phone
clean and the cook at the stove. Hearing a step read aloud helps when the phone stands at
the back of the counter. This is plain convenience for every household, and for people
with an intolerance it keeps the attention on the substitute in the step instead of on the
screen.

## Alternatives considered
- **Server-side or cloud recognition** (Whisper on Fly, a speech API): audio from the
  household's kitchen would leave the device, a running cost and a new account. Rejected
  by direction 22 and principle "no data to third parties".
- **Any browser recognition, cloud or not** (`webkitSpeechRecognition` as it is): Chrome's
  default and Safari both send the audio to their vendor's servers. Rejected: the app
  cannot promise "no audio leaves the device" there. Only the on-device mode counts.
- **Free dictation with an LLM to understand the intent:** no LLM at runtime
  (`CLAUDE.md`), and a fixed command set is more reliable in a noisy kitchen.
- **Wake word ("Hey DAOlicious"):** needs always-on listening and a keyword model; the
  browser offers neither on the device. The toolbar switch is the explicit start.
- **Voice everywhere in the app:** the cooking mode is the only place where hands are not
  free. Everywhere else the OS's own voice control (Voice Control, Voice Access) already
  works, because every control has a visible name (WCAG 2.5.3, a11y gate).

## Fit (developer.md 4b)
1. **Flow and navigation:** voice lives only in the cooking mode, inside its top bar
   (`cook__bar`), next to the existing "screen stays on" mark. No new page, tab or
   settings section. The switch is per device (`localStorage`), like the lock-screen
   timer switch of ADR 0021, because microphone and voices belong to the device, not to
   the person. Help: one question on the existing cooking help (`/anleitung`).
2. **Concepts:** no new store, no server state. The commands drive the same functions the
   buttons already call (`cooking.js`: next, back, start timer of the step, cancel timer;
   `timer-hero.js` +1 min). Read-aloud speaks the stored step text the page already shows
   (with the substitute that `StepIngredients` puts next to it). Nothing new to rate.
3. **Design system:** the switch is an `icon-btn` with `aria-pressed` (existing pattern of
   the bar). Two new icons, `mic` (on state through `aria-pressed`, no struck-out second icon)
   and `speaker` for read-aloud, in `Icon.razor`, added to the `/design` catalogue. A listening state is a small
   pulsing ring on the button in `--color-accent`, honouring `prefers-reduced-motion`
   (static ring). The "heard" feedback is a short floating status pill
   (`role="status"`): today only the reconnect notice has that look (`.reconnect-bar`,
   `connection.css`), so 22b lifts it into a shared `.status-pill` in the design system
   (doc and `/design` catalogue) and both use it. No new colour.
4. **Code architecture:** pure browser feature like the timers (ADR 0021, decision 4): a
   new script `wwwroot/js/cook-voice.js` (auto-loaded, `PageAssets`), talking to
   `cooking.js` through the existing `window.daoCook` object. The command words per
   language are UI texts: keys in `Locales/*.json` (ADR 0008), rendered by the page into
   `data-voice-*` attributes, so the script holds no language data. No server code, no
   network, nothing in Domain or Data. Recorded in ADR 0043.

## Design

### Availability (feature detection, never browser sniffing)
The switch is shown only when the browser has `SpeechRecognition` with on-device
processing (`processLocally` and the static `SpeechRecognition.available()`):
- `available({ langs: [lang], processLocally: true })` is `"available"`: voice can be
  switched on.
- `"downloadable"`: the first switch-on asks once "Sprachpaket laden (einmalig, bleibt auf
  dem Gerät)?" and calls `SpeechRecognition.install(...)`; the browser downloads its own
  model, not from our server.
- `"unavailable"` or no API: the button is not shown at all; the read-aloud button stays
  (speech synthesis works without recognition). The help explains which browsers can do
  it today, without promising more.
- Recognition always runs with `processLocally = true`. If the browser rejects that, voice
  switches off with the message "Sprachsteuerung geht auf diesem Gerät nur über das
  Internet. Darum bleibt sie aus." It never falls back to cloud recognition.

As of 2026-12, Chrome and Edge on desktop and Android offer on-device recognition
([MDN `processLocally`](https://developer.mozilla.org/docs/Web/API/SpeechRecognition/processLocally),
[MDN `available()`](https://developer.mozilla.org/docs/Web/API/SpeechRecognition/available_static)).
Safari on iPhone and iPad (every iOS browser is WebKit) does not expose it, so on an iPhone
only read-aloud is offered. Real on-device commands on iOS come with the native app
(18c, `SFSpeechRecognizer` with on-device recognition); noted under "Ideas for later".

### Commands (fixed set per UI language, everything else ignored)
| Action | de (also de-CH, gsw-zh, gsw-be) | en | es |
|---|---|---|---|
| next step | „weiter“, „nächster Schritt“ | "next", "next step" | „siguiente“, „siguiente paso“ |
| previous step | „zurück“ | "back", "previous" | „atrás“, „anterior“ |
| read step | „vorlesen“, „nochmal“ | "read", "repeat" | „leer“, „repite“ |
| start the step's timer | „Timer starten“ | "start timer" | „iniciar temporizador“ |
| +1 minute on the running timer | „eine Minute mehr“ | "one more minute" | „un minuto más“ |
| stop the running timer | „Timer stoppen“ | "stop timer" | „parar temporizador“ |
| stop listening | „Stopp“ | "stop listening" | „deja de escuchar“ |

- Matching: lower-case, punctuation and diacritics folded, the transcript must **equal**
  or **end with** one phrase (so "okay weiter" works, a sentence that only contains
  "weiter" in the middle does not). Only final results count. Pure function
  `matchCommand(transcript, phrases)` in the script, unit-tested with Vitest like the
  extension's scripts (or Jest-free plain tests run by the E2E harness, decided in 22b).
- "Timer starten" with several times in the step starts the first one not yet running;
  with none it says "In diesem Schritt gibt es keine Zeit."
- The Swiss German UIs use the standard German phrases: recognition models exist for
  `de-CH` as a locale of standard German, not for the dialects. The recognition language
  is the UI culture's language (`de-CH` for de-CH, gsw-zh, gsw-be; `de-DE`, `en-US` or the
  page culture, `es-ES`).

### Listening
- Off by default on every device. The switch turns listening on for this cooking session;
  the choice is remembered per device, but after a reload the page asks the browser again
  and shows the button "off" until the person taps it once (browsers need a user gesture
  for the microphone anyway).
- Continuous recognition (`continuous = true`), restarted on `end` while the switch is on
  and the page is visible; stopped when the page is hidden, when the cooking mode is left,
  and after 30 minutes without a recognised command (a calm status pill "Sprachsteuerung
  pausiert", one tap resumes). This keeps the microphone indicator honest.
- While read-aloud speaks, recognition pauses, so the app does not hear itself.

### Read-aloud
- A second `icon-btn` "Vorlesen" (new icon `speaker`; `play` would read as "start" next to
  timers) on every step screen, next to the
  step label, and the command „vorlesen“. Speaks the step text of the current screen, then
  "Dafür brauchst du: …" with the step's ingredients (substitute names when the step uses
  one). Uses `speechSynthesis` with a local voice of the UI language where the browser marks
  one `localService`; if only network voices exist, the button is hidden (same rule: no
  text leaves the device).
- Optional "automatically read each new step" is **not** in 22b (one switch only); idea
  for later.

### UI (draft wording, German; keys in `Locales/*.json` for all five languages when built)
- Bar button, off: aria-label "Sprachsteuerung einschalten"; on: "Sprachsteuerung
  ausschalten", `aria-pressed="true"`, ring.
- First switch-on, once per device: a sheet (existing `sheet` component) with
  "Sag „weiter“, „zurück“, „vorlesen“ oder „Timer starten“. Was du sagst, bleibt auf dem
  Gerät." and the button "Los geht's". Then the browser's own microphone prompt.
- Feedback per recognised command: status pill with the action ("Weiter") for 1.5 s,
  nothing for ignored speech.
- Microphone denied: status pill "Ohne Mikrofon geht die Sprachsteuerung nicht." and the switch
  goes back to off.
- Help question: "Kann ich den Kochmodus mit der Stimme steuern?" with the command list,
  "only on the device" and which browsers.

## Architecture
- `DAOlicious.Web`: `CookingMode.razor` renders the button, the read-aloud button and the
  `data-voice-*` phrase lists from `Locales` (one line each; the bar may move into a small
  `CookBar.razor` component if `CookingMode.razor` would pass the 450-line limit); new
  `wwwroot/js/cook-voice.js` and `wwwroot/css/cook-voice.css`; `.status-pill` shared
  with the reconnect notice; `cooking.js` exposes
  `next`, `back`, `startTimer`, `stopTimer` on `window.daoCook` (today it exposes the
  timers for `timer-hero.js`); help text; icon `mic`; `/design` entry.
- No change to Domain, Data, Knowledge, ingest, API or the extension. No network at
  runtime, no server state, nothing in the household folder.
- Offline: works offline where on-device recognition is installed (that is the point of
  on-device); `sw.js` caches the new script like the others.

## Stages
- **22b `voice-commands`**: everything above: availability check, switch with first-use
  sheet, command matching for de/en/es, read-aloud button and command, help text, tour
  step on the switch (`tour: voice`), icon and `/design` entry. Tests: unit tests for
  `matchCommand` (all phrases, prefix noise, diacritics, ignored sentences) and
  `availability` (mocked API states); E2E (phone) with a stubbed `SpeechRecognition`
  (`page.addInitScript`) that emits "weiter" and asserts step 2 is shown, "Timer starten"
  starts the step timer, "Stopp" turns the switch off, and that without the API the switch
  is absent and no console error appears.

## Test strategy
See 22b. The real microphone is never used in CI; the stub replaces the API, the same way
the passkey tests replace the authenticator.

## Risks
- **Browser support is narrow** (no iPhone recognition today): read-aloud still works
  there, the help says so plainly, and the native app is the later path. Building it now
  costs little because it is feature-detected and off by default.
- **API still moving** (`processLocally` is new): feature detection on every start, and the
  hard rule "never fall back to cloud" means a change can only switch voice off, never leak
  audio.
- **Kitchen noise and false triggers:** fixed phrases, final results only, end-of-utterance
  match. A wrong "weiter" costs one "zurück".
- **Microphone permission fatigue:** asked only after the person turned voice on.

## Acceptance criteria
- ADR 0043 accepted, plan and mock-up in the repo, ideas row 22b matches the stage.
- Mock-up rendered at 390 px in light and dark.

## Out of scope
- Any product code (stage 22b).
- Voice outside the cooking mode, wake words, free dictation, diary entries by voice.
- Cloud recognition or voices, any server-side audio.
- Automatic read-aloud of every step, voice selection, speech rate.

## Ideas for later
- Native on-device recognition on iOS once the app exists (18c/18e), same command set.
- "Read each new step aloud" as a second switch.
