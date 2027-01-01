# Family voices: who a recipe comes from, and their voice

Decisions: [ADR 0091](../adr/0091-family-voices.md).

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

## Telling a new recipe
"Erzählen" is one more way on the add page, beside "Selbst schreiben" (`/import/tell`).
1. The same recorder. The recording is in no form: it stays on the device.
2. **Words**: the device writes them down itself after a tap that names the download
   (`js/pages/speech-worker.js`); once the model is here, writing starts by itself. The person can
   type along instead and correct everything. Sound is cut at quiet moments into pieces of up to 30 s;
   the words so far are kept, so a closed app goes on where it stopped.
3. "Weiter" sends only the words, the way of any pasted text. Claude is told that they were spoken
   (`told.txt`): clearly misheard words are put right and listed as uncertain, amounts nobody said
   stay empty and are listed too. Spoken words are never compared with the draft line by line and a
   told recipe is never stored unseen (`draft_trust.judge`, `heard`): only the lines Claude listed
   and foods that just a step names are asked about. Once the words are taken, the status page of the reading job moves
   the recording on the device from the name of "Erzählen" to that of the check page (`…/told`): the
   next recipe can be told right away, and its recorder never finds the first one's recording. When
   no draft came of the words (the reading failed and they were not sent again), the recording goes
   back: on that status page, or when "Erzählen" is opened, which asks the server by the recording's
   number. "Nochmal versuchen" leads to "Erzählen". A device that could
   not store the recording (full, private mode) says so under the recorder, before "Weiter".
4. The check page asks who told it and whether to **keep the recording** (on by default). Kept, it goes
   along with "Speichern" and the save job hands it to the recipe; a save that fails leaves it with the
   draft, where the next one finds it. Otherwise it is deleted from the device and never reached the
   server. The device drops its copy only once the recipe has the recording or nobody wants it: the
   address of the saved recipe says so (`TellEndpoints.AfterSave`). Whoever never came by that address
   gets the answer from the next recipe page, which asks the server (`TellEndpoints.Outcome`). A recipe
   that did not get it (no room left, or it never came along) offers it in its sheet "Person und
   Stimme", which opens by itself. "Speichern" waits until the recording is in the form. Name and
   switch are remembered with the draft. Saved a second time, the recipe keeps its one entry
   (`told-given.txt`): a corrected name changes it, with or without a recording. When the draft is
   gone, discarded or expired, the recording goes back to "Erzählen", which offers it again; "Neu
   aufnehmen" deletes it.
   **Known limit:** the server knows a recording only through its draft, and a draft expires three days
   after it was saved. A device that opens no recipe page in that time learns nothing of the outcome:
   afterwards "Erzählen" offers the recording again, also one the saved recipe already has and one
   the person had declined.
5. A browser closes a page that takes too much memory. The next visit notices that and offers
   typing, or another try. A second window does not mistake one that is still writing for it (Web Lock `dao-tell`).

Measured on 2026-12-24/25, 8-bit weights, median word errors per clip:

| | tiny | base | small |
|---|---|---|---|
| Standard German, read aloud (15 clips) | 36 % | 19 % | 7 % |
| Recipes, read by computer voices (3) | 60 % | 35 % | 20 % |
| Swiss German, short lines full of place names (15) | 83 % | 67 % | 50 % |

Only small got every amount right. In Chromium on a server core it took about twice the talking time
and 1.4 GB of memory at its peak. Not measured on a phone.

## Code
`Recipes/RecipeVoiceStore.cs`, `Recipes/RecipeVoiceEndpoints.cs`, `Components/UI/RecipeVoices.razor`,
`Components/UI/VoiceRecorder.razor`, `css/family-voices.css`, `js/pages/voice-recorder.js`, `js/voice-parts.js`.
Telling: `Components/Pages/TellPage.razor`, `Components/UI/ToldVoice.razor`, `Import/TellEndpoints.cs`,
`Import/DraftStore.Told.cs`, `Import/SpeechFiles.cs`, `js/pages/tell.js`, `js/pages/told-voice.js`,
`scripts/fetch-speech.sh`. To try the model locally: `scripts/fetch-speech.sh /tmp/speech`, then start the
app with `Daolicious__SpeechPath=/tmp/speech`.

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
