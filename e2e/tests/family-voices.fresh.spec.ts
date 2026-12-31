import type { Locator, Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, openExtra } from './fixtures';

type Mic = { askFor: number; streams: MediaStream[] };

// Someone tells a recipe (docs/features/family-voices.md). The real microphone is never used: a
// tone stands in for it, everything behind it (recorder, parts on the device, upload, player) is real.
const recipe = '/recipe/green-haehnchen-reis';

// The start of an MP3 is all the server checks; a 2 x 2 px PNG is enough for the browser to shrink.
const mp3 = Buffer.concat([Buffer.from([0xff, 0xfb, 0x90, 0x00]), Buffer.alloc(413)]);
const png = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEElEQVR4nGM4UaEBRAwQCgAp7gWhjAnOiAAAAABJRU5ErkJggg==',
  'base64');

// All tests share one recipe's recordings.
test.describe.configure({ mode: 'serial' });

test.beforeEach(async ({ page }) => {
  await page.addInitScript(() => {
    const mic = window as unknown as Mic;
    mic.askFor = 0;
    mic.streams = [];
    navigator.mediaDevices.getUserMedia = async () => {
      await new Promise(done => setTimeout(done, mic.askFor));
      const audio = new AudioContext();
      const tone = audio.createOscillator();
      const out = audio.createMediaStreamDestination();
      tone.connect(out);
      tone.start();
      mic.streams.push(out.stream);
      return out.stream;
    };
  });
});

async function openRecorder(page: Page) {
  await page.locator('[popovertarget="recipe-more"]').first().click();
  await page.getByRole('button', { name: 'Person und Stimme' }).click();
  const sheet = page.getByRole('dialog', { name: 'Person und Stimme' });
  await expect(sheet).toBeVisible();
  return sheet;
}

async function startRecording(sheet: Locator, until: string) {
  await sheet.getByRole('button', { name: 'Aufnehmen', exact: true }).click();
  await expect(sheet.locator('[data-recorder-time]')).toHaveText(until);
}

const liveTracks = (page: Page) => page.evaluate(() =>
  (window as unknown as Mic).streams.flatMap(s => s.getTracks()).filter(t => t.readyState === 'live').length);

/** Goes to a page the way a tapped link does: the document stays, its content is patched. */
async function enhancedLoad(page: Page, path: string) {
  await page.evaluate(to => new Promise<void>(done => {
    const blazor = (window as unknown as { Blazor: { addEventListener(e: string, f: () => void): void; navigateTo(to: string): void } }).Blazor;
    blazor.addEventListener('enhancedload', () => done());
    blazor.navigateTo(to);
  }), path);
}

async function removePerson(page: Page) {
  await page.getByRole('button', { name: 'Person bearbeiten' }).click();
  const edit = page.getByRole('dialog', { name: 'Person bearbeiten' });
  const sure = edit.getByRole('button', { name: 'Endgültig löschen' });
  await expect(sure).toBeHidden();
  await edit.getByText('Person entfernen').click();
  await sure.click();
}

async function removeRecording(page: Page, left = 0) {
  await openExtra(page, '#voices');
  await page.getByRole('button', { name: 'Aufnahme bearbeiten' }).first().click();
  const edit = page.getByRole('dialog', { name: 'Aufnahme bearbeiten' });
  await edit.getByText('Aufnahme löschen').click();
  await edit.getByRole('button', { name: 'Endgültig löschen' }).click();
  await expect(page.locator('.voice audio')).toHaveCount(left);
  // Who told it stays until they are removed too.
  if (await page.getByRole('button', { name: 'Person bearbeiten' }).count()) {
    await removePerson(page);
  }
  await expect(page.locator('.voice')).toHaveCount(left);
}

