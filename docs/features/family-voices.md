# Family voices: who a recipe comes from, and their voice

Decisions: [ADR 0091](../adr/0091-family-voices.md). Next stage (writing the told recipe down):
[plans/family-voices.md](../plans/family-voices.md).

## How it works
1. **Person and voice**: "⋯" → "Person und Stimme" on any recipe, however it was added, opens a
   sheet with name, photo and the recorder. The recording is optional, a name alone is enough. The
   recorder has one round button that records and pauses, and "Fertig"; then the recording can be
   heard. An audio file (a voice message, a voice memo) can be chosen instead. A recording for
   somebody who is already there without one joins their entry (same name), and so do a name and
   photo alone; a second recording of the same person gets its own card.
2. **Card** in the folded row "Personen und Stimmen" of "Mehr zum Rezept": photo, "Von Oma" or "Oma erzählt", the date, and the browser's own
   player when there is a recording. Its pencil changes name and photo, downloads the recording or
   deletes it after a second tap. The person stays then, and can be removed the same way, also
   with a second tap. "Speichern" on the empty sheet asks for the name there, so a chosen photo stays.
3. **Nothing gets lost**: every two seconds the part recorded so far goes to IndexedDB
   (`dao-voice`) on the device. After a crash, a call or a lost connection the sheet offers the
   recording again until the server has stored it. Closing the sheet pauses; going to another
   recipe ends the recording. Parts belong to one recording, recipe and household, signing out clears them.
4. **Limits** (`RecipeVoiceStore`): 30 minutes, 20 MB per file, 5 people per recipe, 100 MB per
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
- Restoring from the ZIP keeps the recordings that are still on the server; an entry whose
  file is gone keeps its person. The people themselves come from the ZIP (`KeepAfterRestore`);
  photos nobody is left with are deleted.
- Deleting posts the audio file the page showed; an older page then never removes the person instead.
- With five people the sheet stays while one of them has no recording yet (`RecipeVoiceStore.CanAdd`).
- An entry is named by `VoiceRecording.Key`: its `Id`, or the audio file for one that always had it.
- Safari plays audio only from a server that answers range requests.
- The recorder has been tested in Chromium with a fake microphone, not on a real iPhone. Apple's
  forum has reports of home-screen apps in which recording stops working; choosing a file always works.
