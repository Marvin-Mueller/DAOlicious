# Family recipes: from the voice to the recipe

Status: plan, 2026-12-24. Stage 1 (record, listen, keep) is described in
[features/family-voices.md](../features/family-voices.md).
Decisions: [ADR 0091](../adr/0091-family-voices.md).

## Goal
A relative tells their recipe, the app writes it down, and their voice and photo stay with it.

## Stage 2: write it down
1. "Erzählen" becomes a way to add a recipe, next to link, photo and text. It uses the same recorder.
2. The phone turns the recording into text itself: a small Whisper model in the browser
   (WebAssembly or WebGPU), its files served by the app, loaded only after a tap that names the size.
3. The text is shown next to the player and can be corrected. Typing while listening works
   without the model.
4. The text goes through the existing text import: Claude sorts it into ingredients and steps,
   the usual draft page follows. Amounts nobody said stay empty and are marked, never guessed.
5. Saving the draft moves the recording to the new recipe.

## Measure first
- Word errors for Standard German and Swiss German with the tiny, base and small models, and
  above all wrong amounts and ingredients.
- Time and memory on a phone. Safari closes a page that uses too much memory.
- If no model that fits a phone is good enough, stage 2 ships with typing while listening.