test('A recording survives a closed page, is saved with a name, plays and can be deleted', async ({ page }) => {
  await page.goto(recipe);
  let sheet = await openRecorder(page);
  await startRecording(sheet, '0:03');
  await expect(sheet.getByRole('button', { name: 'Speichern' })).toBeHidden();

  // Closing the sheet pauses; the time stands still.
  await sheet.getByRole('button', { name: 'Abbrechen' }).click();
  await expect(page.locator('[data-recorder]')).toHaveAttribute('data-state', 'paused');

  // The page is gone without saving: the recording is offered again.
  await page.reload();
  sheet = await openRecorder(page);
  await expect(sheet.getByText('Diese Aufnahme war noch nicht gespeichert.')).toBeVisible();
  await sheet.getByLabel('Von wem ist das Rezept?').fill('Grossmutter');
  await expectNoHorizontalScroll(page);
  await sheet.getByRole('button', { name: 'Speichern' }).click();

  const card = page.locator('.voice');
  await expect(card.getByRole('heading', { name: 'Grossmutter erzählt' })).toBeVisible();
  await expect.poll(() => card.locator('audio').evaluate(a => (a as HTMLAudioElement).readyState)).toBeGreaterThan(0);
  expect(await card.locator('audio').evaluate(a => (a as HTMLAudioElement).error)).toBeNull();

  // Stored on the server, so the device offers nothing any more.
  await page.reload();
  sheet = await openRecorder(page);
  await expect(page.locator('[data-recorder]')).toHaveAttribute('data-state', 'idle');
  await sheet.getByRole('button', { name: 'Abbrechen' }).click();

  await removeRecording(page);
});

test('"Fertig" shows the recording to listen to, and "Neu aufnehmen" starts over', async ({ page }) => {
  await page.goto(recipe);
  const sheet = await openRecorder(page);
  await startRecording(sheet, '0:01');
  await sheet.getByRole('button', { name: 'Fertig' }).click();

  await expect(sheet.getByLabel('Aufnahme anhören')).toBeVisible();
  await expect(sheet.getByRole('button', { name: 'Speichern' })).toBeVisible();

  await sheet.getByRole('button', { name: 'Neu aufnehmen' }).click();
  await expect(sheet.getByRole('button', { name: 'Aufnehmen', exact: true })).toBeVisible();
  await expect(page.locator('[data-recorder]')).toHaveAttribute('data-state', 'idle');
});

test('The round button pauses and goes on', async ({ page }) => {
  await page.goto(recipe);
  const sheet = await openRecorder(page);
  const time = sheet.locator('[data-recorder-time]');
  await startRecording(sheet, '0:01');
  await sheet.getByRole('button', { name: 'Pause' }).click();
  const paused = await time.textContent();
  await page.waitForTimeout(1200);
  await expect(time).toHaveText(paused!);
  await sheet.getByRole('button', { name: 'Weiter aufnehmen' }).click();
  await expect(time).not.toHaveText(paused!);
});

test('A chosen audio file is saved; one that is too large says so at once', async ({ page }) => {
  await page.goto(recipe);
  const sheet = await openRecorder(page);
  const file = sheet.getByLabel('Audiodatei wählen');
  await file.evaluate((input: HTMLInputElement) => {
    const files = new DataTransfer();
    files.items.add(new File([new Uint8Array(20 * 1024 * 1024 + 1)], 'lang.mp3', { type: 'audio/mpeg' }));
    input.files = files.files;
    input.dispatchEvent(new Event('change', { bubbles: true }));
  });
  await expect(sheet.getByText(/Die Datei ist zu gro(ß|ss)\. Bis 20 MB gehen\./)).toBeVisible();
  await expect(sheet.locator('[data-recorder]')).toHaveAttribute('data-state', 'idle');

  await file.setInputFiles({ name: 'nachricht.mp3', mimeType: 'audio/mpeg', buffer: mp3 });
  await sheet.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.locator('.voice').getByRole('heading', { name: 'Erzählt' })).toBeVisible();
  await removeRecording(page);
});

test('A refused file says so where the person looks', async ({ page }) => {
  await page.goto(recipe);
  const sheet = await openRecorder(page);
  await sheet.getByLabel('Audiodatei wählen').setInputFiles({ name: 'a.mp3', mimeType: 'audio/mpeg', buffer: Buffer.from('no audio') });
  await sheet.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.locator('#voices').getByText(/Diese Datei geht nicht/)).toBeInViewport();
});

