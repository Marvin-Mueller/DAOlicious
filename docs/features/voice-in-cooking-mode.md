# Voice in the cooking mode: on-device recognition only, fixed commands, browser only

> How the feature works and why. Formerly ADR 0043 (2026-12-08); kept as a feature description since the feature is live.

## Context
The maintainer approved direction 22 (big-directions.md): hands-free "next", "back", "repeat",
"start timer" in the cooking mode, with the condition that no audio leaves the device.
Browsers offer speech recognition through the Web Speech API, but by default Chrome and
Safari send the audio to their vendor's servers. Since 2025 Chromium offers on-device
recognition (`SpeechRecognition.processLocally`, `available()`, `install()`); WebKit does
not expose it. Speech synthesis is widely available with local voices. The cooking mode
already runs timers, paging and the wake lock in the browser ([features/cooking-mode.md](cooking-mode.md)).

## How it works
1. **On-device or nothing.** Recognition runs only with `processLocally = true`, after
   `SpeechRecognition.available(...)` says the language is available (or downloadable and
   the person agreed to the one-time install by the browser). There is no fallback to cloud
   recognition, ever; where on-device is missing, the voice switch is not shown. The same
   rule holds for read-aloud: only voices the browser marks `localService`.
2. **Browser feature, no server part.** A script `wwwroot/js/cook-voice.js` drives the
   functions `cooking.js` already has through `window.daoCook`. No endpoint, no stored
   state outside `localStorage` (switch remembered per device, first-use sheet seen), no
   network, no LLM, nothing in Domain or Data. This keeps the runtime principle of
   `CLAUDE.md` and [features/cooking-mode.md](cooking-mode.md) intact.
3. **Fixed command set per UI language**, kept as UI texts in `Locales/*.json` (ADR 0008)
   and rendered into the page, matched by a pure function (normalised transcript equals or
   ends with a phrase, final results only). Everything else is ignored. The Swiss German
   UIs use standard German phrases with recognition language `de-CH`.
4. **Off by default, explicit and bounded listening:** one `aria-pressed` switch in the
   cooking mode's top bar, per device. Listening stops when the page is hidden, the
   cooking mode is left, read-aloud speaks, or after 30 minutes without a command.
5. **Read new steps aloud (wish 45c):** a second switch in the top bar reads each step the
   person moves to (`dao-cook-step` from `cooking.js`, never the step the page opens on), per
   device (`localStorage`), off by default. It needs only a local voice, not recognition.
6. **iOS:** no recognition until WebKit offers on-device mode or the native app (ADR 0037)
   brings `SFSpeechRecognizer` with on-device recognition. Read-aloud works there now.

## Consequences
- Privacy promise is simple and true: "Was du sagst, bleibt auf dem Gerät."
- Narrow support at first (Chromium on Android and desktop); the feature is honest about
  it in the help and costs nothing where it is missing.
- E2E tests stub `SpeechRecognition` and `speechSynthesis` (like the virtual authenticator
  for passkeys); the real microphone is never used in CI.
- If the API changes, the feature can only switch itself off, never send audio.
