# Family voices: someone tells a recipe

Decisions: [ADR 0091](../adr/0091-family-voices.md). Next stage (writing the told recipe down):
[plans/family-voices.md](../plans/family-voices.md).

## How it works
1. **Record**: "⋯" → "Stimme aufnehmen" on a recipe opens a sheet with one round button that
   records and pauses, and "Fertig". Then the recording can be heard, gets a name and a photo
   of the person, and is saved. An audio file (a voice message, a voice memo) can be chosen instead.
2. **Listen**: a card under the verdict shows photo, name and date above the browser's
   own player. Its pencil changes name and photo, downloads the file or deletes it after a second tap.
3. **Nothing gets lost**: every two seconds the part recorded so far goes to IndexedDB
   (`dao-voice`) on the device. After a crash, a call or a lost connection the sheet offers the
   recording again until the server has stored it. Closing the sheet pauses; going to another
   recipe ends the recording. Parts belong to one recording, recipe and household, signing out clears them.
4. **Limits** (`RecipeVoiceStore`): 30 minutes, 20 MB per file, 5 per recipe, 100 MB per
   household, and always 200 MB of the volume left free. M4A, WebM, Ogg and MP3, recognised by their first bytes.
5. **Private**: other households never get the files. They are not part of a recipe shared with
   another household, nor of the ZIP download; each one can be downloaded on its own.
6. Deleted with the recipe once the trash is emptied (`RecipeTrash`). In every backup.

## Code
`Recipes/RecipeVoiceStore.cs`, `Recipes/RecipeVoiceEndpoints.cs`, `Components/UI/RecipeVoices.razor`,
`Components/UI/VoiceRecorder.razor`, `css/family-voices.css`, `js/pages/voice-recorder.js`.

## Good to know
- The first part of an MP4 recording holds only its header. Pausing and leaving the app
  therefore ask the recorder for what it has so far.
- A WebM recording carries no length: the player shows it only once it has played.
- Restoring from the ZIP keeps the recordings that are still on the server (`KeepAfterRestore`).
- Safari plays audio only from a server that answers range requests.
- The recorder has been tested in Chromium with a fake microphone, not on a real iPhone. Apple's
  forum has reports of home-screen apps in which recording stops working; choosing a file always works.