test('Name and photo change later; a refused photo costs no unsaved recording', async ({ page }) => {
  await page.goto(recipe);
  let sheet = await openRecorder(page);
  await sheet.getByLabel('Audiodatei wählen').setInputFiles({ name: 'a.mp3', mimeType: 'audio/mpeg', buffer: mp3 });
  await sheet.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.locator('.voice')).toHaveCount(1);

  // A second recording that is not saved yet.
  sheet = await openRecorder(page);
  await startRecording(sheet, '0:03');
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await sheet.getByRole('button', { name: 'Abbrechen' }).click();

  const edit = page.getByRole('dialog', { name: 'Aufnahme bearbeiten' });
  await openExtra(page, '#voices');
  await page.getByRole('button', { name: 'Aufnahme bearbeiten' }).click();
  await edit.getByLabel('Von wem ist das Rezept?').fill('Grossmutter');
  await edit.locator('input[name=photo]').setInputFiles({ name: 'bild.svg', mimeType: 'image/svg+xml', buffer: Buffer.from('<svg/>') });
  await edit.getByRole('button', { name: 'Speichern' }).click();
  // Far below the header: the page goes there.
  await expect(page.getByText('Das Foto ging nicht. Nimm ein anderes.')).toBeInViewport();
  await expect(page.getByRole('heading', { name: 'Grossmutter erzählt' })).toBeVisible();

  await page.reload();
  sheet = await openRecorder(page);
  await expect(sheet.getByText('Diese Aufnahme war noch nicht gespeichert.')).toBeVisible();
  await sheet.getByRole('button', { name: 'Abbrechen' }).click();

  // "Speichern" right after choosing waits for the small copy (js/app.js).
  await openExtra(page, '#voices');
  await page.getByRole('button', { name: 'Aufnahme bearbeiten' }).click();
  await edit.locator('input[name=photo]').setInputFiles({ name: 'foto.png', mimeType: 'image/png', buffer: png });
  await edit.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.locator('.voice .avatar__photo')).toHaveAttribute('style', /[0-9a-f]{32}\.jpg/);
  await removeRecording(page);
});

test('A refresh in place keeps a paused recording; another recipe never gets it', async ({ page }) => {
  await page.goto(recipe);
  const sheet = await openRecorder(page);
  await startRecording(sheet, '0:03');
  await sheet.getByRole('button', { name: 'Abbrechen' }).click();
  await enhancedLoad(page, recipe);
  const box = page.locator('[data-recorder]');
  await expect(box).toHaveAttribute('data-state', 'paused');
  await expect(await openRecorder(page)).toContainText('Fertig');
  await page.getByRole('dialog', { name: 'Person und Stimme' }).getByRole('button', { name: 'Abbrechen' }).click();

  await enhancedLoad(page, '/recipe/red-shakshuka');
  await expect.poll(() => liveTracks(page)).toBe(0);
  await expect(box).toHaveAttribute('data-state', 'idle');
  expect(await page.locator('[data-recorder-file]').evaluate((f: HTMLInputElement) => f.files!.length)).toBe(0);

  await enhancedLoad(page, recipe);
  await expect(box).toHaveAttribute('data-state', 'done');
});

test('Two quick taps start one recording, and none starts behind a closed sheet', async ({ page }) => {
  await page.goto(recipe);
  let sheet = await openRecorder(page);
  await page.evaluate(() => { (window as unknown as Mic).askFor = 400; });
  await sheet.getByRole('button', { name: 'Aufnehmen', exact: true }).evaluate((b: HTMLButtonElement) => { b.click(); b.click(); });
  await expect(page.locator('[data-recorder]')).toHaveAttribute('data-state', 'recording');
  expect(await liveTracks(page)).toBe(1);
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await expect.poll(() => liveTracks(page)).toBe(0);
  await sheet.getByRole('button', { name: 'Neu aufnehmen' }).click();

  // The browser still asks for the microphone when the sheet is closed.
  await sheet.getByRole('button', { name: 'Aufnehmen', exact: true }).click();
  await sheet.getByRole('button', { name: 'Abbrechen' }).click();
  await page.waitForTimeout(800);
  expect(await liveTracks(page)).toBe(0);
  sheet = await openRecorder(page);
  await expect(page.locator('[data-recorder]')).not.toHaveAttribute('data-state', 'recording');
});

