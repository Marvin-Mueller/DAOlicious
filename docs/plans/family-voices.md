# Family recipes: from the voice to the recipe

Status: plan, 2026-12-25. What is live (person, record, listen, keep) is described in
[features/family-voices.md](../features/family-voices.md).
Decisions: [ADR 0091](../adr/0091-family-voices.md).

## Goal
A relative tells their recipe and the app writes it down. Keeping their voice, name and photo with
it is a choice, not a condition.

## Stage 2: write it down
1. "Erzählen" is one more way on the shared add page, beside "Selbst schreiben" (`ScanEntry.razor`),
   not a feature of its own. It uses the same recorder; the camera pauses meanwhile.
2. The phone turns the recording into text itself: a small Whisper model in the browser
   (WebAssembly or WebGPU), its files served by the app, loaded only after a tap that names the size.
3. The text is shown next to the player and can be corrected. Typing while listening works
   without the model.
4. The text goes through the existing text import: Claude sorts it into ingredients and steps,
   the usual draft page follows. Amounts nobody said stay empty and are marked, never guessed.
5. Before saving, the person chooses whether the recording stays with the recipe. If not, it is
   deleted from the device and never kept on the server.

## Measured (2026-12-24)
Median word errors per clip, Whisper with 8-bit weights in transformers.js, on a server with 4 cores:

| | tiny | base | small |
|---|---|---|---|
| Standard German, read aloud (15 clips) | 36 % | 19 % | 7 % |
| Recipes, read by computer voices (3) | 60 % | 35 % | 20 % |
| Swiss German, short lines full of place names (15) | 83 % | 67 % | 50 % |

Only small got every amount right; its mistakes are words like Rüebli or Rollgerste. It is a
download of 239 MB. Swiss German is not reliable with any of them.

## Still open
- Time and memory on a phone. Safari closes a page that uses too much memory.
- If no model that fits a phone is good enough, stage 2 ships with typing while listening.