test('The fifth recording is dropped from the device too, once stored', async ({ page }) => {
  await page.goto(recipe);
  for (let n = 1; n <= 4; n++) {
    const sheet = await openRecorder(page);
    await sheet.getByLabel('Audiodatei wählen').setInputFiles({ name: 'a.mp3', mimeType: 'audio/mpeg', buffer: mp3 });
    await sheet.getByRole('button', { name: 'Speichern' }).click();
    await expect(page.locator('.voice')).toHaveCount(n);
  }
  const sheet = await openRecorder(page);
  await startRecording(sheet, '0:03');
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await sheet.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.locator('.voice')).toHaveCount(5);
  await expect(page.locator('[data-recorder]')).toHaveCount(0);

  for (let left = 4; left >= 0; left--) await removeRecording(page, left);
  await page.reload();
  await openRecorder(page);
  await expect(page.locator('[data-recorder]')).toHaveAttribute('data-state', 'idle');
});

test('While a recording is being sent it cannot be replaced, and a broken-off upload keeps it', async ({ page }) => {
  await page.goto(recipe);
  let sheet = await openRecorder(page);
  await startRecording(sheet, '0:03');
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  // Never answered: leaving the page then breaks the upload off.
  await page.route('**/recipes/voice', () => {});
  await sheet.getByRole('button', { name: 'Speichern' }).click();
  await expect(sheet.getByRole('button', { name: 'Neu aufnehmen' })).toBeHidden();

  await page.goto(recipe);
  await page.unroute('**/recipes/voice');
  sheet = await openRecorder(page);
  await expect(sheet.getByText('Diese Aufnahme war noch nicht gespeichert.')).toBeVisible();
  await sheet.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.locator('.voice')).toHaveCount(1);
  await removeRecording(page);
});

test('A late answer to an upload does not cost the next recording', async ({ page }) => {
  await page.goto(recipe);
  let sheet = await openRecorder(page);
  await startRecording(sheet, '0:02');
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  let answer = () => {};
  const held = new Promise<void>(done => { answer = done; });
  await page.route('**/recipes/voice', async route => { await held; await route.continue(); });
  // The app stops waiting (js/app.js, data-busy-timeout), but the upload is still on its way.
  await sheet.locator('form[action="/recipes/voice"]').evaluate((form: HTMLFormElement) => { form.dataset.busyTimeout = '50'; });
  await sheet.getByRole('button', { name: 'Speichern' }).click();
  await sheet.getByRole('button', { name: 'Neu aufnehmen' }).click();
  await startRecording(sheet, '0:03');
  answer();
  await expect(page.locator('.voice')).toHaveCount(1);

  await page.goto(recipe);
  sheet = await openRecorder(page);
  await expect(sheet.getByText('Diese Aufnahme war noch nicht gespeichert.')).toBeVisible();
  await sheet.getByRole('button', { name: 'Abbrechen' }).click();
  await removeRecording(page);
});

test('The recorder starts again after the browser ended a recording on its own', async ({ page }) => {
  await page.goto(recipe);
  const sheet = await openRecorder(page);
  await page.evaluate(() => {
    const start = MediaRecorder.prototype.start;
    MediaRecorder.prototype.start = function (...args) {
      (window as unknown as { recorder: MediaRecorder }).recorder = this;
      start.apply(this, args);
    };
  });
  await startRecording(sheet, '0:01');
  await page.evaluate(() => (window as unknown as { recorder: MediaRecorder }).recorder.stop());
  await sheet.getByRole('button', { name: 'Neu aufnehmen' }).click();
  await startRecording(sheet, '0:01');
});

test('Of two photos chosen in a row the last one counts', async ({ page }) => {
  await page.goto(recipe);
  const sheet = await openRecorder(page);
  await sheet.getByLabel('Audiodatei wählen').setInputFiles({ name: 'a.mp3', mimeType: 'audio/mpeg', buffer: mp3 });
  const photo = sheet.locator('input[name=photo]');
  await photo.evaluate(async (input: HTMLInputElement) => {
    const make = async (name: string, side: number) => {
      const canvas = document.createElement('canvas');
      canvas.width = canvas.height = side;
      canvas.getContext('2d')!.fillRect(0, 0, side, side);
      return new File([await new Promise<Blob>(done => canvas.toBlob(b => done(b!)))], name, { type: 'image/png' });
    };
    for (const file of [await make('gross.png', 5000), await make('klein.png', 20)]) {
      const files = new DataTransfer();
      files.items.add(file);
      input.files = files.files;
      input.dispatchEvent(new Event('change', { bubbles: true }));
    }
  });
  await page.waitForTimeout(1500);
  expect(await photo.evaluate((input: HTMLInputElement) => input.files![0].name)).toBe('klein.jpg');
});

test('A recipe says who it is from without a recording, and gets one later', async ({ page }) => {
  await page.goto(recipe);
  let sheet = await openRecorder(page);
  await sheet.getByLabel('Von wem ist das Rezept?').fill('Tante Rosa');
  await sheet.getByRole('button', { name: 'Speichern' }).click();
  const card = page.locator('.voice');
  await expect(card.getByRole('heading', { name: 'Von Tante Rosa' })).toBeVisible();
  await expect(card.locator('audio')).toHaveCount(0);

  sheet = await openRecorder(page);
  await sheet.getByLabel('Von wem ist das Rezept?').fill('Tante Rosa');
  await startRecording(sheet, '0:02');
  await expect(sheet.getByRole('button', { name: 'Speichern' })).toBeHidden();
  // Enter in the name field would send the form without the recording.
  await sheet.getByLabel('Von wem ist das Rezept?').press('Enter');
  await expect(sheet.locator('[data-recorder]')).toHaveAttribute('data-state', 'recording');
  await expect(sheet.locator('form')).not.toHaveAttribute('aria-busy', 'true');
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await sheet.getByRole('button', { name: 'Speichern' }).click();
  await expect(card.getByRole('heading', { name: 'Tante Rosa erzählt' })).toBeVisible();
  await expect(card).toHaveCount(1);
  await removeRecording(page);
});

test('Saving the empty sheet asks for the name there and keeps a chosen photo', async ({ page }) => {
  await page.goto(recipe);
  const sheet = await openRecorder(page);
  const name = sheet.getByLabel('Von wem ist das Rezept?');
  await sheet.locator('input[name=photo]').setInputFiles({ name: 'foto.png', mimeType: 'image/png', buffer: png });
  await sheet.getByRole('button', { name: 'Speichern' }).click();
  await expect(name).toBeFocused();
  await expect(sheet).toBeVisible();

  await name.fill('Tante Rosa');
  await sheet.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.locator('.voice .avatar__photo')).toHaveAttribute('style', /[0-9a-f]{32}\.jpg/);
  await removePerson(page);
  await expect(page.locator('.voice')).toHaveCount(0);
});

test('A recording thrown away never comes back under another name', async ({ page }) => {
  await page.goto(recipe);
  let sheet = await openRecorder(page);
  await startRecording(sheet, '0:03');
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await sheet.getByRole('button', { name: 'Neu aufnehmen' }).click();
  await sheet.getByLabel('Von wem ist das Rezept?').fill('Onkel Hans');
  await sheet.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.locator('.voice').getByRole('heading', { name: 'Von Onkel Hans' })).toBeVisible();

  for (const again of [() => Promise.resolve(null), () => page.reload()]) {
    await again();
    sheet = await openRecorder(page);
    await expect(sheet.locator('[data-recorder]')).toHaveAttribute('data-state', 'idle');
    await expect(sheet.getByText('Diese Aufnahme war noch nicht gespeichert.')).toBeHidden();
    await sheet.getByRole('button', { name: 'Abbrechen' }).click();
  }

  await removePerson(page);
  await expect(page.locator('.voice')).toHaveCount(0);
});
